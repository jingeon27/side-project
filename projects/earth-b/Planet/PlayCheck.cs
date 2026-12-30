using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private string? capture;
    private int frames;
    private DirectoryInfo? scratch;

    private string LaunchDirectory()
    {
        var args = OS.GetCmdlineUserArgs();
        capture = args.FirstOrDefault(a => a.StartsWith("--capture=", StringComparison.Ordinal))?.Substring(10);
        if (capture == null) return ProjectSettings.GlobalizePath("user://");
        scratch = Directory.CreateTempSubdirectory("earth-b-demo-");
        return scratch.FullName;
    }

    private void VerifyFrame()
    {
        try
        {
            switch (++frames)
            {
                case 10:
                    Check(orbit.Hit(GetViewport().GetVisibleRect().Size / 2).DistanceTo(orbit.Center) < .001f, "camera hit");
                    for (var i = 0; i < 8192; i++) Check(Orbit.CellAt(Orbit.CellNormal(i)) == i, "cell coordinates");
                    Snap("orbit");
                    Tap(Key.Tab);
                    break;
                case 15:
                    Snap("tools");
                    Check(game.Tools, "toolkit opened");
                    Tap(Key.Tab);
                    Tap(Key.G);
                    break;
                case 25:
                    Check(meadow?.Cell == Home && game.World.Tick > 0, "living ground");
                    Snap("meadow");
                    Tap(Key.I);
                    break;
                case 28:
                    Snap("landscape");
                    Tap(Key.I);
                    Tap(Key.R);
                    Press(GetViewport().GetVisibleRect().Size / 2);
                    Check(game.World.BlessedUntil[Home] > game.World.Tick, "rain applied");
                    break;
                case 56:
                    Snap("rain");
                    Tap(Key.G);
                    Tap(Key.L);
                    Tap(Key.Tab);
                    break;
                case 62:
                    Snap("tools-en");
                    Check(meadow == null && game.Tools && english, "returned to orbit");
                    Tap(Key.Tab);
                    Tap(Key.Space);
                    Check(game.Paused, "paused");
                    var occupied = game.World.Villages;
                    var site = Enumerable.Range(0, 8192).First(c => game.World.CanApply(Blessing.Village, c));
                    Tap(Key.V);
                    UsePower(site);
                    Check(game.World.Villages == occupied + 1, "founded a village");
                    var seed = Enumerable.Range(0, 8192).First(c => game.World.CanApply(Blessing.Forest, c));
                    Tap(Key.F);
                    UsePower(seed);
                    Check(game.World.Forest[seed] >= 35, "planted a forest");
                    var copy = new PlanetSlot(Path.Combine(scratch!.FullName, "planet.eb")).Open();
                    Check(copy.Villages == game.World.Villages && copy.Tick == game.World.Tick, "saved planet");
                    GD.Print("EARTH B PASS: globe, 8192 cells, tools, growth, ground, rain, forest, village, restore.");
                    GetTree().Quit();
                    break;
            }
        }
        catch (Exception ex) { GD.PushError(ex.Message); GetTree().Quit(1); }
    }

    private static void Check(bool ok, string check)
    {
        if (!ok) throw new InvalidDataException($"Planet verification failed at {check}.");
    }

    private void Tap(Key code) => _Input(new InputEventKey { Keycode = code, Pressed = true });

    private void Press(Vector2 point)
    {
        _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = point, Pressed = true });
        _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = point, Pressed = false });
    }

    private void Snap(string name)
    {
        using var shot = GetViewport().GetTexture().GetImage();
        var result = shot.SavePng(Path.Combine(capture!, name + ".png"));
        Check(result == Error.Ok, name);
        GD.Print("Captured ", name, " ", shot.GetSize());
    }
}
