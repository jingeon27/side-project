namespace EarthB.Core;

public sealed partial class World
{
    private Observation Observe(Resident person)
    {
        var here = person.Cell;
        var cell = cells[here];
        var satiety = person.Satiety == 0 ? 0 : person.Satiety <= 4 ? 1 : 2;
        var bag = person.Bag.Count switch { 0 => 0, 1 => 1, 6 => 3, _ => 2 };
        var state = ((satiety * 4 + bag) * 2 + (cell.Moist(Tick) ? 1 : 0)) * 4 + (int)cell.Stage;
        var grain = 0;
        var sprout = 0;
        var ripe = 0;
        void Visit(int index, int direction)
        {
            switch (cells[index].Stage)
            {
                case Stage.Grain when grain == 0: grain = direction + 1; break;
                case Stage.Sprout when sprout == 0: sprout = direction + 1; break;
                case Stage.Ripe when ripe == 0: ripe = direction + 1; break;
            }
        }
        // Distance first, then Up, Down, Left, Right. Diagonals use their vertical first step.
        for (var d = 0; d < 4; d++) Visit(neighbors[here, d], d);
        for (var d = 0; d < 4; d++)
        {
            var adjacent = neighbors[here, d];
            Visit(neighbors[adjacent, d], d);
            if (d >= 2) continue;
            Visit(neighbors[adjacent, 2], d);
            Visit(neighbors[adjacent, 3], d);
        }
        state = ((state * 5 + grain) * 5 + sprout) * 5 + ripe;
        var mask = 15 | (1 << (int)Act.Wait);
        if (cell.Stage is Stage.Grain or Stage.Ripe && person.Bag.Count < 6) mask |= 1 << (int)Act.Pick;
        if (cell.Stage == Stage.Empty && bag > 0) mask |= 1 << (int)Act.Drop;
        if (person.Satiety <= 4 && bag > 0) mask |= 1 << (int)Act.Eat;
        return new Observation(state, mask);
    }
}
