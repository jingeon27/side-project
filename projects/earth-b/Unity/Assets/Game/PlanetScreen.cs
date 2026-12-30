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
        private bool pressed, dragging, hidden;
        private float holdOrbitUntil;
        private int selected = -1;
        private Vector2 start, previous;
        private string notice;
        private float until;
        private static readonly Color Paper = new Color32(234, 246, 238, 255);
        private static readonly Color Haze = new Color32(165, 195, 213, 255);
        private static readonly Color Mint = new Color32(155, 237, 205, 255);
        private static readonly Color Night = new Color32(10, 24, 39, 239);
        private static readonly Color Sea = new Color32(32, 55, 72, 249);
        private static readonly Color Hover = new Color32(55, 83, 98, 255);
        public bool English { get; set; }

        internal void Open(Camera lens, PlayModes playModes, Metrics recorder, Action openHistory)
        {
            metrics = recorder;
            history = openHistory;
            modes = playModes;
            scene = new PlanetScene(lens, run.World);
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
                case KeyCode.I:
                    metrics.Click(Intent.View);
                    run.Cancel();
                    hidden = !hidden;
                    metrics.Complete(Intent.View);
                    break;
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
            pressed = dragging = false;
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
                if (!dragging && !blocked) Interact(scene.Lens.Pick(position));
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
                Notify(L($"주민 {local.Residents[cell]}명    숲 {local.Forest[cell]}%    토양 수분 {local.Moisture[cell]}%",
                    $"Residents {local.Residents[cell]}    Forest {local.Forest[cell]}%    Moisture {local.Moisture[cell]}%"));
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
                _ => L("마을이 생겼습니다.", "A village has been founded.")
            });
        }

        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void Text(Rect rect, string value, Color color, int size = 16, bool bold = false, bool center = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = color;
            label.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            GUI.Label(rect, value, label);
        }

        private bool Button(Rect rect, string value, bool active = false)
        {
            Fill(rect, active ? Mint : rect.Contains(Event.current.mousePosition) ? Hover : Sea);
            Text(rect, value, active ? Night : Paper, 16, true, true);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void Toolkit(Rect area)
        {
            Fill(area, Night);
            var x = area.x + 22;
            var y = area.y + 17;
            var world = run.World;
            var day = world.Tick / Biosphere.TicksPerDay + 1;
            Text(new Rect(x, y, 180, 40), L($"{day:N0}일째", $"Day {day:N0}"), Paper, 24, true);
            if (Button(new Rect(x + 188, y + 2, 92, 34), L("Tab  닫기", "Tab  Close"))) run.ToggleTools();
            var state = run.Paused ? L("일시 정지", "Paused") : run.Speed + "×";
            Text(new Rect(x, y + 47, 282, 32), L($"인구 {world.Population:N0}명    {state}",
                $"Population {world.Population:N0}    {state}"), Mint, 17, true);
            Text(new Rect(x, y + 77, 284, 28), L($"정착지 {world.Villages:N0}곳    숲 {world.Trees:N0}칸",
                $"Settlements {world.Villages:N0}    Forest cells {world.Trees:N0}"), Haze, 15);
            if (Button(new Rect(x, y + 123, 280, 39), L("R      비 내리기", "R      Send rain"))) run.Select(Blessing.Rain);
            if (Button(new Rect(x, y + 168, 280, 39), L("F      숲 키우기", "F      Grow a forest"))) run.Select(Blessing.Forest);
            if (Button(new Rect(x, y + 213, 280, 39), L("V      마을 세우기", "V      Found a village"))) run.Select(Blessing.Village);
            for (var i = 0; i < 3; i++)
            {
                var rate = 1 << (2 * i);
                if (Button(new Rect(x + i * 96, y + 276, 88, 38), $"{i + 1}   {rate}×", run.Speed == rate))
                    run.SetSpeed(rate);
            }
            if (Button(new Rect(x, y + 320, 280, 38), run.Paused ? L("Space    계속", "Space    Resume") :
                L("Space    잠시 멈춤", "Space    Pause"))) run.TogglePause();
            if (Button(new Rect(x, y + 368, 136, 37), L("O  자동 자전", "O  Orbit"), run.Orbit)) Orbit();
            if (Button(new Rect(x + 144, y + 368, 136, 37), L("C  구름", "C  Clouds"), scene.Clouds)) Clouds();
            if (Button(new Rect(x, y + 411, 136, 37), scene.Lens.Close ?
                L("G  지구 보기", "G  Orbit view") : L("G  지상 보기", "G  Land"))) ChangeView();
            if (Button(new Rect(x + 144, y + 411, 136, 37), L("F11  전체 화면", "F11  Fullscreen"))) ToggleFullscreen();
            if (Button(new Rect(x + 144, y + 454, 136, 37), L("L  English", "L  한국어"))) ChangeLanguage();
            if (Button(new Rect(x, y + 454, 136, 37), L("H  역사 실험", "H  History")))
            {
                history();
                return;
            }
            Text(new Rect(x, y + 498, 280, 28), L("드래그로 회전하고 휠로 확대합니다.", "Drag to turn, scroll to zoom."), Haze, 15);
            Text(new Rect(x, y + 524, 280, 28), L("I  화면 정보 숨기기", "I  Hide screen information"), Haze, 15);
            Text(new Rect(x, y + 550, 280, 28), L("도구가 열려 있어도 시간은 흐릅니다.",
                "Opening tools does not pause time."), Haze, 15);
        }

        private void Banner(float width, float y, string text, Color color)
        {
            var rect = new Rect((width - 570) * .5f, y, 570, 44);
            Fill(rect, Night);
            Text(rect, text, color, 16, true, true);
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
                var controls = run.Tools ? new Rect(26, (height - 610) / 2, 324, 610) : new Rect(24, height - 61, 114, 37);
                if (run.Tools) Toolkit(controls);
                else if (!hidden && Button(controls, L("Tab   도구", "Tab   Tools"))) run.ToggleTools();
                if (!enabled) return;
                Pointer(e, scale, !hidden && controls.Contains(e.mousePosition));
                if (run.Storage is PlanetStorage.Conflict or PlanetStorage.Unavailable or PlanetStorage.Retry)
                    Banner(width, 13, run.Storage switch
                    {
                        PlanetStorage.Conflict => L("다른 창에서 저장했습니다. 다시 열기 전까지 저장을 중단합니다.", "Another window saved this world. Reopen it to resume saving."),
                        PlanetStorage.Unavailable => L("지구를 열 수 없어 임시 세계로 시작했습니다. 저장하지 않습니다.", "Cannot read this planet. Playing a temporary world without saving."),
                        _ => L("저장하지 못했습니다. 다음 저장 시 다시 시도합니다.", "Save failed. Will retry at the next save.")
                    }, Paper);
                if (hidden) return;
                if (Time.unscaledTime < until) Banner(width, height - 114, notice, Paper);
                if (run.Power is { } power)
                {
                    var name = power switch
                    {
                        Blessing.Rain => L("비 내리기", "Rain"),
                        Blessing.Forest => L("숲 키우기", "Forest"),
                        _ => L("마을 세우기", "Village")
                    };
                    Banner(width, height - 63, name + L("     육지를 클릭하세요     Esc  취소", "     Select land     Esc  Cancel"), Mint);
                }
                else if (run.Paused && !run.Tools)
                    Banner(width, height - 63, L("일시 정지     Space  계속", "Paused     Space  Resume"), Paper);
            }
            finally { GUI.matrix = old; }
        }
    }
}
