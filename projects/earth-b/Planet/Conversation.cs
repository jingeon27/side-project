using EarthB.Online;
using EarthB.Presentation;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private VoiceChat voice = null!;
    private readonly Label speaking = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore,
        Visible = false
    };
    private bool accepted;
    private double talkStart;

    private void SetupVoice(CanvasLayer layer)
    {
        voice = new VoiceChat(this);
        voice.SetVolume(preferences.GetValue("world", "voice", 75).AsInt32());
        layer.AddChild(speaking);
        speaking.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        speaking.OffsetTop = 34;
        speaking.OffsetBottom = 65;
        speaking.AddThemeFontOverride("font", new SystemFont
        {
            FontNames = ["Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial"], FontWeight = 700
        });
        speaking.AddThemeFontSizeOverride("font_size", 17);
        speaking.AddThemeConstantOverride("outline_size", 5);
        speaking.AddThemeColorOverride("font_outline_color", new Color("041522aa"));
        roomPanel.Level += level => ChangeVoice(level, Intent.VoiceVolume);
        roomPanel.ToggleVoice += ToggleVoice;
        roomPanel.Mute += id =>
        {
            if (room == null || !room.Players.Any(p => p.Id == id && id != room.Self)) return;
            metrics.Click(Intent.MutePeer);
            voice.TogglePeer(id);
            VoiceSettings();
            metrics.Complete(Intent.MutePeer);
        };
    }

    private void VoiceSettings()
    {
        if (room != null && roomPanel.Visible)
            roomPanel.SetVoices(voice, room.Players.Where(p => p.Id != room.Self).Select(p => p.Id).ToArray());
    }

    private void ChangeVoice(int level, Intent action)
    {
        metrics.Click(action);
        voice.SetVolume(level);
        VoiceSettings();
        SavePreferences();
        if (!roomPanel.Visible) Say(level == 0 ? T("동료 음소거", "Players muted") :
            T($"대화 음량 {level}%", $"Voice volume {level}%"), 2);
        metrics.Complete(action);
    }

    private void ToggleVoice() => ChangeVoice(voice.Volume > 0 ? 0 : voice.LastVolume, Intent.VoiceMute);

    private void BeginTalk()
    {
        if (voice.Talking || room == null || roomPanel.Visible) return;
        metrics.Click(Intent.Talk);
        if (client?.State != LinkState.Online || reconnecting)
        {
            metrics.Complete(Intent.Talk, Failure.Network);
            Say(T("다시 연결되면 말할 수 있습니다.", "Wait to reconnect before talking."));
            return;
        }
        if (!voice.Begin())
        {
            Say(T("마이크와 입력 권한을 확인하세요.", "Check microphone access and the input device."));
            metrics.Complete(Intent.Talk, Failure.Unsupported);
            return;
        }
        accepted = false;
        talkStart = clock;
    }

    private void EndTalk()
    {
        if (voice?.Talking != true) return;
        // The measurement is device activation and acceptance by the local send queue,
        // never what was said or whether anyone heard the audio.
        if (!accepted) metrics.Complete(Intent.Talk, clock - talkStart > 2 ? Failure.Unsupported : Failure.Cancelled);
        voice.End();
        speaking.Visible = false;
    }

    private bool ConversationActive()
    {
        if (voice.Talking) return true;
        if (room == null || voice.Volume == 0) return false;
        foreach (var player in room.Players)
            if (voice.Hearing(player.Id, clock)) return true;
        return false;
    }

    private void PollVoice()
    {
        if (room == null || client?.State != LinkState.Online || reconnecting)
        {
            EndTalk();
            speaking.Visible = false;
            return;
        }
        if (voice.Talking && (roomPanel.Visible || !Input.IsPhysicalKeyPressed(Key.Q) || !GetWindow().HasFocus()))
            EndTalk();
        if (voice.Capture(client, clock) && !accepted)
        {
            accepted = true;
            metrics.Complete(Intent.Talk);
        }
        voice.Listen(client, room, clock);
        speaking.Visible = false;
        if (roomPanel.Visible || !hud.Visible && !voice.Talking) return;
        var names = room.Players.Where(p => voice.Hearing(p.Id, clock)).Select(p => p.Id).ToArray();
        var others = string.Join(", ", names);
        var hearing = names.Length == 0 ? "" : T($"동료 {others} 발언 중", $"Speaking · {others}");
        var label = voice.Talking
            ? voice.HasInput(clock) ? T("●  내 목소리 전송 중", "●  Transmitting")
                : !accepted && clock - talkStart > 2 ? T("입력 없음 · 마이크 권한 확인", "No input · Check microphone access")
                : T("●  마이크 켜짐", "●  Mic on")
            : hearing.Length > 0 ? hearing
            : voice.Volume == 0 ? T("동료 음소거    Y", "Players muted    Y")
            : clock < guideUntil && !game.Tools ? T("Q 누르고 말하기", "Hold Q to talk") : "";
        if (label.Length == 0) return;
        if (voice.Talking && hearing.Length > 0) label += "     " + hearing;
        if (speaking.Text != label)
        {
            speaking.Text = label;
            speaking.AddThemeColorOverride("font_color", voice.Talking ? new Color("ffdc9c") : new Color("b7ffe5"));
        }
        speaking.Visible = true;
    }
}
