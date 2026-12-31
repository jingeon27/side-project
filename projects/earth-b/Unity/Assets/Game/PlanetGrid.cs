using System;
using EarthB.Session;

namespace EarthB.Game
{
    // Coordinates used in both the Unity mesh and the camera's raycast result.
    public static class PlanetGrid
    {
        public const int Columns = Biosphere.Width * 6;
        public const int Rows = Biosphere.Height * 6;
        public const float Radius = 10f;
        public static System.Collections.Generic.IReadOnlyList<string> Textures { get; } = new[]
        {
            "earth.jpg", "aerial_grass_rock_diff_1k.jpg", "rock_face_03_diff_1k.jpg"
        };

        public static (float x, float y, float z) Direction(double longitude, double latitude)
        {
            var x = longitude * Math.PI / 180;
            var y = latitude * Math.PI / 180;
            var latitudeCosine = Math.Cos(y);
            return ((float)(Math.Sin(x) * latitudeCosine), (float)Math.Sin(y), (float)(-Math.Cos(x) * latitudeCosine));
        }

        public const int Home = 18 * Biosphere.Width + 109;

        public static (float longitude, float latitude) Center(int cell) =>
            ((cell % Biosphere.Width + .5f) * 360 / Biosphere.Width - 180,
                90 - (cell / Biosphere.Width + .5f) * 180 / Biosphere.Height);

        public static int Pick(double x, double y, double z)
        {
            var u = Math.Atan2(x, -z) / (2 * Math.PI) + .5;
            var v = .5 - Math.Atan2(y, Math.Sqrt(x * x + z * z)) / Math.PI;
            return Math.Min(Biosphere.Height - 1, (int)(v * Biosphere.Height)) * Biosphere.Width +
                (int)(u * Biosphere.Width) % Biosphere.Width;
        }

        public static float Relief(float elevation) => elevation <= 0 ? Math.Max(-.44f, elevation * .00014f)
            : .007f + .72f * (float)Math.Pow(Math.Min(1.35f, elevation / 6200f), .82f);
    }
}
