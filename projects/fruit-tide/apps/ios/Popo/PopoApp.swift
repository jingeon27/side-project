import SwiftUI
import UIKit
import WebKit

@main
struct PopoApp: App {
    private let game = Bundle.main.url(forResource: "popo-island", withExtension: "html")
        .flatMap { try? String(contentsOf: $0, encoding: .utf8) }

    var body: some Scene {
        WindowGroup {
            if let game {
                GameSurface(html: game)
                    .ignoresSafeArea()
                    .statusBarHidden()
            } else {
                ContentUnavailableView(
                    "게임을 열 수 없어요", systemImage: "gamecontroller",
                    description: Text("게임 파일을 찾을 수 없습니다. 앱을 다시 설치해 주세요."))
            }
        }
    }
}

private struct GameSurface: UIViewRepresentable {
    @Environment(\.scenePhase) private var phase
    let html: String

    func makeCoordinator() -> GameSession {
        let feedback = UIImpactFeedbackGenerator(style: .light)
        return GameSession(html: html) {
            feedback.impactOccurred(intensity: 0.65)
        }
    }

    func makeUIView(context: Context) -> WKWebView {
        let view = context.coordinator.makeWebView()
        // The game's viewport-fit=cover stylesheet owns the notch and home-indicator insets.
        view.scrollView.contentInsetAdjustmentBehavior = .never
        view.scrollView.isScrollEnabled = false
        view.scrollView.bounces = false
        view.scrollView.pinchGestureRecognizer?.isEnabled = false
        view.isOpaque = false
        view.backgroundColor = UIColor(red: 0.37, green: 0.78, blue: 0.91, alpha: 1)
        return view
    }

    func updateUIView(_ view: WKWebView, context: Context) {
        if phase != .active { context.coordinator.pause(view) }
    }

    static func dismantleUIView(_ view: WKWebView, coordinator: GameSession) {
        view.configuration.userContentController.removeScriptMessageHandler(
            forName: "pickedFruit", contentWorld: .defaultClient)
        view.navigationDelegate = nil
        view.stopLoading()
    }
}
