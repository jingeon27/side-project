using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace EarthB.Editor
{
    public static class PlayerBuild
    {
        [MenuItem("Earth B/Build Windows x64")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Windows/EarthB.exe");

        [MenuItem("Earth B/Build macOS")]
        public static void Mac() => Build(BuildTarget.StandaloneOSX, "macOS/EarthB.app");

        private static void Build(BuildTarget target, string output)
        {
            if (!File.Exists("Assets/StreamingAssets/earth-parity.txt"))
                throw new InvalidOperationException("Run the Unity verification prepare command first.");
            PlayerSettings.companyName = "EarthB";
            PlayerSettings.productName = "Earth B";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            var path = Path.Combine("Builds", output);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new[] { "Assets/EarthB.unity" }, path, target, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Player build failed: {report.summary.result}");
        }
    }
}
