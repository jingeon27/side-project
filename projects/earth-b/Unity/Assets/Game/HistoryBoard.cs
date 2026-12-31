using System;
using System.Collections.Generic;
using System.Linq;
using EarthB.Core;
using EarthB.Presentation;
using EarthB.Session;
using EarthB.Viewer;

namespace EarthB.Game
{
    // Cursor and preview never mutate the world. Only confirm may append a rain command.
    public sealed class HistoryBoard
    {
        public GameSession Session { get; }
        public History Active => Session.Branches[Session.SelectedId];
        public History Original => Session.Original;
        public int Tick => Session.CursorTick;
        public int Person => Session.FocusPerson;
        public Frame Current => Active.At(Tick);
        public bool Comparing { get; private set; }
        public bool Previewing => command != null;
        public int Target { get; private set; } = -1;
        public int Grain { get; private set; }
        public int From => Math.Max(Active.ForkTick, Math.Max(Active.OldestTick, Original.OldestTick));
        public int To => Math.Min(Original.Tick, Active.Tick);
        public bool CanCompare => Active.Id != 0 && From < To;
        private string command;
        private int candidatesAt = -1;
        private IReadOnlyList<Fact> candidates;
        private readonly Projection originalMap = new Projection();
        private readonly Projection activeMap = new Projection();

        public HistoryBoard(GameSession session)
        {
            Session = session;
            if (Active.Id == 0) Focus(Math.Max(0, Person));
            else Select(Active.Id, Tick);
        }

        public IReadOnlyList<Fact> Choices()
        {
            if (candidatesAt != Tick)
            {
                candidates = Scenario.Candidates(Original, Tick);
                candidatesAt = Tick;
            }
            return candidates;
        }

        public void Focus(int id)
        {
            if (Previewing || (uint)id >= Session.Population) throw new InvalidOperationException();
            Session.FocusPerson = id;
            if (Active.Id == 0) Choose(Choices().FirstOrDefault(x => x.Person == id));
        }

        public void Choose(Fact drop)
        {
            if (drop.Grain == 0) { Target = -1; Grain = 0; return; }
            Target = drop.Cell;
            Grain = drop.Grain;
            Session.FocusPerson = drop.Person;
        }

        public void SetTarget(int cell)
        {
            if (Active.Id != 0 || Previewing || (uint)cell >= Current.Cells.Count) throw new InvalidOperationException();
            Target = cell;
            Grain = Current.Cells[cell].Grain;
        }

        public void Preview()
        {
            if (Active.Id != 0 || Target < 0 || Tick >= Original.Tick || Previewing)
                throw new InvalidOperationException();
            command = Guid.NewGuid().ToString("N");
        }

        public void Cancel() => command = null;

        public void Confirm()
        {
            if (!Previewing) throw new InvalidOperationException();
            var added = Session.Fork(0, Tick, Target, command, Grain > 0 ? Grain : (int?)null);
            added.AdvanceTo(Original.Tick);
            command = null;
            Select(added.Id, added.Tick);
        }

        public void Select(int branch, int tick)
        {
            command = null;
            Session.SelectedId = branch;
            Session.CursorTick = Math.Max(Active.OldestTick, Math.Min(tick, Active.Tick));
            Comparing = false;
            if (branch == 0) { Focus(Person); return; }
            Target = Active.RainCell ?? -1;
            Grain = Target < 0 ? 0 : Active.At(Active.ForkTick).Cells[Target].Grain;
        }

        public void Comparison(bool show)
        {
            if (show && !CanCompare) throw new InvalidOperationException();
            Comparing = show;
            if (show) Session.CursorTick = Measure(false).HighlightFrame(From);
        }

        public void Seek(int tick)
        {
            if (Previewing) throw new InvalidOperationException();
            var first = Comparing ? From : Active.OldestTick;
            var last = Comparing ? To : Active.Tick;
            if (tick < first || tick > last) throw new ArgumentOutOfRangeException(nameof(tick));
            Session.CursorTick = tick;
            if (Active.Id == 0 && Target >= 0 && Current.Cells[Target].Grain != Grain) Target = -1;
        }

        public void Step()
        {
            if (!Comparing && Tick == Active.Tick) Active.Step();
            Seek(Tick + 1);
        }

        public MapFrame Project(bool original = false) =>
            (original ? originalMap : activeMap).Render(original ? Original.At(Tick) : Current);

        public Outcome Measure(bool original) => Tracking.Measure(original ? Original : Active, From, Comparing ? To : Tick, Person, Grain);

        private sealed class Projection
        {
            private Frame source;
            private MapFrame projected;

            public MapFrame Render(Frame frame)
            {
                if (source == frame) return projected;
                var wet = new List<int>();
                var crops = new List<Tile>();
                for (var i = 0; i < frame.Cells.Count; i++)
                {
                    var cell = frame.Cells[i];
                    if (cell.Wet) wet.Add(i);
                    if (cell.Count == 0) continue;
                    crops.Add(new Tile { cell = i, count = cell.Count, grain = cell.Grain, stage = (int)cell.Stage });
                }
                projected = new MapFrame
                {
                    tick = frame.Tick,
                    cells = crops.ToArray(),
                    wet = wet.ToArray(),
                    people = frame.People.Select(p => new Person
                    {
                        id = p.Id, cell = p.Cell, satiety = p.Satiety, carried = p.Carried,
                        action = frame.Actions.Count == 0 ? -1 : (int)frame.Actions[p.Id].Action
                    }).ToArray()
                };
                source = frame;
                return projected;
            }
        }
    }
}
