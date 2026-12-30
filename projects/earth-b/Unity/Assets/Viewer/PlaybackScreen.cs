using System;
using System.Collections.Generic;
using UnityEngine;

namespace EarthB.Viewer
{
    // Common two-dimensional canvas. Only a live game may advance a world or issue commands.
    public abstract class PlaybackScreen : MonoBehaviour
    {
        protected static readonly Color Ink = new Color32(238, 239, 217, 255);
        protected static readonly Color Muted = new Color32(165, 189, 177, 255);
        protected static readonly Color Accent = new Color32(181, 235, 161, 255);
        private static readonly Color Inactive = new Color32(124, 150, 143, 255);
        protected static readonly Color Dark = new Color32(18, 36, 39, 255);
        protected static readonly Color Gold = new Color32(255, 215, 137, 255);
        protected static readonly Color Water = new Color32(156, 223, 244, 255);
        protected static readonly Color Button = new Color32(46, 72, 73, 255);
        private static readonly string[] Ko = { "위", "아래", "왼쪽", "오른쪽", "줍기", "놓기", "먹기", "대기" };
        private static readonly string[] En = { "Up", "Down", "Left", "Right", "Pick", "Drop", "Eat", "Wait" };
        private readonly MapTexture[] maps = { new MapTexture(), new MapTexture() };
        protected int cursor, person;
        protected bool playing, english, personal, follow;
        protected string message;
        private int speed = 1;
        private float elapsed;
        private bool sound = true;
        private bool dragging;
        private AudioClip click;
        private AudioSource speaker;
        private Font font;
        private GUIStyle label;
        private GUIStyle hit;
        private float clearAt;
        private float fpsStart;
        private int steps;
        private float rate;
        protected abstract int First { get; }
        protected abstract int Last { get; }
        protected abstract string Title { get; }
        protected abstract void Body();
        protected abstract void Advance();
        protected abstract void Focus(int id);
        protected abstract void Seek(int tick);
        protected virtual bool ClockLocked => false;
        protected virtual bool CanGrow => false;
        protected virtual void Escape() { playing = false; }
        protected virtual IEnumerable<int> Markers => Array.Empty<int>();
        public Action<string, bool> Activity;

        public static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index < 0 ? null : index + 1 < args.Length ? args[index + 1] : "";
        }

        protected string L(string ko, string en) => english ? en : ko;
        protected string ActionName(int id) => id < 0 ? "-" : (english ? En : Ko)[id];

