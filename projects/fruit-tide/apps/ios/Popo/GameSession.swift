import Foundation
import WebKit

/// Keeps the game in the app bundle. Only the ranking API uses the game's HTTPS origin.
@MainActor
final class GameSession: NSObject, WKNavigationDelegate, WKScriptMessageHandler {
    private static let home = URL(string: "https://popos-fruit-island.observantsun5.chatgpt.site/")!
    private static let policy = """
        <meta http-equiv="Content-Security-Policy" content="default-src 'none';
        script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:;
        media-src data:; connect-src 'self' data:; base-uri 'none'; form-action 'none'">
        """
    private static let observePoints = #"""
        (() => {
          const points = document.getElementById('score');
          if (!points) return;
          const total = () => Number(points.textContent.replace(/\D/g, ''));
          const previous = { value: total() };
          new MutationObserver(() => {
            const next = total();
            if (next > previous.value && document.querySelector('main[data-phase="playing"]')) {
              window.webkit.messageHandlers.pickedFruit.postMessage('gain');
            }
            previous.value = next;
          }).observe(points, { childList: true, subtree: true, characterData: true });
        })();
        """#

    private let html: String
    private let onGain: () -> Void
    private var lastGain = ContinuousClock.now - .seconds(1)

    init(html: String, onGain: @escaping () -> Void) {
        self.html = html.replacingOccurrences(of: "<head>", with: "<head>" + Self.policy)
        self.onGain = onGain
    }

    func makeWebView() -> WKWebView {
        let config = WKWebViewConfiguration()
        let scripts = config.userContentController
        // Isolate the native callback from scripts in the page's own world.
        scripts.add(self, contentWorld: .defaultClient, name: "pickedFruit")
        scripts.addUserScript(
            WKUserScript(
                source: Self.observePoints, injectionTime: .atDocumentEnd,
                forMainFrameOnly: true, in: .defaultClient))
        let view = WKWebView(frame: .zero, configuration: config)
        view.navigationDelegate = self
        view.allowsBackForwardNavigationGestures = false
        view.loadHTMLString(html, baseURL: Self.home)
        return view
    }

    func pause(_ view: WKWebView) {
        view.evaluateJavaScript(
            """
            if (document.querySelector('main[data-phase="playing"]')) {
              document.getElementById('pause').click();
            }
            """, completionHandler: nil)
    }

    func userContentController(_ controller: WKUserContentController, didReceive message: WKScriptMessage) {
        guard message.frameInfo.isMainFrame, message.name == "pickedFruit",
            message.body as? String == "gain", ContinuousClock.now - lastGain >= .milliseconds(140)
        else { return }
        lastGain = .now
        onGain()
    }

    func webView(
        _ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
        decisionHandler: @escaping @MainActor (WKNavigationActionPolicy) -> Void
    ) {
        let localDocument =
            action.navigationType == .other && action.targetFrame?.isMainFrame == true
            && action.request.url == Self.home
        decisionHandler(localDocument ? .allow : .cancel)
    }

    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        webView.loadHTMLString(html, baseURL: Self.home)
    }
}
