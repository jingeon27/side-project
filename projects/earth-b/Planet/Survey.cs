using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// Reproducible camera pass for --write-movie. It only runs in an isolated preview world.
public partial class Earth
{
    private bool survey;
    private double previousTime = -1;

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
        if (Crossed(9.9)) Follow();
        if (Crossed(10.9))
        {
            game.Select(Blessing.Rain);
            UsePower(Home);
        }
        if (Crossed(13.8) || Crossed(17.3) || Crossed(20.6) || Crossed(23.9) || Crossed(27.2) || Crossed(30.5))
            Travel(Ecoregions.Next(game.World, meadow!.Cell));
        if (Crossed(30.5)) elapsed = 114;
        if (meadow != null && !meadow.Following)
        {
            var rate = meadow.Habitat switch
            {
                Biome.Desert => -16f,
                Biome.Alpine => 13f,
                Biome.Boreal => -14f,
                Biome.Savanna => -18f,
                _ => 12f
            };
            meadow.Drag(new Vector2(rate * (float)dt, 0));
            if (now > 13.8) meadow.Zoom((float)dt * .67f);
        }
        if (Crossed(33.8)) sounds.Muted = true;
        if (Crossed(34)) CloseGame();
        previousTime = now;
    }
}
