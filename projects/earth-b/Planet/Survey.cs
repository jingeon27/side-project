using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// Reproducible camera pass for --write-movie. It only runs in an isolated preview world.
public partial class Earth
{
    private bool survey;
    private double previousTime = -1;

    // Skip playback time only. Visits, crops and population still require actual simulation steps.
    private void AdvanceTo(int tick)
    {
        if (game.Paused || game.Speed != 1) throw new InvalidOperationException("Expected the normal simulation clock.");
        while (game.World.Tick < tick) game.Advance(.25);
    }

    private void TourWeather(SkyKind kind)
    {
        var destination = FindWeather(kind);
        if (destination < 0) throw new InvalidOperationException($"No {kind} at tick {game.World.Tick}.");
        GD.Print($"Survey {kind} at {game.World.Tick} in {Ecoregions.At(game.World, destination)}");
        Travel(destination);
    }

    private void Tour(double now, double dt)
    {
        bool Crossed(double cut) => previousTime < cut && now >= cut;
        if (previousTime < 0)
        {
            hud.Visible = false;
            game.ToggleOrbit();
        }
        if (now < 4)
        {
            var fraction = Mathf.SmoothStep(.12f, 3.9f, (float)now);
            orbit.CenterOn(Orbit.PositionAt(110f + 18f * fraction, 19f + 19f * fraction));
            var push = Mathf.SmoothStep(1.3f, 4, (float)now) - Mathf.SmoothStep(1.3f, 4, (float)(now - dt));
            orbit.Zoom(5.25f * push);
        }
        if (Crossed(4)) Travel(Home);
        if (Crossed(6.2)) Follow();
        if (Crossed(9.9))
        {
            Follow();
            game.Select(Blessing.Village);
            UsePower(Home);
        }
        if (Crossed(10.9))
        {
            game.Select(Blessing.Rain);
            UsePower(Home);
        }
        if (Crossed(13.8))
        {
            AdvanceTo(112);
            meadow!.FrameCamp();
        }
        if (Crossed(17.8)) AdvanceTo(222);
        if (Crossed(21.6)) AdvanceTo(344);
        if (Crossed(25))
        {
            AdvanceTo(536);
            meadow!.FrameLandscape();
        }
        if (Crossed(26.9)) Follow();
        if (Crossed(30.8)) Follow();
        if (Crossed(31) || Crossed(33.8) || Crossed(36.6) || Crossed(39.4) || Crossed(42.2))
            Travel(Ecoregions.Next(game.World, meadow!.Cell));
        if (Crossed(45))
        {
            AdvanceTo(677);
            TourWeather(SkyKind.Dust);
        }
        if (Crossed(48)) TourWeather(SkyKind.Snow);
        if (Crossed(51)) TourWeather(SkyKind.Blizzard);
        if (Crossed(54)) TourWeather(SkyKind.Storm);
        if (Crossed(57))
        {
            AdvanceTo(876);
            Travel(Home);
        }
        if (Crossed(60))
        {
            AdvanceTo(1120);
            elapsed = 114;
            meadow!.FrameLandscape();
        }
        if (Crossed(63)) elapsed = 151;
        // The second pass observes the same living world, from the forest floor
        // through the food web. No species, sky or ecological indices are forced.
        if (Crossed(66))
        {
            elapsed = 12;
            AdvanceTo(1304);
            meadow!.FrameCanopy();
        }
        if (Crossed(69))
        {
            meadow!.NextHabitat();
            meadow.NextHabitat();
        }
        if (Crossed(72)) meadow!.FrameShore();
        if (Crossed(75)) ToggleSample();
        if (Crossed(78)) ExploreWater(false);
        if (Crossed(82)) ToggleSample();
        if (Crossed(84)) microscope!.Pick(microscope.CenterOfGrazer);
        if (Crossed(87))
        {
            ToggleSample(true);
            ExploreWater(false);
        }
        if (Crossed(90))
        {
            CloseSample();
            Travel(Ecoregions.Locate(game.World, Biome.Savanna));
            if (meadow!.HasElephants) meadow.Follow();
        }
        if (Crossed(93))
        {
            Travel();
            orbit.CenterOn(Orbit.PositionAt(34, -6));
            orbit.Select(Vector3.Zero);
            orbit.Reset();
            elapsed = 42;
        }
        if (now >= 93) orbit.Drag(new Vector2((float)dt * -65, 0));
        if (dive != null && microscope == null)
        {
            dive.Drag(new Vector2((float)dt * 13, 0));
            dive.Zoom((float)dt * .46f);
        }
        if (meadow != null && !meadow.Following && dive == null)
        {
            var rate = now is >= 13.8 and < 25 ? -5f : meadow.Habitat switch
            {
                Biome.Desert => -16f,
                Biome.Alpine => 13f,
                Biome.Boreal => -14f,
                Biome.Savanna => -18f,
                _ => 12f
            };
            meadow.Drag(new Vector2(rate * (float)dt, 0));
            if (now > 31 && now < 66) meadow.Zoom((float)dt * (now > 63 ? -.37f : .67f));
        }
        if (Crossed(95.8)) sounds.Muted = true;
        if (Crossed(96)) CloseGame();
        previousTime = now;
    }
}