        protected virtual void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo",
                "Noto Sans CJK KR", "Arial Unicode MS", "Arial" }, 19);
            speaker = gameObject.AddComponent<AudioSource>();
            click = AudioClip.Create("Tap", 1600, 1, 44100, false);
            var samples = new float[1600];
            for (var i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Sin(i * .1f) * .065f * Mathf.Exp(-i / 280f);
            click.SetData(samples, 0);
        }

        protected virtual void OnDestroy()
        {
            foreach (var m in maps) m.Dispose();
            if (font != null) Destroy(font);
            if (click != null) Destroy(click);
        }

        protected void Notice(string text)
        {
            message = text;
            clearAt = Time.unscaledTime + 5;
        }

        protected void Track(string action, Action run)
        {
            Activity?.Invoke(action, false);
            run();
            Activity?.Invoke(action, true);
        }

        protected void Update()
        {
            if (Time.unscaledTime >= clearAt) message = null;
            if (!playing || ClockLocked) return;
            elapsed += Time.unscaledDeltaTime;
            // Bound per-frame work without skipping simulation steps.
            var period = 1f / (4 * speed);
            for (var n = 0; n < 8 && (speed == 0 || elapsed >= period); n++)
            {
                if (cursor == Last && !CanGrow) { playing = false; break; }
                if (speed != 0) elapsed -= period;
                Advance();
                steps++;
                if (!playing) break;
            }
            var seconds = Time.unscaledTime - fpsStart;
            if (seconds < 1) return;
            rate = steps / seconds;
            steps = 0;
            fpsStart = Time.unscaledTime;
        }

        private void TogglePlay()
        {
            Track(playing ? "Pause" : "Play", () =>
            {
                if (!playing && cursor == Last && !CanGrow) Seek(First);
                playing = !playing;
                elapsed = steps = 0;
                fpsStart = Time.unscaledTime;
            });
        }

        protected void Jump(int tick)
        {
            playing = false;
            Track("Seek", () => Seek(Mathf.Clamp(tick, First, Last)));
        }

        private void Step(int direction)
        {
            playing = false;
            Track("Step", () =>
            {
                if (direction > 0 && cursor == Last && CanGrow) Advance();
                else Seek(Mathf.Clamp(cursor + direction, First, Last));
            });
        }

        protected void Pin(int id)
        {
            Track("Pin", () => Focus(id));
        }

        protected static void Fill(Rect rect, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            var before = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = before;
        }

        protected void Text(float x, float y, float width, float height, string text, int size = 16,
            Color? tint = null, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint) return;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = tint ?? Ink;
            label.alignment = anchor;
            GUI.Label(new Rect(x, y, width, height), text, label);
        }

        protected bool Press(float x, float y, float w, float h, string text, bool active = false,
            bool enabled = true, int size = 15)
        {
            var area = new Rect(x, y, w, h);
            var hover = enabled && area.Contains(Event.current.mousePosition);
            var row = w >= 240;
            var color = !enabled ? Inactive : hover ? Gold : active ? Accent : Water;
            if (enabled && (active || hover))
            {
                var mark = row ? new Rect(x, y + h * .26f, 2, h * .48f)
                    : new Rect(x + w * .33f, y + h - 3, w * .34f, 2);
                Fill(mark, color);
            }
            var inset = row ? 10 : 3;
            Text(x + inset, y, w - inset - 3, h, text, size, color, enabled && (active || hover),
                row ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            var previous = GUI.enabled;
            GUI.enabled = enabled;
            var clicked = GUI.Button(area, GUIContent.none, hit);
            GUI.enabled = previous;
            if (!clicked || !enabled) return false;
            if (sound) speaker.PlayOneShot(click);
            GUI.FocusControl(null);
            return true;
        }

        protected int DrawMap(int index, Rect rect, MapFrame frame, int size, int focusCell = -1,
            IReadOnlyList<int> path = null)
        {
            var map = maps[index];
            if (Event.current.type == EventType.Repaint)
            {
                map.Draw(rect, frame, size, person, focusCell, personal, path, follow);
                return -1;
            }
            var e = Event.current;
            if (!rect.Contains(e.mousePosition) || e.type != EventType.MouseDown || e.button != 0) return -1;
            e.Use();
            return map.CellAt(rect, e.mousePosition, size);
        }

        protected void SelectPerson(MapFrame frame, int cell)
        {
            for (var i = 1; i <= frame.people.Length; i++)
            {
                var id = (person + i) % frame.people.Length;
                if (frame.people[id].cell == cell) { Pin(id); return; }
            }
        }

        protected void PersonPicker(float x, float y, int count, string name, bool enabled = true)
        {
            if (Press(x, y, 37, 36, "<", false, enabled)) Pin((person + count - 1) % count);
            Text(x + 42, y, 184, 36, name, 19, Ink, true, TextAnchor.MiddleCenter);
            if (Press(x + 231, y, 37, 36, ">", false, enabled)) Pin((person + 1) % count);
        }

        protected void Legend(float x, float y)
        {
            Text(x, y, 260, 27, L("황토색  마른 흙   물결  젖은 흙", "Ochre  Dry       Waves  Wet"), 15, Muted);
            Text(x, y + 25, 280, 27, L("낱알   초록 싹   황금 이삭", "Grain     Green sprout     Gold crop"), 15, Gold);
            Text(x, y + 50, 280, 27, L("빨간 밑줄은 포만도 0", "Red underline means hungry"), 15, Muted);
        }

        protected void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { font = font, wordWrap = true, richText = false,
                    clipping = TextClipping.Clip, padding = new RectOffset() };
                hit = new GUIStyle(GUIStyle.none);
            }
            var previous = GUI.matrix;
            var scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            Fill(new Rect(0, 0, Screen.width, Screen.height), Dark);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280 * scale) / 2,
                (Screen.height - 720 * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            try
            {
                var e = Event.current;
                if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() != "seed")
                {
                    if (e.keyCode == KeyCode.Escape) { Escape(); e.Use(); }
                    if (!ClockLocked && e.keyCode == KeyCode.Space) { TogglePlay(); e.Use(); }
                    if (!ClockLocked && e.keyCode == KeyCode.RightArrow) { Step(1); e.Use(); }
                    if (!ClockLocked && e.keyCode == KeyCode.LeftArrow) { Step(-1); e.Use(); }
                }
                Text(32, 14, 550, 38, Title, 20, Ink, true);
                Text(592, 14, 240, 38, L($"{cursor / 4 + 1}일   {cursor}틱", $"Day {cursor / 4 + 1}   Tick {cursor}"), 18, Gold);
                if (Press(982, 15, 144, 35, sound ? L("소리 켜짐", "Sound on") : L("소리 꺼짐", "Sound off")))
                    Track("Sound", () => sound = !sound);
                if (Press(1136, 15, 111, 35, L("English", "한국어"))) Track("Language", () => english = !english);
                Fill(new Rect(32, 62, 1215, 1), Button);
                Body();
                Transport();
                if (!string.IsNullOrEmpty(message))
                {
                    Fill(new Rect(308, 556, 668, 50), Dark);
                    Text(318, 556, 648, 50, message, 16, Gold, true, TextAnchor.MiddleCenter);
                }
            }
            finally { GUI.matrix = previous; }
        }

        private void Transport()
        {
            Fill(new Rect(32, 620, 1215, 1), Button);
            if (Press(32, 644, 55, 44, "-1", false, !ClockLocked && cursor > First)) Step(-1);
            if (Press(93, 644, 93, 44, playing ? L("정지", "Pause") : L("재생", "Play"), true, !ClockLocked))
                TogglePlay();
            if (Press(192, 644, 55, 44, "+1", false, !ClockLocked && (cursor < Last || CanGrow))) Step(1);
            if (Press(256, 644, 81, 44, speed == 0 ? L("최대", "Max") : speed + "x", false, !ClockLocked))
                Track("Speed", () => { speed = speed == 1 ? 4 : speed == 4 ? 0 : 1; elapsed = 0; });
            var bar = new Rect(365, 635, 618, 35);
            var evt = Event.current;
            if (evt.type == EventType.MouseDown && evt.button == 0 && bar.Contains(evt.mousePosition) && !ClockLocked)
            {
                Activity?.Invoke("Seek", false);
                playing = false;
                dragging = true;
                GUI.FocusControl(null);
            }
            if (dragging && (evt.type == EventType.MouseDown || evt.type == EventType.MouseDrag || evt.type == EventType.MouseUp))
            {
                Seek(Mathf.RoundToInt(Mathf.Lerp(First, Last, (evt.mousePosition.x - bar.x) / bar.width)));
                if (evt.type == EventType.MouseUp) { dragging = false; Activity?.Invoke("Seek", true); }
                evt.Use();
            }
            float At(int tick) => bar.x + Mathf.InverseLerp(First, Last, tick) * bar.width;
            Fill(new Rect(bar.x, 651, bar.width, 5), Button);
            Fill(new Rect(bar.x, 651, At(cursor) - bar.x, 5), Accent);
            foreach (var mark in Markers)
                if (mark >= First && mark <= Last) Fill(new Rect(At(mark), 644, 2, 18), Gold);
            Fill(new Rect(At(cursor) - 4, 643, 8, 21), Ink);
            Text(365, 668, 160, 26, First.ToString(), 14, Muted);
            Text(826, 668, 157, 26, Last.ToString(), 14, Muted, false, TextAnchor.MiddleRight);
            if (ClockLocked) return;
            var hint = playing ? L($"Space  정지    초당 {rate:F1}틱", $"Space  Pause    {rate:F1} ticks/s")
                : L("Space  재생    ← →  한 틱", "Space  Play    ← →  Step");
            Text(1004, 644, 242, 44, hint, 15, Muted, false, TextAnchor.MiddleRight);
        }
    }
}
