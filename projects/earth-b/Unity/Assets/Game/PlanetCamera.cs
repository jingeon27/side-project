using UnityEngine;

namespace EarthB.Game
{
    // Start above east Asia. Approaching the surface pitches the lens towards the horizon.
    internal sealed class PlanetCamera
    {
        private readonly Camera camera;
        private readonly PlanetSurface surface;
        private float longitude = 122.4f, latitude = 32.2f;
        private float zoom, desired;
        public float Magnification => Mathf.Exp(zoom);
        public float NearView { get; private set; }
        public bool Close => desired > 2.4f;

        public PlanetCamera(Camera camera, PlanetSurface surface)
        {
            this.camera = camera;
            this.surface = surface;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.cullingMask = -1;
            camera.nearClipPlane = .014f;
            camera.farClipPlane = 90;
            camera.fieldOfView = 45;
            camera.allowHDR = true;
            camera.allowMSAA = true;
            Place(0, false);
        }

        public void Orbit(float dx, float dy)
        {
            var degrees = 105f / Mathf.Max(1, Screen.height) / Magnification;
            var eastward = dx * degrees / Mathf.Max(.27f, Mathf.Cos(latitude * Mathf.Deg2Rad));
            longitude = Mathf.Repeat(longitude - eastward + 180, 360) - 180;
            latitude = Mathf.Clamp(latitude + dy * degrees, -84, 84);
        }

        public void Zoom(float stops) => desired = Mathf.Clamp(desired + stops * .22f, 0, 3.22f);

        public void ToggleDistance(int cell)
        {
            if (Close) { desired = 0; return; }
            (longitude, latitude) = PlanetGrid.Center(cell);
            desired = 3.22f;
        }

        public void Place(float seconds, bool animate)
        {
            zoom = Mathf.Lerp(zoom, desired, 1 - Mathf.Exp(-seconds * 9));
            if (animate) longitude = Mathf.Repeat(longitude + seconds * 1.7f / Magnification + 180, 360) - 180;
            var up = PlanetSurface.Direction(longitude, latitude);
            var north = PlanetSurface.Direction(longitude, latitude + 90);
            var altitude = 18.75f / Magnification;
            NearView = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(7, 1.5f, altitude));
            var pivot = surface.Position((longitude + 180) / 360 * EarthB.Session.Biosphere.Width,
                (90 - latitude) / 180 * EarthB.Session.Biosphere.Height);
            pivot = up * (PlanetSurface.Radius + Mathf.Max(0, pivot.magnitude - PlanetSurface.Radius) * NearView);
            var tilt = NearView * 1.04f;
            var eye = pivot + (up * Mathf.Cos(tilt) - north * Mathf.Sin(tilt)) * altitude;
            var direction = eye.normalized;
            var lon = Mathf.Atan2(direction.x, -direction.z);
            var lat = Mathf.Asin(direction.y);
            var floor = surface.Position((lon / (2 * Mathf.PI) + .5f) * EarthB.Session.Biosphere.Width,
                (.5f - lat / Mathf.PI) * EarthB.Session.Biosphere.Height);
            if (eye.magnitude < floor.magnitude + .24f) eye = direction * (floor.magnitude + .24f);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(pivot - eye, north));
        }

        public int Pick(Vector2 screen)
        {
            var ray = camera.ScreenPointToRay(new Vector3(screen.x, Screen.height - screen.y, 0));
            return Physics.Raycast(ray, out var hit, 80f) && hit.collider is MeshCollider
                ? PlanetSurface.Cell(hit.point) : -1;
        }
    }
}
