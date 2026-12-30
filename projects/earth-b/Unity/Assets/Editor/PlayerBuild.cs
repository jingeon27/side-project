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
            foreach (var name in EarthB.Game.PlanetGrid.Textures)
                if (!File.Exists("Assets/StreamingAssets/" + name))
                    throw new InvalidOperationException("Run the Unity verification prepare command first.");
            if (!File.Exists("Assets/StreamingAssets/earth-parity.txt"))
                throw new InvalidOperationException("Missing parity data. Run the Unity verification prepare command first.");
            foreach (var shaderPath in Directory.GetFiles("Assets/Resources", "*.shader"))
            {
                var shader = AssetDatabase.LoadAssetAtPath<UnityEngine.Shader>(shaderPath.Replace('\\', '/'));
                if (shader == null || ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException($"Earth B shader import failed: {shaderPath}");
            }
            PlayerSettings.companyName = "EarthB";
            PlayerSettings.productName = "Earth B";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = UnityEngine.FullScreenMode.FullScreenWindow;
            var path = Path.Combine("Builds", output);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new[] { "Assets/EarthB.unity" }, path, target, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Player build failed: {report.summary.result}");
        }
    }
}
