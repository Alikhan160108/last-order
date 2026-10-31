using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastOrder.EditorTools
{
    [InitializeOnLoad]
    public static class BuildScenesGuard
    {
        const string Dir = "Assets/_Project/Scenes/";

        static readonly string[] RequiredScenes =
        {
            Dir + Scenes.MainMenu + ".unity",
            Dir + Scenes.Cafe + ".unity",
            Dir + Scenes.Basement + ".unity",
        };

        static BuildScenesGuard() => EditorApplication.delayCall += Ensure;

        public static void Ensure()
        {
            var current = EditorBuildSettings.scenes;
            if (IsCorrect(current)) return;

            var fixedList = new List<EditorBuildSettingsScene>();
            foreach (var path in RequiredScenes)
                if (File.Exists(path)) fixedList.Add(new EditorBuildSettingsScene(path, true));

            foreach (var scene in current)
                if (System.Array.IndexOf(RequiredScenes, scene.path) < 0) fixedList.Add(scene);

            EditorBuildSettings.scenes = fixedList.ToArray();
            Debug.Log("Last Order: список сцен в Build Settings восстановлен (меню, зал, подвал).");
        }

        static bool IsCorrect(EditorBuildSettingsScene[] scenes)
        {
            if (scenes.Length < RequiredScenes.Length) return false;
            for (int i = 0; i < RequiredScenes.Length; i++)
                if (scenes[i].path != RequiredScenes[i] || !scenes[i].enabled) return false;
            return true;
        }
    }
}
