package com.jingeon.fruitisland;

import android.annotation.SuppressLint;
import android.app.Activity;
import android.content.res.AssetManager;
import android.graphics.Insets;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.view.Gravity;
import android.view.View;
import android.view.WindowInsets;
import android.webkit.CookieManager;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.FrameLayout;
import android.window.OnBackInvokedCallback;
import android.window.OnBackInvokedDispatcher;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.HashMap;
import java.util.Map;
import java.util.regex.Pattern;

public final class GameActivity extends Activity {
    private static final String HOST = "popos-fruit-island.observantsun5.chatgpt.site";
    private static final String HOME = "https://" + HOST + "/";
    private static final Pattern ASSET = Pattern.compile(
            "/(?:assets/[a-zA-Z0-9_-]+\\.(?:js|css)|art/[a-zA-Z0-9_-]+\\.webp"
                    + "|fonts/[a-zA-Z0-9_-]+\\.woff2|sound/island\\.mp3)");
    private static final String POLICY = "default-src 'none'; script-src 'self'; "
            + "style-src 'self' 'unsafe-inline'; img-src 'self'; font-src 'self'; "
            + "connect-src 'self'; media-src 'self'; frame-ancestors 'none'; "
            + "form-action 'none'; base-uri 'none'";
    // Use the game's own controls so the timers, score submissions and dialogs stay in sync.
    private static final String BACK = """
            (() => {
              const phase = document.querySelector('main')?.dataset.phase;
              const press = id => { document.getElementById(id).click(); return true; };
              if (document.getElementById('leaders')?.open) return press('close-ranks');
              if (document.getElementById('menu')?.open) return press('resume');
              if (document.getElementById('result')?.open) return press('home');
              if (phase === 'playing') return press('pause');
              return false;
            })()
            """;
    private static final String PAUSE = """
            if (document.querySelector('main[data-phase="playing"]')) {
              document.getElementById('pause').click();
            }
            """;

    private FrameLayout root;
    private WebView game;
    private Runnable unregisterBack;

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        root = new FrameLayout(this);
        root.setBackgroundColor(0xff06657c);
        if (Build.VERSION.SDK_INT >= 30) {
            getWindow().setDecorFitsSystemWindows(false);
            root.setOnApplyWindowInsetsListener((view, insets) -> {
                Insets safe = insets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout());
                view.setPadding(safe.left, safe.top, safe.right, safe.bottom);
                return WindowInsets.CONSUMED;
            });
        }
        setContentView(root);
        if (Build.VERSION.SDK_INT >= 33) {
            OnBackInvokedDispatcher dispatcher = getOnBackInvokedDispatcher();
            OnBackInvokedCallback callback = this::handleBack;
            dispatcher.registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT, callback);
            unregisterBack = () -> dispatcher.unregisterOnBackInvokedCallback(callback);
        }
        openGame();
    }

    @SuppressLint("SetJavaScriptEnabled")
    private void openGame() {
        WebView view = new WebView(this);
        game = view;
        WebSettings settings = view.getSettings();
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        settings.setCacheMode(WebSettings.LOAD_NO_CACHE);
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setGeolocationEnabled(false);
        CookieManager.getInstance().setAcceptThirdPartyCookies(view, false);
        view.setOverScrollMode(View.OVER_SCROLL_NEVER);
        view.setBackgroundColor(0xff5ec7e8);
        view.setWebViewClient(new GameClient());
        root.removeAllViews();
        root.addView(view);
        view.loadUrl(HOME);
    }

    private final class GameClient extends WebViewClient {
        @Override
        public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
            // The game is a single local document. Never hand arbitrary links to another app.
            return true;
        }

        @Override
        public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
            Uri url = request.getUrl();
            if (!"https".equals(url.getScheme()) || !HOST.equals(url.getEncodedAuthority())) return blocked();
            String path = url.getEncodedPath();
            boolean get = "GET".equals(request.getMethod());
            if (request.isForMainFrame()) {
                return get && "/".equals(path) ? asset("index.html", "text/html") : blocked();
            }

            // Keep POST bodies and the first-party HttpOnly cookie inside Chromium's network stack.
            if ("POST".equals(request.getMethod()) && ("/api/start".equals(path) || "/api/finish".equals(path))) {
                return null;
            }
            if (!get || path == null) return blocked();
            if ("/api/ranking".equals(path)) return null;
            if (!ASSET.matcher(path).matches()) return blocked();
            String name = path.substring(1);
            if (name.endsWith(".js")) return asset(name, "text/javascript");
            if (name.endsWith(".css")) return asset(name, "text/css");
            if (name.endsWith(".webp")) return asset(name, "image/webp");
            if (name.endsWith(".woff2")) return asset(name, "font/woff2");
            return asset(name, "audio/mpeg");
        }

        @Override
        public boolean onRenderProcessGone(WebView view, RenderProcessGoneDetail detail) {
            recover(view);
            return true;
        }

        @Override
        public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError error) {
            // API errors are handled by the game, including offline practice and score retries.
            if (request.isForMainFrame()) root.post(() -> recover(view));
        }
    }

    private WebResourceResponse asset(String name, String mime) {
        try {
            InputStream data = getAssets().open(name, AssetManager.ACCESS_STREAMING);
            Map<String, String> headers = new HashMap<>();
            headers.put("Cache-Control", "no-store");
            headers.put("X-Content-Type-Options", "nosniff");
            if ("text/html".equals(mime)) headers.put("Content-Security-Policy", POLICY);
            return new WebResourceResponse(mime, mime.startsWith("text/") ? "UTF-8" : null,
                    200, "OK", headers, data);
        } catch (IOException missing) {
            return blocked();
        }
    }

    private static WebResourceResponse blocked() {
        return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found", null,
                new ByteArrayInputStream(new byte[0]));
    }

    private void recover(WebView view) {
        if (view != game) return;
        releaseGame();
        if (isFinishing() || isDestroyed()) return;
        Button retry = new Button(this);
        retry.setText("게임 화면이 닫혔어요. 다시 열기");
        retry.setOnClickListener(button -> openGame());
        root.addView(retry, new FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT, FrameLayout.LayoutParams.WRAP_CONTENT, Gravity.CENTER));
    }

    private void releaseGame() {
        WebView view = game;
        game = null;
        if (view != null) {
            root.removeView(view);
            view.destroy();
        }
    }

    // Only the legacy path uses this method. API 33+ registers OnBackInvokedCallback in onCreate.
    @Override
    @SuppressLint("GestureBackNavigation")
    @SuppressWarnings("deprecation")
    public void onBackPressed() {
        handleBack();
    }

    private void handleBack() {
        WebView view = game;
        if (view == null) {
            leaveGame();
            return;
        }
        view.evaluateJavascript(BACK, handled -> {
            if (game == view && !"true".equals(handled)) leaveGame();
        });
    }

    private void leaveGame() {
        if (Build.VERSION.SDK_INT >= 31 && moveTaskToBack(false)) return;
        finish();
    }

    @Override
    protected void onPause() {
        if (game != null) {
            game.evaluateJavascript(PAUSE, null);
            game.onPause();
        }
        super.onPause();
    }

    @Override
    protected void onResume() {
        super.onResume();
        if (game != null) game.onResume();
    }

    @Override
    protected void onStop() {
        super.onStop();
        CookieManager.getInstance().flush();
    }

    @Override
    protected void onDestroy() {
        if (unregisterBack != null) unregisterBack.run();
        releaseGame();
        super.onDestroy();
    }
}
