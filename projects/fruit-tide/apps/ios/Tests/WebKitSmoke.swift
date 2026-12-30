// This harness runs the app's GameSession against macOS WebKit without an iPhone signing identity.
import AppKit
import WebKit

@main
struct WebKitSmoke {
    @MainActor static func main() throws {
        let app = NSApplication.shared
        app.setActivationPolicy(.prohibited)
        Task { @MainActor in
            do {
                try await check()
                exit(0)
            } catch {
                print("WebKit smoke failure: \(error.localizedDescription)")
                exit(1)
            }
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 35) { exit(2) }
        app.run()
    }

    @MainActor static func check() async throws {
        let html = try String(contentsOfFile: "Popo/popo-island.html", encoding: .utf8)
        var gains = 0
        let session = GameSession(html: html) { gains += 1 }
        let view = session.makeWebView()
        view.frame = NSRect(x: 0, y: 0, width: 390, height: 844)
        for _ in 0..<120 {
            if !view.isLoading, view.url != nil { break }
            try await Task.sleep(for: .milliseconds(100))
        }

        func verify(_ label: String, _ code: String) async throws {
            let result = try await view.callAsyncJavaScript(
                code, arguments: [:], in: nil, contentWorld: .page)
            guard (result as? Bool) == true else {
                throw NSError(domain: "WebKitSmoke", code: 1, userInfo: [NSLocalizedDescriptionKey: label])
            }
            print("OK  " + label)
        }

        try await verify(
            "bundled game and isolated native callback",
            """
            return document.querySelectorAll('#board button').length === 49 &&
              getComputedStyle(document.querySelector('#shore')).backgroundSize === 'cover' &&
              !window.webkit?.messageHandlers?.pickedFruit;
            """)
        if CommandLine.arguments.contains("--online") {
            try await verify(
                "public rankings (GET only)",
                """
                for (const mode of ['link','catch']) {
                  const r = await fetch('/api/ranking?mode=' + mode);
                  if (!r.ok || !Array.isArray((await r.json()).entries)) return false;
                }
                return true;
                """)
        }
        // Block every game API request before starting a round. No test scores reach the service.
        try await verify(
            "offline practice",
            """
            // An unattached test view is hidden. Simulate bringing it to the foreground.
            Object.defineProperty(document, 'hidden', { configurable: true, value: false });
            const original = window.fetch;
            window.fetch = (input, init) => String(input).startsWith('data:')
              ? original(input, init) : Promise.reject(new TypeError('offline'));
            document.querySelector('#start').click();
            return document.querySelector('main').dataset.phase === 'starting';
            """)
        try await Task.sleep(for: .milliseconds(350))
        try await verify(
            "scoring with hammer",
            """
            if (document.querySelector('#practice').hidden) return false;
            document.querySelector('#hammer').click();
            document.querySelector('#board button[data-index="24"]')
              .dispatchEvent(new KeyboardEvent('keydown', {key:' ', bubbles:true}));
            return document.querySelector('#score').textContent !== '0';
            """)
        try await Task.sleep(for: .milliseconds(350))
        guard gains == 1 else { throw NSError(domain: "Gain feedback", code: gains) }
        print("OK  one native feedback message")
        session.pause(view)
        try await verify(
            "pause and restart",
            """
            if (!document.querySelector('#menu').open) return false;
            document.querySelector('#quit').click();
            document.querySelector('#mode-catch').click();
            document.querySelector('#start').click();
            return true;
            """)
        view.frame = NSRect(x: 0, y: 0, width: 844, height: 390)
        try await Task.sleep(for: .milliseconds(400))
        try await verify(
            "landscape catch",
            """
            const board = document.querySelector('#catch-game').getBoundingClientRect();
            return board.width > 0 && board.width === board.height && board.bottom <= innerHeight &&
              !document.querySelector('#pad').hidden && !document.querySelector('#practice').hidden &&
              getComputedStyle(document.querySelector('#shore')).backgroundSize === 'cover';
            """)
    }
}
