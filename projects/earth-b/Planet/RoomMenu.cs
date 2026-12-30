using EarthB.Online;
using EarthB.Presentation;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private readonly RoomPanel roomPanel = new();
    private string? invitation, stopping;
    private double hostUntil, stopUntil, pollAfter;
    private Intent? joining;

    private void SetupRoom(CanvasLayer layer)
    {
        SetupVoice(layer);
        layer.AddChild(roomPanel);
        roomPanel.Join += text => JoinRoom(text, Intent.Join);
        roomPanel.Host += HostRoom;
        roomPanel.Copy += CopyInvite;
        roomPanel.Leave += LeaveRoom;
        roomPanel.Stop += StopRoom;
        roomPanel.Cancel += CancelRoom;
    }

    // Check the exclusive lease as well as the invitation. A crash can leave an old invite behind.
    private static string? RunningRoom()
    {
        try
        {
            var file = new FileInfo(LocalRoom.InvitationFile);
            if (!file.Exists || file.Length > 256) return null;
            var text = File.ReadAllText(file.FullName).Trim();
            if (!Invitation.TryParse(text, out _, out _)) return null;
            var lease = Path.Combine(LocalRoom.Folder, "local.lock");
            if (!File.Exists(lease)) return null;
            try { using var unused = File.Open(lease, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite); }
            catch (IOException) { return text; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return null;
    }

    private void OpenRoom()
    {
        EndTalk();
        metrics.Click(Intent.Multiplayer);
        pressed = null;
        if (dragged) metrics.Complete(Intent.Rotate);
        dragged = false;
        game.Cancel();
        hud.Visible = true;
        RefreshPanel();
        metrics.Complete(Intent.Multiplayer);
    }

    private void RefreshPanel()
    {
        var local = RunningRoom();
        roomPanel.Open(english, game.Shared, local != null && local == invitation, local != null);
        VoiceSettings();
    }

    private void CancelRoom()
    {
        metrics.Click(Intent.Cancel);
        if (!game.Shared) Disconnect(Failure.Cancelled);
        roomPanel.Dismiss();
        metrics.Complete(Intent.Cancel);
    }

    private void HostRoom()
    {
        if (client != null || hostUntil > 0 || stopping != null) return;
        if (RunningRoom() is { } existing) { JoinRoom(existing, Intent.Join); return; }
        metrics.Click(Intent.Host);
        var folder = Path.GetDirectoryName(OS.GetExecutablePath())!;
        var mac = OS.GetName() == "macOS";
        var binary = Path.Combine(folder, mac ? "../Helpers/EarthB-Server" : "EarthB-Server.exe");
        if (OS.HasFeature("editor"))
            binary = ProjectSettings.GlobalizePath(mac ? "res://../artifacts/Server/macOS/EarthB-Server" :
                "res://../artifacts/Windows/EarthB-Server.exe");
        if (!File.Exists(binary) || OS.CreateProcess(Path.GetFullPath(binary), ["--local"]) < 0)
        {
            roomPanel.SetMessage(T("서버를 열 수 없습니다. 전체 패키지에서 실행하세요.", "Host from the complete desktop package."));
            metrics.Complete(Intent.Host, Failure.Unsupported);
            return;
        }
        hostUntil = clock + 15;
        roomPanel.SetMessage(T("이 컴퓨터에 지구를 준비하고 있습니다…", "Preparing an Earth on this computer…"));
    }

    private void JoinRoom(string text, Intent action)
    {
        if (client != null || hostUntil > 0 || stopping != null) return;
        if (action == Intent.Join) metrics.Click(action);
        if (!Invitation.TryParse(text, out var endpoint, out var key))
        {
            metrics.Complete(action, Failure.Invalid);
            roomPanel.SetMessage(T("초대 링크 전체를 붙여넣으세요. 외부 서버는 wss가 필요합니다.",
                "Paste the complete link. Public servers require wss."));
            return;
        }
        joining = action;
        invitation = text;
        client = new PlanetClient(endpoint, key);
        client.Start();
        joinUntil = clock + 15;
        roomPanel.SetMessage(T("지구에 연결하고 있습니다…", "Connecting to Earth…"));
    }

    private void CopyInvite()
    {
        metrics.Click(Intent.Invite);
        if (invitation == null || client?.State != LinkState.Online)
        {
            metrics.Complete(Intent.Invite, Failure.Network);
            roomPanel.SetMessage(T("재연결 후 다시 시도하세요.", "Try again once connected."));
            return;
        }
        DisplayServer.ClipboardSet(invitation);
        var localOnly = Invitation.TryParse(invitation, out var uri, out _) && uri.IsLoopback;
        roomPanel.SetMessage(localOnly
            ? T("복사했습니다. 이 컴퓨터에서만 접속할 수 있습니다.", "Copied. This link only works on this computer.")
            : T("복사했습니다. 신뢰하는 사람에게만 보내세요.", "Copied. Share only with people you trust."));
        metrics.Complete(Intent.Invite);
    }

    private void LeaveRoom()
    {
        metrics.Click(Intent.Leave);
        Disconnect(Failure.Cancelled);
        roomPanel.Dismiss();
        Say(T("개인 지구로 돌아왔습니다.", "Returned to your private Earth."));
        metrics.Complete(Intent.Leave);
    }

    private void StopRoom()
    {
        if (stopping != null) return;
        metrics.Click(Intent.StopServer);
        try
        {
            if (RunningRoom() is { } local)
            {
                var options = new FileStreamOptions { Mode = FileMode.Create, Access = System.IO.FileAccess.Write, Share = FileShare.None };
                if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                using (var file = new FileStream(LocalRoom.StopFile, options))
                    file.Write(System.Text.Encoding.ASCII.GetBytes(local));
                stopping = local;
                stopUntil = clock + 12;
                roomPanel.SetMessage(T("공유 지구를 저장하고 있습니다…", "Saving the shared Earth…"));
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        RefreshPanel();
        roomPanel.SetMessage(T("서버 상태를 확인할 수 없습니다.", "Couldn't reach the local server."));
        metrics.Complete(Intent.StopServer, Failure.Storage);
    }

    private void PollLocalRoom()
    {
        if (clock < pollAfter || hostUntil == 0 && stopping == null) return;
        pollAfter = clock + .15;
        var local = RunningRoom();
        if (stopping != null)
        {
            var stopped = local != stopping;
            if (!stopped && clock < stopUntil) return;
            if (stopped && invitation == stopping) Disconnect(Failure.Cancelled);
            stopping = null;
            metrics.Complete(Intent.StopServer, stopped ? Failure.None : Failure.Network);
            var message = stopped ? T("서버를 종료했습니다.", "Server stopped.") :
                T("서버가 아직 실행 중입니다.", "The server is still running.");
            if (roomPanel.Visible) { RefreshPanel(); roomPanel.SetMessage(message); }
            else Say(message);
        }
        else if (local != null)
        {
            hostUntil = 0;
            if (roomPanel.Visible) JoinRoom(local, Intent.Host);
            else
            {
                metrics.Complete(Intent.Host);
                Say(T("서버가 열렸습니다. K로 접속하세요.", "Server ready. Press K to join."));
            }
        }
        else if (clock >= hostUntil)
        {
            hostUntil = 0;
            metrics.Complete(Intent.Host, Failure.Network);
            roomPanel.SetMessage(T("서버를 시작하지 못했습니다. 8787 포트와 저장 공간을 확인하세요.",
                "Server failed to start. Check port 8787 and available disk space."));
        }
    }
}
