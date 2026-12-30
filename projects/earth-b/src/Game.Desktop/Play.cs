using EarthB.Core;
using EarthB.Presentation;
using EarthB.Session;

namespace EarthB.Desktop;

// The cursor is a read-only view of the past. Only advancing the frontier or confirming rain runs the engine.
internal sealed class Play
{
    private readonly Metrics metrics;
    private Fact? target;
    private IReadOnlyList<Fact> choices = Array.Empty<Fact>();
    public GameSession Session { get; private set; }
    public bool English { get; private set; }
    public bool Playing { get; private set; }
    private bool showPair = true;
    public bool CanPair => Alternate != null && Tick >= Session.Original.OldestTick && Tick <= CompareEnd;
    public bool Pair => CanPair && showPair;
    private (int Branch, int Tick, int Person, bool Pair)? returnTo;

    public void TogglePair()
    {
        if (Alternate == null) throw new InvalidOperationException();
        showPair = !Pair;
        if (showPair && !CanPair) Seek(Alternate.HighlightFrame(Selected.ForkTick));
        Playing = false;
    }
    public bool Following { get; private set; }
    public void ToggleFollow() => Following = !Following;
    public MapCamera Camera => new(Person.Cell, Following && !Pair && !Preview);
    public bool Preview { get; private set; }
    public Intent? Pending { get; private set; }
    public bool Dialog => NewWorld || Pending.HasValue;
    public bool OwnsSlot { get; private set; }
    public bool SaveExists => File.Exists(SavePath) || File.Exists(SavePath + ".bak") || File.Exists(SavePath + ".bak.2");
    public long SaveBytes { get; private set; }
    public bool NewWorld { get; private set; }
    public int Speed { get; private set; } = 1;
    public int Tick => Session.CursorTick;
    public History Selected => Session.Branches[Session.SelectedId];
    public Frame Frame => Selected.At(Tick);
    public PersonView Person => Frame.People[Session.FocusPerson];
    public Fact? Target => target;
    public int ChoiceTick { get; private set; }
    public IReadOnlyList<Fact> Choices => choices;
    public bool IsOriginal => Selected.Id == 0;
    public Outcome? Baseline { get; private set; }
    public Outcome? Alternate { get; private set; }
    public string SavePath { get; }
    public string Notice { get; private set; } = "";
    public bool ShowExportFolder { get; private set; }
    public string Text(string ko, string en) => English ? en : ko;
    public string Name(int person) => Scenario.Name(person, English);
    public int CompareEnd => Math.Min(Session.Original.Tick, Selected.Tick);

    public Play(string directory, Metrics? recorder = null)
    {
        metrics = recorder ?? new Metrics();
        SavePath = Path.Combine(directory, "world.eb");
        Session = Scenario.Create();
        Session.CursorTick = Session.Original.Tick;
        UpdateChoices(Scenario.DecisionTick);
        metrics.Complete(Intent.Create);
    }

    public void Run(Intent intent, Action action)
    {
        metrics.Click(intent);
        ShowExportFolder = false;
        Notice = "";
        try
        {
            action();
            metrics.Complete(intent);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or
            UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            var failure = ex switch
            {
                InvalidDataException => Failure.Corrupt,
                IOException or UnauthorizedAccessException => Failure.Storage,
                NotSupportedException => Failure.Unsupported,
                _ => Failure.Invalid
            };
            Playing = false;
            Notice = failure switch
            {
                Failure.Corrupt => Text("저장 파일과 백업을 확인해 주세요.", "Could not read the save or backup."),
                Failure.Storage => Text("파일을 열 수 없습니다. 저장 공간과 권한을 확인해 주세요.", "Check disk space and file permissions."),
                Failure.Unsupported => Text("이 버전에서는 열 수 없는 저장 파일입니다.", "This save needs a different game version."),
                _ => Text("현재 시점에서 다시 선택해 주세요.", "Choose again at the current tick.")
            };
            metrics.Complete(intent, failure);
        }
    }

    private void UpdateChoices(int tick, int? cell = null)
    {
        ChoiceTick = Math.Clamp(tick, Session.Original.OldestTick, Session.Original.Tick);
        choices = Scenario.Candidates(Session.Original, ChoiceTick);
        var match = choices.Where(c => cell.HasValue ? c.Cell == cell : c.Person == Session.FocusPerson)
            .Cast<Fact?>().FirstOrDefault();
        target = match ?? (choices.Count > 0 && !cell.HasValue ? choices[0] : null);
    }

