using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private void VerifyEcology(int frame)
    {
        var world = game.World;
        switch (frame)
        {
            case 4:
                Tap(Key.G);
                break;
            case 12:
                Check(meadow is { Cell: Home, HasFish: true, HasDeer: true }, "temperate food web");
                Snap("summer");
                Tap(Key.Tab);
                break;
            case 15:
                Snap("web");
                Tap(Key.F2);
                break;
            case 27:
                Snap("shore");
                Tap(Key.F2);
                break;
            case 34:
                Snap("forest-floor");
                Tap(Key.F2);
                break;
            case 39:
                Snap("branches");
                Tap(Key.F2);
                break;
            case 47:
                Snap("nectar");
                Tap(Key.F2);
                Check(metrics.Results(Intent.Habitat, Failure.None) == 5, "habitats");
                break;
            case 52:
                Snap("wolf");
                Tap(Key.F2);
                Tap(Key.E);
                break;
            case 57:
                Check(dive is { Marine: false, Population: > 0 }, "freshwater shoal");
                Snap("river");
                Tap(Key.E);
                break;
            case 62:
                Check(microscope?.Cell == Home && sounds.Playing, "sample site and ambient water");
                Snap("freshwater");
                Press(microscope!.CenterOfGrazer);
                Check(microscope.Selected == Microscope.Species.Grazer, "pick plankton");
                break;
            case 126:
                Snap("plankton");
                Tap(Key.Space);
                break;
            case 132:
                Check(game.Paused, "sample freezes");
                Tap(Key.Space);
                Tap(Key.Escape);
                Check(dive is { Visible: true } && microscope == null, "return to water");
                Tap(Key.Escape);
                Check(meadow is { Cell: Home, Visible: true } && dive == null, "sample returns to land");
                Tap(Key.I);
                AdvanceTo(160);
                break;
            case 175:
                Snap("autumn");
                meadow!.FrameCanopy();
                break;
            case 197:
                Snap("maple");
                AdvanceTo(300);
                meadow!.FrameLandscape();
                break;
            case 251:
                Snap("dormancy");
                AdvanceTo(450);
                break;
            case 306:
                Snap("budding");
                Travel(Ecoregions.Locate(world, Biome.Savanna));
                break;
            case 320:
                Check(meadow is { HasElephants: true, HasDog: false }, "African savanna");
                Tap(Key.P);
                break;
            case 387:
                Check(meadow is { Following: true, HasElephants: true }, "follow elephants");
                Snap("elephants");
                Tap(Key.Escape);
                Tap(Key.G);
                orbit.Select(Orbit.CellNormal(2925));
                if (!hud.Visible) Tap(Key.I);
                Tap(Key.E);
                break;
            case 409:
                Check(dive is { Marine: true, Reef: true, Population: > 0 }, "warm sea");
                Snap("reef");
                Tap(Key.E);
                break;
            case 430:
                Check(microscope != null && world.Terrain.HeightAt(microscope.Cell) <= 0, "ocean sample");
                Snap("marine");
                break;
            case 548:
                GD.Print($"Microscope feeding encounters {microscope!.Meals}, division cycles {microscope.Divisions}");
                Check(microscope.Divisions > 0 && microscope.Meals > 0, "living ocean sample");
                Tap(Key.E);
                Check(microscope == null && meadow == null && orbit.Visible, "sample returns to orbit");
                orbit.Select(Orbit.CellNormal(2415));
                Tap(Key.E);
                break;
            case 557:
                Check(dive is { Marine: true, Reef: false, Population: > 0 }, "cold sea");
                Snap("kelp");
                Tap(Key.N);
                Check(dive is { Cell: 4013, Marine: false }, "Amazon");
                var downstream = Biosphere.Downstream(dive!.Cell);
                Tap(Key.F2);
                Check(downstream >= 0 && dive?.Cell == downstream &&
                    metrics.Results(Intent.Downstream, Failure.None) == 1 &&
                    metrics.Results(Intent.Waters, Failure.None) == 1, "follow discharge");
                Tap(Key.F2);
                Check(dive is { Cell: 4014, Marine: true } && metrics.Results(Intent.Downstream, Failure.None) == 2,
                    "river reaches estuary");
                Tap(Key.F2);
                Check(metrics.Results(Intent.Downstream, Failure.Invalid) == 1 && dive!.Cell == 4014, "coast retains focus");
                Tap(Key.Escape);
                Check(metrics.Results(Intent.Dive, Failure.None) == 3 &&
                    metrics.Results(Intent.Microscope, Failure.None) == 3 &&
                    metrics.Results(Intent.Surface, Failure.None) == 3 &&
                    metrics.Results(Intent.Specimen, Failure.None) == 1, "water event accounting");
                AdvanceTo(506);
                Travel(world.FocusSite);
                break;
            case 569:
                Check(meadow != null && world.PeopleAt(meadow.Cell) > 0, "village");
                meadow!.FrameVillage();
                break;
            case 574:
                Press(meadow!.ResidentScreen);
                Check(meadow.FollowingResident, "pick resident");
                break;
            case 635:
                Check(meadow?.FollowingResident == true, "keep tracking");
                Snap("resident");
                Tap(Key.Z);
                Check(meadow!.FollowingResident, "next resident");
                Tap(Key.Escape);
                Check(!meadow.Following, "release resident");
                Check(metrics.Count(Intent.Power, false) == 0 && game.Speed == 1, "observer does not edit the world");
                Tap(Key.G);
                orbit.Select(Orbit.CellNormal(4140));
                Tap(Key.E);
                dive!.Drag(new Vector2(-35, 80));
                dive.Zoom(1.2f);
                break;
            case 703:
                Check(dive is { Marine: false, Cell: 4140, Population: > 0 }, "river bottom");
                Snap("decomposition");
                var center = GetViewport().GetVisibleRect().Size * .5f;
                HandleInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = center, Pressed = true });
                Check(pressed != null, "pending underwater click");
                Tap(Key.R);
                Check(pressed == null && dive == null, "cancel click when leaving water");
                HandleInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = center, Pressed = false });
                Check(game.Power == Blessing.Rain && metrics.Count(Intent.Rain, false) == 0,
                    "a water click cannot apply a power to the surface");
                Tap(Key.Escape);
                GD.Print("EARTH B ECOLOGY PASS: habitats, canopy, elephants, samples, feeding, selection, residents.");
                CloseGame();
                break;
        }
    }

    // Sample 10 simulation frames/second in an isolated world, never faster in the live game.
    private void VerifyCamera(int frame)
    {
        switch (frame)
        {
            case 3:
                Tap(Key.Tab);
                Tap(Key.U);
                Check(observing && !game.Tools && game.Speed == 1, "automatic observation");
                break;
            case 46:
                Check(meadow is { HasDeer: true, Following: true }, "wildlife camera");
                Snap("observing");
                break;
            case 100:
                Check(meadow is { HasFish: true }, "lakeside");
                Snap("shoal");
                break;
            case 195:
                Check(meadow is { HasElephants: true }, "elephant camera");
                Snap("herd");
                break;
            case 265:
                Check(game.World.Camp == meadow?.Cell, "camera follows first people");
                Snap("camp-watch");
                break;
            case 341:
                Check(meadow?.FollowingResident == true, "worker camera");
                Snap("gatherer");
                Tap(Key.Space);
                break;
            case 385:
                Check(meadow?.FollowingResident == true && game.Paused, "camera pauses");
                Tap(Key.Space);
                Tap(Key.Key3);
                break;
            case 466:
                Check(observing && game.World.LastMigration.HasValue, "migration at high speed");
                Check(metrics.Count(Intent.Explore, false) == 0 && metrics.Count(Intent.Migration, false) == 0 &&
                    metrics.Count(Intent.Companion, false) == 0 && metrics.Count(Intent.Resident, false) == 0 &&
                    metrics.Count(Intent.Power, false) == 0, "automatic actions emit no user clicks");
                Tap(Key.Escape);
                Check(!observing && !game.Paused && game.Speed == 16, "escape returns control");
                Tap(Key.U);
                Tap(Key.Tab);
                Check(!observing && game.Tools && metrics.Results(Intent.Observe, Failure.None) == 2, "tools return control");
                Tap(Key.Tab);
                Tap(Key.U);
                Tap(Key.U);
                Check(!observing && metrics.Count(Intent.Observe, true) == 4, "manual leave");
                GD.Print("EARTH B CAMERA PASS: wildlife, water, camp, resident, migration, pause, manual controls.");
                CloseGame();
                break;
        }
    }
}
