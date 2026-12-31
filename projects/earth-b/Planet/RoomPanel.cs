using Godot;

namespace EarthB.Planet;

internal partial class RoomPanel : Control
{
    public event Action<string>? Join;
    public event Action? Host;
    public event Action? Leave;
    public event Action? Copy;
    public event Action? Stop;
    public event Action? Cancel;
    public event Action? ToggleVoice;
    public event Action<int>? Level;
    public event Action<int>? Mute;

    private static readonly Color Paper = new("fffdf3"), Quiet = new("d1dee4"), Mint = new("98f2d6"),
        Gold = new("ffdc9c"), Ink = new("09252c"), Warning = new("ffb49f");
    private static readonly string[] Faces = ["Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial"];
    private readonly SystemFont sans = new() { FontNames = Faces };
    private readonly SystemFont bold = new() { FontNames = Faces, FontWeight = 700 };
    private readonly GradientTexture2D shade = new()
    {
        Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new(.5f, .5f), FillTo = new(1, .5f),
        Gradient = new Gradient
        {
            Offsets = [0, .55f, 1],
            Colors = [new Color("041522ee"), new Color("041522bb"), new Color("04152200")]
        }
    };
    private const int Width = 520;
    private readonly Control content = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly LineEdit link = new()
    {
        Secret = true, MaxLength = 2048, ClearButtonEnabled = true,
        VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Password, KeepEditingOnTextSubmit = true
    };
    private readonly Label title, description, hint, message, warning;
    private readonly Button close, join, host, leave, copy, stop, confirm, back;
    private readonly HSlider volume = new() { MinValue = 0, MaxValue = 100, Step = 5 };
    private readonly Button sound;
    private readonly Label talk, peers;
    private readonly Button[] people = new Button[7];
    private readonly int[] ids = new int[7];
    private bool english;
    private string T(string ko, string en) => english ? en : ko;

