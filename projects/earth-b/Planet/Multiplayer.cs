using EarthB.Online;
using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private PlanetClient? client;
    private PlanetRun? solo;
    private ServerPacket? room;
    private readonly Dictionary<int, Intent> pending = new();
    private double joinUntil, presenceAfter, privateTime;
    private int reportedCell = -1, visitedPeer;
    private bool reconnecting;

    private void BindEarth(PlanetRun next, double time)
    {
        EndPointerGesture();
        StopObservation();
        CloseSample();
        CancelArrival();
        if (moving) { metrics.Complete(Intent.Move); moving = false; }
        if (meadow != null) ReturnToOrbit();
        previousTerrain?.QueueFree();
        previousTerrain = null;
        game = next;
        observedEpoch = game.World.Epoch;
        observedCamp = game.World.Camp;
        elapsed = time;
        guideUntil = clock + 7;
        cameraUntil = clock + 8;
        visitedPeer = 0;
        nextWeather = 0;
        reportedCell = -1;
        orbit.ShowVisitors([]);
        orbit.BeginWorld(game.World);
        hud.Bind(game);
    }

    private void ClearPending(Failure reason)
    {
        foreach (var intent in pending.Values) metrics.Complete(intent, reason);
        pending.Clear();
    }

    private void Disconnect(Failure reason)
    {
        EndTalk();
        voice.Clear();
        client?.Dispose();
        client = null;
        ClearPending(reason);
        if (joining is { } action) metrics.Complete(action, reason);
        if (reconnecting) metrics.Complete(Intent.Reconnect, reason);
        joining = null;
        reconnecting = false;
        invitation = null;
        room = null;
        if (solo == null) return;
        solo.SetOrbit(game.Orbit);
        BindEarth(solo, privateTime);
        solo = null;
    }

    private void PollRoom()
    {
        PollLocalRoom();
        if (client == null) return;
        var state = client.State;
        if (state is LinkState.Offline or LinkState.Denied ||
            !game.Shared && state != LinkState.Online && clock >= joinUntil)
        {
            var denied = state == LinkState.Denied;
            Disconnect(denied ? Failure.Denied : Failure.Network);
            RefreshPanel();
            roomPanel.SetMessage(denied
                ? T("초대가 만료되었거나 방이 가득 찼습니다.", "The invitation expired or the room is full.")
                : T("서버와 연결할 수 없습니다. 네트워크와 초대를 확인하세요.", "Could not connect. Check the network and invitation."));
            return;
        }

        var lost = client.TakeUnconfirmed();
        if (lost > 0)
        {
            ClearPending(Failure.Network);
            Say(T("확인되지 않은 개입은 다시 보내지 않습니다.", "Unconfirmed actions won't be sent again."), 5);
        }
        if (state == LinkState.Reconnecting && game.Shared && !reconnecting)
        {
            EndTalk();
            voice.Clear();
            reconnecting = true;
            hud.SetRoom(room!.Players.Length, room.Host == room.Self, false);
            orbit.ShowVisitors([]);
        }
        while (client.TryRead(out var update)) ReceiveRoom(update);
        if (state != LinkState.Online || room == null || reconnecting || clock < presenceAfter) return;
        var cell = meadow?.Cell ?? orbit.Selected;
        if (cell < 0 || !game.World.Terrain.Habitable(cell)) cell = -1;
        if (cell != reportedCell && client.Send(RoomAction.Presence, cell) > 0)
        {
            reportedCell = cell;
            presenceAfter = clock + .25;
        }
    }

    private void ReceiveRoom(Update update)
    {
        var packet = update.Packet;
        var previous = room;
        room = packet;
        var host = room.Host == room.Self;
        if (solo == null)
        {
            solo = game;
            solo.Flush();
            privateTime = elapsed;
            BindEarth(new PlanetRun(update.World, metrics, solo.Orbit), update.World.Tick * .25);
            metrics.Complete(joining!.Value);
            joining = null;
            roomPanel.Dismiss();
            Say(host ? T("방장입니다. K에서 초대 링크를 복사하세요.", "Hosting. Press K to copy the invitation.") :
                T("함께 키우는 지구에 들어왔습니다. T로 동료를 찾으세요.", "Connected. Press T to find another player."), 5);
        }
        else if (reconnecting || previous?.Self != room.Self || previous.Revision >= room.Revision)
        {
            ClearPending(Failure.Network);
            reconnecting = false;
            metrics.Complete(Intent.Reconnect);
            reportedCell = -1;
            if (update.World.Seed != game.World.Seed || update.World.Tick < game.World.Tick)
                BindEarth(new PlanetRun(update.World, metrics, game.Orbit), update.World.Tick * .25);
            else orbit.Refresh(update.World);
            Say(T("다시 연결했습니다. 지구의 최신 상태를 불러왔습니다.", "Reconnected. Earth is up to date."));
        }
        else if (host && previous.Host != room.Host)
            Say(T("방장이 되었습니다. 이제 시간을 조절할 수 있습니다.", "You are now the host and control time."));
        else if (previous.Players.Length < room.Players.Length)
            Say(T("동료가 합류했습니다. T로 위치를 찾으세요.", "A player joined. Press T to find them."));

        game.Synchronize(update.World, packet.Paused, packet.Speed, packet.Saved);
        hud.SetRoom(packet.Players.Length, host, true);
        if (previous == null || previous.Self != room.Self || !previous.Players.Select(p => p.Id).SequenceEqual(room.Players.Select(p => p.Id)))
        {
            voice.Roster(room.Players);
            VoiceSettings();
        }
        orbit.ShowVisitors(Visitors().Select(p => p.Cell).Distinct().ToArray());
        foreach (var outcome in packet.Actions) ShowOutcome(outcome);
    }

    private IEnumerable<Peer> Visitors() => room!.Players.Where(p =>
        p.Id != room.Self && p.Cell >= 0 && game.World.Terrain.Habitable(p.Cell));

    private void VisitPeer()
    {
        metrics.Click(Intent.Visit);
        var people = Visitors().ToArray();
        var target = people.FirstOrDefault(p => p.Id > visitedPeer) ?? people.FirstOrDefault();
        if (target == null || reconnecting)
        {
            Say(T("아직 동료가 선택한 땅이 없습니다.", "No one else has selected land yet."));
            metrics.Complete(Intent.Visit, Failure.Invalid);
            return;
        }
        visitedPeer = target.Id;
        game.Cancel();
        hud.Visible = true;
        if (meadow != null) ReturnToOrbit();
        orbit.FrameSite(target.Cell);
        cameraUntil = clock + 12;
        Say(T($"동료 {target.Id}의 위치입니다. G로 내려가세요.", $"Player {target.Id} is here. Press G to descend."), 4);
        metrics.Complete(Intent.Visit);
    }

    private void SendAction(Intent intent, RoomAction action, int value)
    {
        if (pending.ContainsValue(intent)) return;
        metrics.Click(intent);
        if (action is RoomAction.Pause or RoomAction.Speed && room?.Host != room?.Self)
        {
            metrics.Complete(intent, Failure.Denied);
            Say(T("시간은 방장이 조절할 수 있습니다.", "Only the host controls time."));
            return;
        }
        var id = reconnecting ? 0 : client?.Send(action, value) ?? 0;
        if (id == 0)
        {
            metrics.Complete(intent, Failure.Network);
            Say(T("연결을 확인한 뒤 다시 시도하세요.", "Check the connection and try again."));
            return;
        }
        pending.Add(id, intent);
        game.ReleasePower();
    }

    private void SharedPower(Blessing power, int cell)
    {
        var (intent, action) = power switch
        {
            Blessing.Rain => (Intent.Rain, RoomAction.Rain),
            Blessing.Forest => (Intent.Forest, RoomAction.Forest),
            _ => (Intent.Village, RoomAction.Village)
        };
        SendAction(intent, action, cell);
    }

    private bool RoomCommand(Key key)
    {
        switch (key)
        {
            case Key.Q: BeginTalk(); break;
            case Key.Y: ToggleVoice(); break;
            case Key.T: VisitPeer(); break;
            case Key.B:
                Say(T("새 지구는 개인 모드에서 시작할 수 있습니다.", "Return to your private Earth to start over."));
                break;
            case Key.Space:
                SendAction(game.Paused ? Intent.Play : Intent.Pause, RoomAction.Pause, game.Paused ? 0 : 1);
                break;
            case Key.Key1 or Key.Key2 or Key.Key3:
                SendAction(Intent.Speed, RoomAction.Speed, key == Key.Key1 ? 1 : key == Key.Key2 ? 4 : 16);
                break;
            default: return false;
        }
        return true;
    }

    private void ShowOutcome(EarthB.Online.Outcome outcome)
    {
        if (outcome.Action == RoomAction.Presence) return;
        var mine = outcome.PlayerId == room!.Self;
        if (mine && pending.Remove(outcome.RequestId, out var intent))
            metrics.Complete(intent, outcome.Error switch
            {
                Refusal.None => Failure.None,
                Refusal.Storage => Failure.Storage,
                Refusal.NotHost => Failure.Denied,
                Refusal.RateLimit => Failure.Throttled,
                _ => Failure.Invalid
            });
        if (outcome.Error != Refusal.None)
        {
            if (mine) Say(outcome.Error switch
            {
                Refusal.Storage => T("서버가 저장을 재시도하고 있습니다.", "Server is retrying the save."),
                Refusal.NotHost => T("시간은 방장이 조절할 수 있습니다.", "Only the host controls time."),
                Refusal.RateLimit => T("잠시 후 다시 시도하세요.", "Try again in a moment."),
                _ => T("여기에는 적용할 수 없습니다. 다른 땅을 선택하세요.", "Choose another site for this action.")
            });
            return;
        }
        if (outcome.Action is RoomAction.Speed or RoomAction.Pause) return;
        var power = outcome.Action switch
        {
            RoomAction.Rain => Blessing.Rain,
            RoomAction.Forest => Blessing.Forest,
            _ => Blessing.Village
        };
        if (mine) ShowPower(outcome.Value, power);
        else
        {
            orbit.Pulse(outcome.Value, power);
            orbit.Refresh(game.World);
            var id = outcome.PlayerId;
            Say(power switch
            {
                Blessing.Rain when game.World.WeatherAt(outcome.Value).Temperature <= 0 =>
                    T($"동료 {id}의 힘으로 눈이 내립니다.", $"Player {id} brought snow."),
                Blessing.Rain => T($"동료 {id}의 힘으로 비가 내립니다.", $"Player {id} brought rain."),
                Blessing.Forest => T($"동료 {id}  ·  숲을 심었습니다.", $"Player {id} planted a forest."),
                _ => T($"동료 {id}  ·  무리를 이끌었습니다.", $"Player {id} guided a settlement.")
            });
        }
    }
}
