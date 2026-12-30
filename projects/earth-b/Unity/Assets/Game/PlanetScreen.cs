using System;
using System.Collections.Generic;
using EarthB.Presentation;
using EarthB.Session;
using UnityEngine;

namespace EarthB.Game
{
    // Toolkit controls are an overlay. The camera, meshes and running world stay alive when it opens.
    public sealed class PlanetScreen : MonoBehaviour
    {
        private PlayModes modes;
        private PlanetRun run => modes?.Planet;
        private PlanetScene scene;
        private Metrics metrics;
        private Action history;
        private Font font;
        private GUIStyle label;
        private readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        private bool pressed, dragging, hidden, visitOnRelease;
        private Texture2D sidebar, groundShade;
        private float guideUntil;
        private float holdOrbitUntil;
        private int selected = -1;
        private Vector2 start, previous;
        private string notice;
        private float until;
        private static readonly Color Paper = new Color32(234, 246, 238, 255);
        private static readonly Color Haze = new Color32(165, 195, 213, 255);
        private static readonly Color Mint = new Color32(155, 237, 205, 255);
        private static readonly Color Shadow = new Color32(1, 9, 14, 218);
        public bool English { get; set; }

        internal void Open(Camera lens, PlayModes playModes, Metrics recorder, Action openHistory)
        {
            metrics = recorder;
            history = openHistory;
            modes = playModes;
            scene = new PlanetScene(lens, run.World);
            sidebar = Fade(true);
            groundShade = Fade(false);
            guideUntil = Time.unscaledTime + 7;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo",
                "Noto Sans CJK KR", "Arial Unicode MS", "Arial" }, 19);
            if (run.Storage == PlanetStorage.Recovered)
                Notify(L("이전 저장본에서 지구를 복구했습니다.", "Earth restored from backup."));
            metrics.Complete(Intent.Planet);
        }

        private string L(string ko, string en) => English ? en : ko;

        private void Notify(string text)
        {
            notice = text;
            until = Time.unscaledTime + 3;
        }

        private void OnEnable() => scene?.SetVisible(true);

        private void OnDisable()
        {
            EndPointer();
            held.Clear();
            if (modes != null && !modes.InHistory) run.Flush();
            scene?.SetVisible(false);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus) { EndPointer(); held.Clear(); }
        }

        private void OnApplicationPause(bool pause) { if (pause) run?.Flush(); }
        private void OnApplicationQuit() => run?.Flush();

        private void OnDestroy()
        {
            scene?.Dispose();
            if (font != null) Destroy(font);
            if (sidebar != null) Destroy(sidebar);
            if (groundShade != null) Destroy(groundShade);
        }

        private void Update()
        {
            modes.AdvancePlanet(Time.unscaledDeltaTime);
            var rotate = run.Orbiting && !pressed && Time.unscaledTime >= holdOrbitUntil;
            scene.Update(Time.unscaledDeltaTime, rotate, run.Paused);
        }

        private void Clouds()
        {
            metrics.Click(Intent.Clouds);
            scene.Clouds = !scene.Clouds;
            metrics.Complete(Intent.Clouds);
        }

        private void ToggleFullscreen()
        {
            metrics.Click(Intent.Fullscreen);
            Screen.fullScreen = !Screen.fullScreen;
            metrics.Complete(Intent.Fullscreen);
        }

        private void ChangeLanguage()
        {
            metrics.Click(Intent.Language);
            English = !English;
            until = 0;
            metrics.Complete(Intent.Language);
        }

        private void ChangeView()
        {
            var leaving = scene.Lens.Close;
            var action = leaving ? Intent.Planet : Intent.View;
            metrics.Click(action);
            run.Cancel();
            var cell = selected < 0 ? PlanetGrid.Home : selected;
            if (!leaving && !run.World.Terrain.Habitable(cell))
            {
                Notify(L("정착할 수 있는 육지를 선택하세요. Esc로 선택을 지웁니다.",
                    "Choose habitable land. Press Esc to clear the selection."));
                metrics.Complete(action, Failure.Invalid);
                return;
            }
            scene.Lens.ToggleDistance(cell);
            holdOrbitUntil = Time.unscaledTime + 8;
            guideUntil = Time.unscaledTime + 4;
            metrics.Complete(action);
        }

        private void Orbit()
        {
            run.ToggleOrbit();
            holdOrbitUntil = 0;
        }

        private void ChangePower(Blessing choice)
        {
            if (run.Power == choice) run.Cancel();
            else run.Select(choice);
        }

        private void Escape()
        {
            if (run.Tools || run.Power != null) run.Cancel();
            else if (scene.Lens.Close) ChangeView();
            else if (selected >= 0)
            {
                metrics.Click(Intent.Inspect);
                selected = -1;
                until = 0;
                metrics.Complete(Intent.Inspect);
            }
            else if (Screen.fullScreen) ToggleFullscreen();
        }

        private void ToggleHud()
        {
            metrics.Click(Intent.View);
            run.Cancel();
            hidden = !hidden;
            metrics.Complete(Intent.View);
        }

        private void Keys(Event e)
        {
            if (e.type == EventType.KeyUp)
            {
                held.Remove(e.keyCode);
                if (e.keyCode == KeyCode.H && !e.alt && !e.control && !e.command) { e.Use(); history(); }
                return;
            }
            if (e.type != EventType.KeyDown || e.alt || e.control || e.command || !held.Add(e.keyCode)) return;
            switch (e.keyCode)
            {
                case KeyCode.Tab: run.ToggleTools(); break;
                case KeyCode.Space: run.TogglePause(); break;
                case KeyCode.Alpha1: case KeyCode.Keypad1: run.SetSpeed(1); break;
                case KeyCode.Alpha2: case KeyCode.Keypad2: run.SetSpeed(4); break;
                case KeyCode.Alpha3: case KeyCode.Keypad3: run.SetSpeed(16); break;
                case KeyCode.R: ChangePower(Blessing.Rain); break;
                case KeyCode.F: ChangePower(Blessing.Forest); break;
                case KeyCode.V: ChangePower(Blessing.Village); break;
                case KeyCode.O: Orbit(); break;
                case KeyCode.G: ChangeView(); break;
                case KeyCode.L: ChangeLanguage(); break;
                case KeyCode.I: ToggleHud(); break;
                case KeyCode.C: Clouds(); break;
                case KeyCode.F11: ToggleFullscreen(); break;
                case KeyCode.Escape: Escape(); break;
                default: return;
            }
            if (e.keyCode != KeyCode.I) hidden = false;
            e.Use();
        }

        private void EndPointer()
        {
            if (dragging) metrics.Complete(Intent.Rotate);
            pressed = dragging = visitOnRelease = false;
        }

        private void Pointer(Event e, float scale, bool blocked)
        {
            var position = e.mousePosition * scale;
            if (e.type == EventType.Repaint)
            {
                var hover = run.Power == null || blocked || dragging ? -1 : scene.Lens.Pick(position);
                scene.Highlight(hover, hover >= 0 && run.World.CanApply(run.Power.Value, hover));
                return;
            }
            if (e.type == EventType.ScrollWheel && !blocked)
            {
                metrics.Click(Intent.Zoom);
                scene.Lens.Zoom(-e.delta.y / 3f);
                holdOrbitUntil = Time.unscaledTime + 8;
                metrics.Complete(Intent.Zoom);
                e.Use();
                return;
            }
            if (e.type == EventType.MouseDown && e.button == 1)
            {
                Escape();
                e.Use();
                return;
            }
            if (e.button != 0) return;
            if (e.type == EventType.MouseDown && !blocked)
            {
                if (run.Tools) { run.Cancel(); e.Use(); return; }
                visitOnRelease = e.clickCount == 2 && !scene.Lens.Close && run.Power == null;
                start = previous = position;
                pressed = true;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && pressed)
            {
                if (!dragging && (position - start).sqrMagnitude > 16)
                {
                    dragging = true;
                    metrics.Click(Intent.Rotate);
                }
                if (dragging)
                {
                    scene.Lens.Orbit(position.x - previous.x, position.y - previous.y);
                    holdOrbitUntil = Time.unscaledTime + 8;
                    previous = position;
                }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && pressed)
            {
                if (!dragging && !blocked)
                {
                    var cell = scene.Lens.Pick(position);
                    var visit = visitOnRelease && cell >= 0 && cell == selected && run.Power == null;
                    Interact(cell);
                    if (visit) ChangeView();
                }
                EndPointer();
                e.Use();
            }
        }

        private void Interact(int cell)
        {
            if (run.Power is not { } chosen)
            {
                metrics.Click(Intent.Inspect);
                selected = cell;
                if (cell < 0)
                {
                    until = 0;
                    metrics.Complete(Intent.Inspect);
                    return;
                }
                holdOrbitUntil = Time.unscaledTime + 10;
                var local = run.World;
                Notify(L($"주민 {local.PeopleAt(cell)}명    숲 {local.Forest[cell]}%    토양 수분 {local.Moisture[cell]}%",
                    $"Residents {local.PeopleAt(cell)}    Forest {local.Forest[cell]}%    Moisture {local.Moisture[cell]}%"));
                metrics.Complete(Intent.Inspect);
                return;
            }
            if (!run.Apply(cell))
            {
                Notify(L("이곳에는 사용할 수 없습니다. 다른 육지를 선택하세요.", "Not available here. Choose another patch of land."));
                return;
            }
            selected = cell;
            holdOrbitUntil = Time.unscaledTime + 6;
            scene.Invalidate();
            Notify(chosen switch
            {
                Blessing.Rain => L("이틀 동안 비가 내립니다.", "Rain will fall for two days."),
                Blessing.Forest => L("숲이 자라기 시작했습니다.", "A new forest is growing."),
                _ when run.World.Villages == 0 => L("첫 무리가 향할 곳을 정했습니다.", "The band will look for a home here."),
                _ => L($"주민 {Biosphere.Migrants}명이 이주했습니다.", $"{Biosphere.Migrants} people moved here.")
            });
        }

        // The playing surface stays visible behind a single soft edge. Only the text is interactive.
        private static Texture2D Fade(bool horizontal)
        {
            const int samples = 64;
            var texture = new Texture2D(horizontal ? samples : 1, horizontal ? 1 : samples, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[samples];
            for (var i = 0; i < samples; i++)
            {
                var t = i / (samples - 1f);
                var opacity = horizontal ? .94f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.62f, 1, t)))
                    : .83f * (1 - Mathf.SmoothStep(0, 1, t));
                pixels[i] = new Color(.015f, .052f, .085f, opacity);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void Text(Rect rect, string value, Color color, int size = 16, bool bold = false,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint) return;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            label.normal.textColor = Shadow;
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), value, label);
            label.normal.textColor = color;
            GUI.Label(rect, value, label);
        }

        private bool Command(Rect rect, string caption, string key, bool active = false)
        {
            var hover = rect.Contains(Event.current.mousePosition);
            var keyWidth = Mathf.Max(20, key.Length * 10 + 8);
            Text(new Rect(rect.x + (hover ? 4 : 0), rect.y, rect.width - keyWidth - 5, rect.height),
                caption, hover || active ? Mint : Paper, 17, active || hover);
            Text(new Rect(rect.xMax - keyWidth, rect.y, keyWidth, rect.height), key, hover ? Paper : Haze,
                14, false, TextAnchor.MiddleRight);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void Toolkit(float height)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(0, 0, 435, height), sidebar);
            var world = run.World;
            var day = world.Tick / Biosphere.TicksPerDay + 1;
            const float x = 32, width = 246;
            var y = (height - 626) / 2;
            Rect Row(float offset) => new Rect(x, y + offset, width, 36);
            if (Command(Row(0), L("닫기", "Close"), "Tab")) run.ToggleTools();
            Text(Row(51), L($"{day:N0}일째     인구 {world.Population:N0}명",
                $"Day {day:N0}     Population {world.Population:N0}"), Mint, 17, true);
            Text(Row(78), L($"정착지 {world.Villages:N0}곳    숲 {world.Trees:N0}곳",
                $"Towns {world.Villages:N0}    Forests {world.Trees:N0}"), Haze, 15);

            if (Command(Row(131), L("비 내리기", "Send rain"), "R")) ChangePower(Blessing.Rain);
            if (Command(Row(167), L("숲 키우기", "Grow a forest"), "F")) ChangePower(Blessing.Forest);
            if (Command(Row(203), run.World.Villages == 0 ? L("첫 무리 이끌기", "Guide the band") : L("이주 이끌기", "Guide settlers"), "V")) ChangePower(Blessing.Village);

            if (Command(Row(254), run.Paused ? L("계속하기", "Resume") : L("일시 정지", "Pause"), "Space"))
                run.TogglePause();
            for (var i = 0; i < 3; i++)
            {
                var rate = 1 << (2 * i);
                var rect = new Rect(x + i * 91, y + 290, 64, 36);
                if (Command(rect, rate + "×", (i + 1).ToString(), run.Speed == rate)) run.SetSpeed(rate);
            }

            if (Command(Row(343), scene.Lens.Close ? L("지구 보기", "Return to orbit") : L("지상 보기", "Visit the ground"), "G"))
                ChangeView();
            if (Command(Row(379), run.Orbit ? L("자전 멈추기", "Stop orbit") : L("자전 시작하기", "Start orbit"), "O")) Orbit();
            if (Command(Row(415), scene.Clouds ? L("구름 숨기기", "Hide clouds") : L("구름 표시", "Show clouds"), "C")) Clouds();
            if (Command(Row(451), Screen.fullScreen ? L("창으로 보기", "Windowed mode") : L("전체 화면", "Full screen"), "F11"))
                ToggleFullscreen();
            if (Command(Row(487), L("화면 정보 숨기기", "Hide interface"), "I")) ToggleHud();
            if (Command(Row(538), L("역사 실험", "History experiment"), "H")) { history(); return; }
            if (Command(Row(574), L("English", "한국어"), "L")) ChangeLanguage();
        }

        private void Caption(float width, float y, string text, Color color)
        {
            var left = run.Tools ? 300f : 0;
            Text(new Rect(left + 12, y, width - left - 24, 42), text, color, 16, true, TextAnchor.MiddleCenter);
        }

        private void OnGUI()
        {
            var e = Event.current;
            Keys(e);
            if (!enabled) return;
            if (label == null)
                label = new GUIStyle(GUI.skin.label) { font = font, richText = false, wordWrap = true, padding = new RectOffset() };
            var old = GUI.matrix;
            var scale = Mathf.Max(.01f, Mathf.Min(Screen.width / 1000f, Screen.height / 720f));
            var width = Screen.width / scale;
            var height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                var menu = new Rect(28, height - 58, 98, 40);
                var controls = run.Tools ? new Rect(0, 0, 301, height) : menu;
                if (run.Tools) Toolkit(height);
                else if (!hidden)
                {
                    var hasCaption = run.Power != null || run.Paused || Time.unscaledTime < guideUntil;
                    var depth = Time.unscaledTime < until ? 148 : hasCaption || scene.Lens.NearView > .05f ? 90 : 0;
                    if (depth > 0 && e.type == EventType.Repaint)
                        GUI.DrawTexture(new Rect(0, height - depth, width, depth), groundShade);
                    if (Command(menu, L("도구", "Tools"), "Tab")) run.ToggleTools();
                }
                if (!enabled) return;
                Pointer(e, scale, !hidden && controls.Contains(e.mousePosition));
                if (run.Storage is PlanetStorage.Conflict or PlanetStorage.Unavailable or PlanetStorage.Retry)
                {
                    if (e.type == EventType.Repaint)
                        GUI.DrawTextureWithTexCoords(new Rect(0, 0, width, 100), groundShade, new Rect(0, 1, 1, -1));
                    Caption(width, 13, run.Storage switch
                    {
                        PlanetStorage.Conflict => L("다른 창에서 저장했습니다. 다시 열기 전까지 저장을 중단합니다.", "Another window saved this world. Reopen it to resume saving."),
                        PlanetStorage.Unavailable => L("지구를 열 수 없어 임시 세계로 시작했습니다. 저장하지 않습니다.", "Cannot read this planet. Playing a temporary world without saving."),
                        _ => L("저장하지 못했습니다. 다음 저장 시 다시 시도합니다.", "Save failed. Will retry at the next save.")
                    }, Paper);
                }
                if (hidden) return;
                if (Time.unscaledTime < until) Caption(width, height - 99, notice, Paper);
                if (run.Tools) return;
                if (run.Power is { } power)
                {
                    var name = power switch
                    {
                        Blessing.Rain => L("비 내리기", "Rain"),
                        Blessing.Forest => L("숲 키우기", "Forest"),
                        _ => run.World.Villages == 0 ? L("첫 무리 이끌기", "Guide the band") : L("이주 이끌기", "Guide settlers")
                    };
                    Caption(width, height - 59, name + L("    육지 선택    Esc 취소", "    Choose land    Esc to cancel"), Mint);
                }
                else if (run.Paused)
                    Caption(width, height - 59, L("일시 정지    Space 계속", "Paused    Space to resume"), Paper);
                else if (Time.unscaledTime < guideUntil)
                    Caption(width, height - 59, scene.Lens.Close
                        ? L("드래그로 이동    휠로 확대    G 지구로", "Drag to move    Scroll to zoom    G for orbit")
                        : L("드래그로 회전    육지 더블클릭으로 지상 보기", "Drag to rotate    Double-click land to visit"), Haze);
                else if (run.Speed != 1)
                    Text(new Rect(width - 132, height - 58, 104, 40), run.Speed + "×", Mint, 17, true, TextAnchor.MiddleRight);
            }
            finally { GUI.matrix = old; }
        }
    }
}
