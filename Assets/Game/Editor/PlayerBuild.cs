using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// `make build`: a Windows player of the match scene in Build/Windows, with the Data
    /// folder copied beside it as its StreamingAssets/Data once it is built — the sim reads
    /// its JSON from files, and no second copy of Data is kept in the project.
    /// </summary>
    public static class PlayerBuild
    {
        public const string Folder = "Build/Windows";
        public const string Player = Folder + "/SinkingShip.exe";

        /// <summary>The editor's argument that has the player built for development (`make build DEV=1`): its profiler's markers timed (BenchRun).</summary>
        public const string DevelopmentFlag = "-developmentPlayer";

        public static void Windows()
        {
            BuildReport report = BuildPipeline.BuildPlayer(
                new BuildPlayerOptions
                {
                    scenes = new[] { SceneAuthoring.ScenePath },
                    locationPathName = Player,
                    target = BuildTarget.StandaloneWindows64,
                    options = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), DevelopmentFlag) >= 0 ? BuildOptions.Development : BuildOptions.None,
                });
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("build: " + summary.result + " · " + summary.totalErrors + " errors");
                EditorApplication.Exit(1);
                return;
            }

            string data = Path.Combine(Folder, "SinkingShip_Data", "StreamingAssets", "Data");
            if (Directory.Exists(data))
            {
                Directory.Delete(data, true);
            }

            Copy("Data", data);
            Debug.Log(
                "build: " + Player + " · " + (summary.totalSize / (1024 * 1024)) + " MB · "
                + PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone)
                + ((summary.options & BuildOptions.Development) != 0 ? " · development" : string.Empty));
        }

        private static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            }

            foreach (string folder in Directory.GetDirectories(from))
            {
                Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
            }
        }
    }
}
