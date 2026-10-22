using System.Collections.Generic;

namespace LastOrder
{
    /// <summary>Этапы прохождения из концепт-документа.</summary>
    public enum GameStage
    {
        Prologue, // зал: закрыть кассу и выключить свет
        Act1,     // зал: 2 страницы + ключ от подвала
        Act2,     // подвал: ещё 3 страницы
        Finale    // зал: сварить «Последний заказ» и подать монстру
    }

    /// <summary>Имена сцен в Build Settings.</summary>
    public static class Scenes
    {
        public const string MainMenu = "Scene_MainMenu";
        public const string Cafe = "Scene_Cafe";
        public const string Basement = "Scene_Basement";
    }

    /// <summary>
    /// Состояние одного прохождения. Это обычный static-класс, а не MonoBehaviour,
    /// поэтому данные переживают загрузку сцен (зал -> подвал -> зал).
    /// </summary>
    public static class GameSession
    {
        public const int TotalPages = 5;
        public const int CafePages = 2;
        public const float MaxHealth = 100f;

        public static bool IsStarted { get; private set; }
        public static GameStage Stage;
        public static float Health;
        public static float Caffeine;
        public static int Beans;
        public static int Pages;
        public static bool HasBasementKey;
        public static bool HasDrink;
        public static bool RegisterClosed;
        public static bool LightsOff;
        public static float ClockSeconds; // игровое время с 23:40
        public static string SpawnPoint;  // имя точки появления в следующей сцене

        /// <summary>Id подобранных предметов, чтобы они не появлялись снова при возврате в зал.</summary>
        public static readonly HashSet<string> Collected = new HashSet<string>();

        // Контрольная точка: копия состояния на момент входа в сцену (для «Повторить»).
        struct Snapshot
        {
            public GameStage Stage;
            public float Health, Caffeine, Clock;
            public int Beans, Pages;
            public bool Key, Drink, Register, Lights;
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
                Beans = Beans, Pages = Pages, Key = HasBasementKey, Drink = HasDrink,
                Register = RegisterClosed, Lights = LightsOff, Spawn = SpawnPoint, Collected = ids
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
            HasBasementKey = checkpoint.Key;
            HasDrink = checkpoint.Drink;
            RegisterClosed = checkpoint.Register;
            LightsOff = checkpoint.Lights;
            SpawnPoint = checkpoint.Spawn;
            Collected.Clear();
            if (checkpoint.Collected != null) Collected.UnionWith(checkpoint.Collected);
        }

        /// <summary>Часы для планшета: старт в 23:40:00.</summary>
        public static string ClockText()
        {
            int total = 23 * 3600 + 40 * 60 + (int)ClockSeconds;
            int h = (total / 3600) % 24, m = (total / 60) % 60, s = total % 60;
            return $"{h:00}:{m:00}:{s:00}";
        }
    }
}