    public void Choose(Fact fact)
    {
        Playing = false;
        Preview = false;
        Session.FocusPerson = fact.Person;
        target = fact;
    }

    public void Pin(int id)
    {
        Playing = false;
        Session.FocusPerson = id;
        if (!IsOriginal) { Compare(); return; }
        Preview = false;
        var drop = choices.FirstOrDefault(c => c.Person == id);
        if (drop.Grain > 0) { target = drop; return; }
        // Preserve the tracked person even when a neighbor's grain is selected.
        if (Tick == 0) return;
        var current = Scenario.Candidates(Selected, Tick);
        if (!current.Any(c => c.Person == id)) return;
        choices = current;
        ChoiceTick = Tick;
        target = current.First(c => c.Person == id);
    }

    public void SelectCell(int cell)
    {
        if (Preview)
        {
            var drop = choices.FirstOrDefault(x => x.Cell == cell);
            if (drop.Grain != 0)
            {
                target = drop;
                Session.FocusPerson = drop.Person;
            }
            else Notice = Text("마른 땅에 남은 낱알을 골라 주세요.", "Select a dropped grain on dry soil.");
            return;
        }
        var residents = Frame.People.Where(p => p.Cell == cell).ToArray();
        if (residents.Length > 0)
        {
            var next = (Array.FindIndex(residents, x => x.Id == Person.Id) + 1) % residents.Length;
            Pin(residents[next].Id);
            return;
        }
        if (!IsOriginal) return;
        var options = Scenario.Candidates(Selected, Tick);
        var chosen = options.FirstOrDefault(c => c.Cell == cell);
        if (chosen.Grain > 0)
        {
            ChoiceTick = Tick;
            choices = options;
            Choose(chosen);
            return;
        }
        Notice = Text("주민이나 누군가 내려놓은 낱알을 골라 주세요.", "Choose a resident or a dropped grain.");
    }

    public void Seek(int tick)
    {
        Preview = false;
        Playing = false;
        Session.CursorTick = Math.Clamp(tick, Selected.OldestTick, Selected.Tick);
        var tutorialEnd = Session.Prepared && Tick == Scenario.ComparisonTick && Tick == Session.Original.Tick;
        var choice = tutorialEnd ? Scenario.DecisionTick : Tick;
        if (IsOriginal && choice != ChoiceTick) UpdateChoices(choice);
    }

    public void StartScrub()
    {
        metrics.Click(Intent.Seek);
        ShowExportFolder = false;
        Notice = "";
        Playing = false;
    }

    public void EndScrub() => metrics.Complete(Intent.Seek);

    public void Prepare()
    {
        if (!IsOriginal || !target.HasValue || ChoiceTick >= Session.Original.Tick) throw new InvalidOperationException();
        Seek(ChoiceTick);
        Preview = true;
    }

    public void Cancel()
    {
        Preview = false;
        NewWorld = false;
        Pending = null;
        if (returnTo is not { } prior) return;
        returnTo = null;
        Session.FocusPerson = prior.Person;
        Switch(prior.Branch);
        Seek(prior.Tick);
        showPair = prior.Pair;
    }

    public void Request(Intent intent)
    {
        Playing = false;
        SaveBytes = File.Exists(SavePath) ? new FileInfo(SavePath).Length : 0;
        Pending = intent;
    }

    public void Extend()
    {
        if (!IsOriginal || Tick != Selected.Tick) throw new InvalidOperationException();
        Playing = false;
        // Use the regular advance path so a jump past a save boundary still protects that tick.
        for (var i = 0; i < 55; i++) Next();
    }

    public void Rain()
    {
        if (!Preview || !IsOriginal || !target.HasValue) throw new InvalidOperationException();
        var drop = target.Value;
        var end = Session.Original.Tick;
        if (Tick >= end) throw new InvalidOperationException();
        var fork = Session.Fork(0, Tick, drop.Cell, Guid.NewGuid().ToString("N"), drop.Grain);
        fork.AdvanceTo(end);
        returnTo = null;
        showPair = true;
        Session.SelectedId = fork.Id;
        Session.CursorTick = end;
        Preview = false;
        Compare();
        // Keep both frontiers at the end, but open on visible evidence instead of two empty fields.
        if (Alternate != null) Session.CursorTick = Alternate.HighlightFrame(fork.ForkTick);
        metrics.Complete(Intent.Compare);
    }

