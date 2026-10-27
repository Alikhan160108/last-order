using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastOrder.EditorTools
{
    /// <summary>
    /// Следит, чтобы в Build Settings были все 3 сцены и главное меню стояло первым.
    /// Без этого SceneManager.LoadScene("Scene_MainMenu") не работает (например, кнопка
    /// «Главное меню» после смерти), а билд запускается не с меню.
    /// Срабатывает при каждом открытии редактора и после компиляции скриптов.
    /// </summary>
    [InitializeOnLoad]
    public static class BuildScenesGuard
    {
        const string Dir = "Assets/_Project/Scenes/";

        static readonly string[] RequiredScenes =
        {
            Dir + Scenes.MainMenu + ".unity", // индекс 0 — с него стартует билд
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

            // Свои дополнительные сцены автора сохраняем после обязательных.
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
