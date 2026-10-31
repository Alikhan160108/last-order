using System.Collections.Generic;

namespace LastOrder
{
    public enum GameStage
    {
        Prologue,
        Act1,
        Act2,
        Finale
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
        public static int BeansEaten;
        public static bool ArabicaBurned;
        public static bool HasBasementKey;
        public static bool HasDrink;
        public static bool RegisterClosed;
        public static bool LightsOff;
        public static float ClockSeconds;
        public static string SpawnPoint;

        public static readonly HashSet<string> Collected = new HashSet<string>();

        struct Snapshot
        {
            public GameStage Stage;
            public float Health, Caffeine, Clock;
            public int Beans, Pages, Labels, BeansEaten;
            public bool Key, Drink, Register, Lights, Burned;
            public string Spawn;
            public string[] Collected;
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
            BeansEaten = 0;
            ArabicaBurned = false;
            HasBasementKey = false;
            HasDrink = false;
            RegisterClosed = false;
            LightsOff = false;
            ClockSeconds = 0f;
            SpawnPoint = null;
            Collected.Clear();
        }

        public static void SaveCheckpoint()
        {
            var ids = new string[Collected.Count];
            Collected.CopyTo(ids);
            checkpoint = new Snapshot
            {
                Stage = Stage, Health = Health, Caffeine = Caffeine, Clock = ClockSeconds,
                Beans = Beans, Pages = Pages, Labels = Labels, BeansEaten = BeansEaten,
                Key = HasBasementKey, Drink = HasDrink, Register = RegisterClosed, Lights = LightsOff,
                Burned = ArabicaBurned, Spawn = SpawnPoint, Collected = ids
            };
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
            BeansEaten = checkpoint.BeansEaten;
            ArabicaBurned = checkpoint.Burned;
            HasBasementKey = checkpoint.Key;
            HasDrink = checkpoint.Drink;
            RegisterClosed = checkpoint.Register;
            LightsOff = checkpoint.Lights;
            SpawnPoint = checkpoint.Spawn;
            Collected.Clear();
            if (checkpoint.Collected != null) Collected.UnionWith(checkpoint.Collected);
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