    private void Compare()
    {
        Baseline = null;
        Alternate = null;
        if (IsOriginal || Selected.ForkTick < Math.Max(Session.Original.OldestTick, Selected.OldestTick)) return;
        var from = Selected.ForkTick;
        var cell = Selected.RainCell;
        var grain = cell.HasValue ? Selected.At(from).Cells[cell.Value].Grain : 0;
        Baseline = Tracking.Measure(Session.Original, from, CompareEnd, Person.Id, grain);
        Alternate = Tracking.Measure(Selected, from, CompareEnd, Person.Id, grain);
    }

    public Fact? OtherChoice => Alternate == null ? null :
        choices.Where(x => x.Cell != Selected.RainCell).Cast<Fact?>().FirstOrDefault();

    public void TryOther()
    {
        var next = OtherChoice ?? throw new InvalidOperationException();
        returnTo = (Selected.Id, Tick, Person.Id, showPair);
        Switch(0);
        Choose(next);
        Prepare();
    }

    public void Switch(int id)
    {
        var tick = id == 0 ? Selected.ForkTick : Session.Branches[id].Tick;
        var sourceCell = id == 0 && Alternate != null ? Selected.RainCell : null;
        Session.SelectedId = id;
        Playing = false;
        Preview = false;
        Session.CursorTick = Math.Clamp(tick, Selected.OldestTick, Selected.Tick);
        UpdateChoices(id == 0 ? Tick : Selected.ForkTick, sourceCell ?? Selected.RainCell);
        if (id == 0 && target is { } source) Session.FocusPerson = source.Person;
        showPair = true;
        Compare();
    }

    public void Next()
    {
        var advancing = Tick == Selected.Tick;
        if (advancing)
        {
            Selected.Step();
            if (IsOriginal && ChoiceTick < Selected.OldestTick) UpdateChoices(Selected.Tick);
            if (!IsOriginal && Selected.OldestTick > Selected.ForkTick) { Baseline = null; Alternate = null; }
        }
        Session.CursorTick++;
        if (advancing && OwnsSlot && Tick % History.Window == 0)
        {
            try
            {
                var ok = Session.AutoSave(SavePath);
                metrics.Complete(Intent.Autosave, ok ? Failure.None : Failure.Invalid);
                if (!ok) { OwnsSlot = false; Notice = Text("저장이 변경되어 자동 저장을 중단했습니다.", "Save changed. Autosave paused."); }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
            {
                metrics.Complete(Intent.Autosave, Failure.Storage);
                Notice = Text("자동 저장에 실패했습니다. 수동 저장으로 다시 시도하세요.", "Autosave failed. Try saving manually.");
            }
        }
        if (Playing && Tick == CompareEnd && !IsOriginal) Playing = false;
    }

    public void Toggle() { Playing = !Playing; }
    public void CycleSpeed() => Speed = Speed switch { 1 => 4, 4 => 16, _ => 1 };
    public void Language() => English = !English;
    public void OpenNew() { Playing = false; NewWorld = true; Preview = false; }

    public void Create(int? seed)
    {
        var next = Scenario.Create(seed);
        Session = next;
        Following = false;
        showPair = true;
        OwnsSlot = false;
        Session.CursorTick = Session.Original.Tick;
        NewWorld = false;
        Preview = false;
        UpdateChoices(Scenario.DecisionTick);
        Compare();
    }

    public void Save()
    {
        Playing = false;
        Pending = null;
        Session.Save(SavePath);
        OwnsSlot = true;
        Notice = Text("저장했습니다. 이후 256틱마다 자동 저장됩니다.", "Saved. This world will autosave every 256 ticks.");
    }

    public void Restore()
    {
        Playing = false;
        Pending = null;
        var loaded = GameSession.Load(SavePath);
        if (loaded.Population != 100) throw new NotSupportedException();
        if (loaded.FocusPerson < 0) loaded.FocusPerson = 0;
        Session = loaded;
        Following = false;
        showPair = true;
        OwnsSlot = !loaded.Recovered;
        Preview = false;
        NewWorld = false;
        var opening = loaded.Prepared && IsOriginal && Tick == Scenario.ComparisonTick && Tick == Selected.Tick;
        UpdateChoices(opening ? Scenario.DecisionTick : IsOriginal ? Tick : Selected.ForkTick, Selected.RainCell);
        Compare();
        Notice = loaded.Recovered ? Text("정상 백업을 복원했습니다.", "Restored from backup.") :
            Text("저장한 역사를 불러왔습니다.", "History restored.");
    }

    public void Exported()
    {
        ShowExportFolder = true;
        Notice = Text("비교 카드를 PNG로 저장했습니다.", "Comparison saved as PNG.");
    }
}
