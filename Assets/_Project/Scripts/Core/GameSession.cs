using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastOrder
{
    public enum GameStage
    {
        Prologue,
        Act1,
        Act2,
        Night2,
        Finale
    }

    [System.Serializable]
    public struct JournalEntry
    {
        public string id;
        public string title;
        public string text;
    }

    public static class Scenes
    {
        public const string MainMenu = "Scene_MainMenu";
        public const string Cafe = "Scene_Cafe";
        public const string Basement = "Scene_Basement";
    }

    public static class GameSession
    {
        public const int TotalPages = 5;
        public const int CafePages = 2;
        public const int TotalLabels = 6;
        public const int AddictionLevel = 7;
        public const float MaxHealth = 100f;

        public static bool IsStarted { get; private set; }
        public static GameStage Stage;
        public static float Health;
        public static float Caffeine;
        public static int Beans;
        public static int Pages;
        public static int Labels;
        public static int Fuses;
        public static int BeansEaten;
        public static bool ArabicaBurned;
        public static bool HasBasementKey;
        public static bool HasDrink;
        public static bool RegisterClosed;
        public static bool LightsOff;
        public static float ClockSeconds;
        public static string SpawnPoint;

        public static readonly HashSet<string> Collected = new HashSet<string>();
        public static readonly List<JournalEntry> Journal = new List<JournalEntry>();
        public static int UnreadJournal;

        public static bool AddJournal(string id, string title, string text)
        {
            foreach (var e in Journal) if (e.id == id) return false;
            Journal.Add(new JournalEntry { id = id, title = title, text = text });
            UnreadJournal++;
            return true;
        }

        public const string SaveKey = "save_v2";

        [System.Serializable]
        struct Snapshot
        {
            public string Scene;
            public GameStage Stage;
            public float Health, Caffeine, Clock;
            public int Beans, Pages, Labels, BeansEaten, Fuses;
            public bool Key, Drink, Register, Lights, Burned;
            public string Spawn;
            public string[] Collected;
            public JournalEntry[] Journal;
        }

        static Snapshot checkpoint;

        public static void NewGame()
        {
            IsStarted = true;
            Stage = GameStage.Prologue;
            Health = MaxHealth;
            Caffeine = 0f;
            Beans = 0;
            Pages = 0;
            Labels = 0;
            Fuses = 0;
            BeansEaten = 0;
            ArabicaBurned = false;
            HasBasementKey = false;
            HasDrink = false;
            RegisterClosed = false;
            LightsOff = false;
            ClockSeconds = 0f;
            SpawnPoint = null;
            Collected.Clear();
            Journal.Clear();
            UnreadJournal = 0;
            Flashlight.Battery = 1f;
        }

        public static void SaveCheckpoint()
        {
            var ids = new string[Collected.Count];
            Collected.CopyTo(ids);
            checkpoint = new Snapshot
            {
                Stage = Stage, Health = Health, Caffeine = Caffeine, Clock = ClockSeconds,
                Beans = Beans, Pages = Pages, Labels = Labels, BeansEaten = BeansEaten, Fuses = Fuses,
                Key = HasBasementKey, Drink = HasDrink, Register = RegisterClosed, Lights = LightsOff,
                Burned = ArabicaBurned, Spawn = SpawnPoint, Collected = ids,
                Journal = Journal.ToArray(),
                Scene = SceneManager.GetActiveScene().name
            };
            if (checkpoint.Scene == Scenes.Cafe || checkpoint.Scene == Scenes.Basement)
            {
                PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(checkpoint));
                PlayerPrefs.Save();
            }
        }

        public static bool HasSave => ParseSave(PlayerPrefs.GetString(SaveKey, ""), out _);

        public static string ExportCheckpoint() => JsonUtility.ToJson(checkpoint);

        static bool ParseSave(string json, out Snapshot snapshot)
        {
            snapshot = default;
            if (string.IsNullOrEmpty(json)) return false;
            try { snapshot = JsonUtility.FromJson<Snapshot>(json); }
            catch (System.ArgumentException) { return false; }
            return snapshot.Scene == Scenes.Cafe || snapshot.Scene == Scenes.Basement;
        }

        public static bool ImportCheckpoint(string json, out string scene)
        {
            scene = null;
            if (!ParseSave(json, out var snapshot)) return false;
            checkpoint = snapshot;
            LoadCheckpoint();
            IsStarted = true;
            scene = snapshot.Scene;
            return true;
        }

        public static bool LoadSaved(out string scene) => ImportCheckpoint(PlayerPrefs.GetString(SaveKey, ""), out scene);

        public static void DeleteSave()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        public static void LoadCheckpoint()
        {
            Stage = checkpoint.Stage;
            Health = checkpoint.Health;
            Caffeine = checkpoint.Caffeine;
            ClockSeconds = checkpoint.Clock;
            Beans = checkpoint.Beans;
            Pages = checkpoint.Pages;
            Labels = checkpoint.Labels;
            Fuses = checkpoint.Fuses;
            BeansEaten = checkpoint.BeansEaten;
            ArabicaBurned = checkpoint.Burned;
            HasBasementKey = checkpoint.Key;
            HasDrink = checkpoint.Drink;
            RegisterClosed = checkpoint.Register;
            LightsOff = checkpoint.Lights;
            SpawnPoint = checkpoint.Spawn;
            Collected.Clear();
            if (checkpoint.Collected != null) Collected.UnionWith(checkpoint.Collected);
            Journal.Clear();
            if (checkpoint.Journal != null) Journal.AddRange(checkpoint.Journal);
            UnreadJournal = 0;
        }

        public static bool Has(string flag) => Collected.Contains(flag);

        public static string ClockText()
        {
            int total = 23 * 3600 + 40 * 60 + (int)ClockSeconds;
            int h = (total / 3600) % 24, m = (total / 60) % 60, s = total % 60;
            return $"{h:00}:{m:00}:{s:00}";
        }
    }
}
