using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LastOrder.EditorTools
{
    /// <summary>Сборка Windows-билда: меню «Last Order → Собрать билд (Windows)» → Builds/Windows/LastOrder.exe.</summary>
    public static partial class LastOrderBuilder
    {
        const string BuildPath = "Builds/Windows/LastOrder.exe";

        [MenuItem("Last Order/Собрать билд (Windows)")]
        public static void BuildWindows()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    $"{ScenesDir}/{Scenes.MainMenu}.unity",
                    $"{ScenesDir}/{Scenes.Cafe}.unity",
                    $"{ScenesDir}/{Scenes.Basement}.unity",
                },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"LAST ORDER BUILD: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, ошибок: {report.summary.totalErrors}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Для batchmode: собрать сцены и сразу билд.</summary>
        public static void BuildAllAndPlayer()
        {
            BuildAll();
            BuildWindows();
        }
    }
}