    public RoomPanel()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(content);
        content.SetAnchorsPreset(LayoutPreset.Center);
        title = Caption(0, 44, 31, Paper, true);
        close = Command(398, 0, 122, () => Cancel?.Invoke());
        description = Caption(57, 50, 17, Quiet);
        Place(link, 0, 125, 377, 50);
        link.AddThemeFontOverride("font", sans);
        link.AddThemeFontSizeOverride("font_size", 17);
        link.AddThemeColorOverride("font_color", Paper);
        link.AddThemeColorOverride("font_placeholder_color", Quiet);
        link.AddThemeColorOverride("caret_color", Mint);
        link.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color("03111cac"), BorderColor = Quiet, BorderWidthBottom = 1, ContentMarginLeft = 14
        });
        link.AddThemeStyleboxOverride("focus", Underline(Mint));
        link.TextSubmitted += _ => Submit();
        join = Command(392, 125, 128, Submit, primary: true);
        link.TextChanged += value => join.Disabled = string.IsNullOrWhiteSpace(value);
        copy = Command(0, 125, 238, () => Copy?.Invoke(), primary: true);
        leave = Command(254, 125, 266, () => Leave?.Invoke());
        host = Command(0, 202, Width, () => Host?.Invoke());
        talk = Caption(193, 38, 16, Paper, true);
        sound = Command(0, 236, 209, () => ToggleVoice?.Invoke());
        Place(volume, 229, 236, 291, 50);
        volume.AddThemeStyleboxOverride("slider", new StyleBoxFlat { BgColor = new Color("c3e3ff50"), ContentMarginTop = 2, ContentMarginBottom = 2 });
        var fill = new StyleBoxFlat { BgColor = Mint, ContentMarginTop = 2, ContentMarginBottom = 2 };
        volume.AddThemeStyleboxOverride("grabber_area", fill);
        volume.AddThemeStyleboxOverride("grabber_area_highlight", fill);
        var sliding = false;
        volume.DragStarted += () => sliding = true;
        volume.ValueChanged += value =>
        {
            if (!sliding) Level?.Invoke((int)value);
        };
        volume.DragEnded += changed => { sliding = false; if (changed) Level?.Invoke((int)volume.Value); };
        peers = Caption(295, 40, 15, Quiet);
        foreach (var index in Enumerable.Range(0, people.Length))
            people[index] = Command(149 + index * 53, 290, 52, () => Mute?.Invoke(ids[index]));
        hint = Caption(254, 36, 15, Quiet);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        stop = Command(0, 305, Width, () => ShowConfirmation(true), danger: true);
        warning = Caption(295, 46, 16, Warning, true);
        back = Command(0, 352, 246, () => ShowConfirmation(false));
        confirm = Command(274, 352, 246, () =>
        {
            ShowConfirmation(false);
            Stop?.Invoke();
        }, danger: true);
        message = Caption(412, 60, 16, Gold);
        message.HorizontalAlignment = HorizontalAlignment.Center;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, .55f));
        DrawTextureRect(shade, new Rect2(Size * .5f - new Vector2(610, 445), 1220, 890), false);
    }

    public void Open(bool english, bool connected, bool ownServer, bool localRunning)
    {
        this.english = english;
        var canStop = ownServer || localRunning;
        title.Text = T("함께 키우는 지구", "Shared Earth");
        close.Text = T("닫기   Esc", "Close   Esc");
        description.Text = connected
            ? T("초대 링크를 받은 사람은 누구나 이 지구에 참여할 수 있습니다.",
                "Anyone with your invite link can join this Earth.")
            : T("초대 링크로 참여하거나 같은 네트워크에서 서버를 여세요.",
                "Join with an invite link or host on your local network.");
        link.PlaceholderText = T("초대 링크 붙여넣기", "Paste an invite link");
        link.Text = "";
        join.Disabled = true;
        join.Text = T("연결", "Join");
        host.Text = localRunning ? T("내 서버 접속", "Join my server") : T("LAN 서버 열기", "Host on LAN");
        copy.Text = T("초대 링크 복사", "Copy invite link");
        leave.Text = T("내 지구로 돌아가기", "Return to my Earth");
        hint.Text = canStop
            ? T("이 컴퓨터에서 서버가 실행 중입니다.", "A server is running on this computer.")
            : T("개인 지구와 공유 지구는 따로 저장됩니다.", "Your personal Earth is saved separately.");
        stop.Text = T("이 컴퓨터의 서버 종료", "Stop server on this computer");
        warning.Text = T("서버를 종료하면 접속한 모두의 연결이 끊깁니다.", "Stopping the server disconnects everyone.");
        back.Text = T("계속 실행", "Keep running");
        confirm.Text = T("서버 종료", "Stop server");
        link.Visible = join.Visible = host.Visible = !connected;
        copy.Visible = leave.Visible = connected;
        talk.Visible = sound.Visible = volume.Visible = connected;
        talk.Text = T("Q를 누르는 동안만 말하기     ·     Y로 동료 음소거", "Hold Q to speak     ·     Y to mute players");
        peers.Visible = false;
        foreach (var person in people) person.Visible = false;
        var footer = connected ? 350 : 254;
        Shift(hint, footer);
        Shift(stop, footer + 50);
        Shift(warning, footer + 40);
        Shift(confirm, footer + 97);
        Shift(back, footer + 97);
        var bottom = footer + (canStop ? 155 : 43);
        Shift(message, bottom);
        content.OffsetLeft = -Width / 2;
        content.OffsetRight = Width / 2;
        content.OffsetTop = -bottom / 2;
        content.OffsetBottom = bottom / 2 + 60;
        SetMessage("");
        warning.Visible = back.Visible = confirm.Visible = false;
        stop.Visible = canStop;
        Visible = true;
        if (connected) copy.GrabFocus();
        else
        {
            link.GrabFocus();
            link.Edit();
        }
    }

    public void SetVoices(VoiceChat chat, int[] others)
    {
        volume.SetValueNoSignal(chat.Volume);
        sound.Text = chat.Volume == 0 ? T("대화 소리 켜기", "Unmute voice") :
            T($"대화 음량   {chat.Volume}%", $"Voice   {chat.Volume}%");
        peers.Visible = others.Length > 0;
        peers.Text = T("동료별 음소거", "Mute players");
        for (var i = 0; i < people.Length; i++)
        {
            var button = people[i];
            button.Visible = i < others.Length;
            if (!button.Visible) continue;
            ids[i] = others[i];
            var off = chat.IsMuted(ids[i]);
            button.Text = off ? $"×{ids[i]}" : ids[i].ToString();
            button.TooltipText = off ? T($"동료 {ids[i]} 듣기", $"Unmute player {ids[i]}") :
                T($"동료 {ids[i]} 음소거", $"Mute player {ids[i]}");
            button.AddThemeColorOverride("font_color", off ? Warning : Mint);
        }
    }

    public void SetMessage(string text) => message.Text = text;

    public void Dismiss()
    {
        link.Text = "";
        message.Text = "";
        Visible = false;
    }

    private void Submit()
    {
        if (!join.Disabled) Join?.Invoke(link.Text.Trim());
    }

    private void ShowConfirmation(bool show)
    {
        stop.Visible = !show;
        warning.Visible = back.Visible = confirm.Visible = show;
        if (show) back.GrabFocus();
        else stop.GrabFocus();
    }

    private static void Shift(Control child, int y) => child.Position = new(child.Position.X, y);

    private void Place(Control child, int x, int y, int width, int height)
    {
        content.AddChild(child);
        child.Position = new(x, y);
        child.Size = new(width, height);
    }

    private Label Caption(int y, int height, int size, Color color, bool heavy = false)
    {
        var label = new Label
        {
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontOverride("font", heavy ? bold : sans);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        Place(label, 0, y, Width, height);
        return label;
    }

    private static StyleBoxFlat Underline(Color color) => new()
    {
        BgColor = Colors.Transparent, BorderColor = color, BorderWidthBottom = 2
    };

    private Button Command(int x, int y, int width, Action action, bool primary = false, bool danger = false)
    {
        var button = new Button { MouseDefaultCursorShape = CursorShape.PointingHand };
        button.AddThemeFontOverride("font", bold);
        button.AddThemeFontSizeOverride("font_size", 17);
        button.AddThemeColorOverride("font_color", primary ? Ink : danger ? Warning : Paper);
        button.AddThemeColorOverride("font_hover_color", primary ? Ink : Gold);
        button.AddThemeColorOverride("font_focus_color", primary ? Ink : Gold);
        button.AddThemeColorOverride("font_pressed_color", primary ? Ink : Mint);
        button.AddThemeColorOverride("font_disabled_color", Quiet);
        button.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = primary ? Mint : Colors.Transparent });
        button.AddThemeStyleboxOverride("disabled", new StyleBoxFlat { BgColor = new Color("91b4c02e") });
        button.AddThemeStyleboxOverride("hover", new StyleBoxFlat { BgColor = primary ? Paper : new Color("ffffff12") });
        button.AddThemeStyleboxOverride("pressed", new StyleBoxFlat { BgColor = primary ? Gold : new Color("ffffff20") });
        button.AddThemeStyleboxOverride("focus", Underline(primary ? Paper : Gold));
        button.Pressed += action;
        Place(button, x, y, width, 50);
        return button;
    }
}
