using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private enum Shot
    {
        Start, Korea, Deer, Shore, Africa, Elephants,
        Cradle, SettlementView, Resident, Companion, Canopy, Migration, Arrival
    }

    private bool observing, fadingOut;
    private ColorRect? curtain;
    private float opacity, shotAge;
    private Shot shot;
    private Settlement filmedEpoch;
    private int filmedSite, migrationTick, landing, savanna;

    private void ToggleObservation()
    {
        metrics.Click(Intent.Observe);
        if (observing)
        {
            StopObservation();
            Say(T("자동 관찰을 마쳤습니다.", "Observation ended."), 2);
        }
        else
        {
            observing = true;
            migrationTick = savanna = -1;
            shot = Shot.Start;
            shotAge = 0;
            cameraUntil = clock + 6;
            fadingOut = meadow != null;
            if (!fadingOut && !game.Paused && !reconnecting) NextShot();
            Say(T("자동 관찰 중   U  직접 조작", "Observing   U  Take control"), 3);
        }
        metrics.Complete(Intent.Observe);
    }

    private void StopObservation()
    {
        if (!observing) return;
        observing = fadingOut = false;
        opacity = 0;
        if (curtain != null) curtain.Visible = false;
        if (meadow == null) orbit.Select(orbit.Focus);
        else if (shot != Shot.Start && meadow.Following) meadow.Release();
        cameraUntil = clock + 6;
    }

    // Never leave the image obscured when the host pauses during a transition.
    private void Direct(float dt)
    {
        if (!observing) return;
        cameraUntil = clock + 6;
        if (game.Paused || reconnecting)
        {
            fadingOut = false;
            if (opacity <= 0) return;
        }
        if (fadingOut || opacity > 0)
        {
            if (curtain == null)
            {
                curtain = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
                var layer = hud.GetParent();
                layer.AddChild(curtain);
                layer.MoveChild(curtain, 0);
                curtain.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            }
            // Give the renderer a fully covered frame before a new landscape is built.
            if (fadingOut && opacity >= 1)
            {
                NextShot();
                fadingOut = false;
            }
            else opacity = Mathf.MoveToward(opacity, fadingOut ? 1 : 0, dt / (fadingOut ? .32f : .46f));
            curtain.Color = new Color(.006f, .014f, .021f, Mathf.SmoothStep(0, 1, opacity));
            curtain.Visible = opacity > 0;
            return;
        }

        if (shot == Shot.Start && meadow == null) { NextShot(); return; }
        shotAge += dt;
        if (meadow is { Following: false }) meadow.Drag(new Vector2(5 * dt, 0));
        var world = game.World;
        var hold = shot switch
        {
            Shot.Start => 0,
            Shot.Korea or Shot.Africa or Shot.Cradle => 1.85f,
            Shot.Migration => 3.8f,
            Shot.Deer or Shot.Shore => 4.8f,
            Shot.Elephants or Shot.Resident => 7.6f,
            _ => 6.3f
        };
        // Finish an active journey before picking up a newer one on a fast server.
        if (shot != Shot.Migration)
        {
            if (world.Epoch != filmedEpoch || world.FocusSite != filmedSite) hold = 1.4f;
            if (world.LastMigration is { } trip && trip.Tick > migrationTick)
                hold = shot == Shot.Arrival ? 4.2f : 1.6f;
        }
        if (shotAge < hold) return;
        if (shot == Shot.SettlementView && world.Epoch == filmedEpoch && world.FocusSite == filmedSite &&
            (world.LastMigration?.Tick ?? -1) <= migrationTick && meadow?.TrackResident() == true)
        {
            // Tracking already eases from the wide view to the resident.
            shot = Shot.Resident;
            shotAge = 0;
        }
        else fadingOut = true;
    }

    private void NextShot()
    {
        var world = game.World;
        var changed = shot == Shot.Start || filmedSite != world.FocusSite || filmedEpoch != world.Epoch;
        filmedSite = world.FocusSite;
        filmedEpoch = world.Epoch;
        shotAge = 0;
        // A cached landscape must not resume tracking on a later manual visit.
        if (meadow?.Following == true) meadow.Release();

        // Resolve destinations under the fade. A camp or village can change while fading out.
        if (shot == Shot.Migration && world.Town[landing] != 0)
        {
            Ground(Shot.Arrival, landing);
            FrameSettlement(world.CultureAt(landing));
            return;
        }
        if (world.LastMigration is { } trip && trip.Tick > migrationTick && world.Town[trip.Destination] != 0)
        {
            migrationTick = trip.Tick;
            landing = trip.Destination;
            shot = Shot.Migration;
            if (meadow != null) ReturnToOrbit();
            orbit.CenterOn(Orbit.CellNormal(trip.Origin));
            orbit.TraceMigration(trip.Origin, landing);
            return;
        }

        if (filmedEpoch == Settlement.Wilderness)
        {
            switch (changed ? Shot.Start : shot)
            {
                case Shot.Korea:
                    Ground(Shot.Deer, Home);
                    meadow!.FrameLandscape();
                    if (meadow.HasDeer) meadow.Follow();
                    break;
                case Shot.Deer:
                    Ground(Shot.Shore, Home);
                    if (!meadow!.FrameShore()) meadow.FrameCanopy();
                    break;
                case Shot.Shore:
                    if (savanna < 0) savanna = Ecoregions.Locate(world, Biome.Savanna);
                    Fly(Shot.Africa, savanna);
                    break;
                case Shot.Africa:
                    Ground(Shot.Elephants, savanna);
                    meadow!.FrameLandscape();
                    if (meadow.HasElephants) meadow.Follow();
                    break;
                default:
                    Fly(Shot.Korea, Home);
                    break;
            }
            return;
        }

        var site = world.Camp >= 0 ? world.Camp : filmedSite;
        if (meadow?.Cell != site && (shot != Shot.Cradle || orbit.Selected != site))
            Fly(Shot.Cradle, site);
        else if (!changed && shot == Shot.Resident && meadow is { HasDog: true })
        {
            shot = Shot.Companion;
            meadow.FrameLandscape();
            meadow.Follow();
        }
        else if (!changed && shot is Shot.Resident or Shot.Companion && meadow != null)
        {
            shot = Shot.Canopy;
            if (!meadow.FrameShore()) meadow.FrameCanopy();
        }
        else
        {
            Ground(Shot.SettlementView, site);
            FrameSettlement(filmedEpoch);
        }
    }

    private void Fly(Shot view, int cell)
    {
        shot = view;
        if (meadow != null) ReturnToOrbit();
        orbit.FrameSite(cell);
    }

    private void Ground(Shot view, int cell)
    {
        shot = view;
        if (meadow?.Cell != cell) EnterTerrain(cell, null);
    }

    private void FrameSettlement(Settlement stage)
    {
        if (stage == Settlement.Village) meadow!.FrameVillage();
        else meadow!.FrameCamp();
    }
}
