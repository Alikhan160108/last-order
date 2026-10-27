using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace LastOrder
{
    /// <summary>
    /// Автопроверка билда: запусти игру с аргументом -smoketest, и она сама пройдёт
    /// все сцены и этапы (меню → зал → подвал → финал → победа), а в лог напишет число ошибок.
    /// Пример: LastOrder.exe -batchmode -nographics -smoketest -logFile smoke.log
    /// С аргументом -screenshots ПАПКА (без -batchmode) ещё и сохранит скриншоты каждого этапа.
    /// Без -smoketest скрипт ничего не делает.
    /// </summary>
    public class SmokeTest : MonoBehaviour
    {
        int errors;
        string shotsDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-smoketest") < 0) return;
            var go = new GameObject("SmokeTest");
            DontDestroyOnLoad(go);
            go.AddComponent<SmokeTest>();
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
        }

        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-screenshots");
            if (i >= 0 && i + 1 < args.Length) { shotsDir = args[i + 1]; Directory.CreateDirectory(shotsDir); }

            yield return new WaitForSeconds(1.5f);
            yield return Shot("01_menu");
            GameSession.NewGame();
            yield return Load(Scenes.Cafe);
            Report("cafe prologue");
            yield return Shot("02_cafe_prologue");
            yield return Cameras("03_prologue_cam", 2, 3);

            GameSession.RegisterClosed = true;
            GameSession.LightsOff = true;
            LevelDirector.Instance.OnPrologueStep();
            yield return new WaitForSeconds(3f);
            Report("cafe act1");
            yield return Shot("04_cafe_act1_dark");

            var player = LevelDirector.Instance.Player;
            NoiseSystem.Emit(player.transform.position, 100f, true, NoiseKind.Footsteps);
            yield return new WaitForSeconds(4f);
            Report("cafe after noise");
            yield return Cameras("05_act1_cam", 1, 2, 3, 4, 5, 6);

            GameSession.Beans = 2;
            player.Caffeine.EatBeans();
            player.Caffeine.EatBeans();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("06_cafe_caffeine");

            GameSession.Health = GameSession.MaxHealth; // монстр мог ударить — проверяем дальше «с нуля»
            GameSession.Caffeine = 0f;
            GameSession.HasBasementKey = true;
            GameSession.Pages = GameSession.CafePages;
            LevelDirector.Instance.GoToScene(Scenes.Basement, "Spawn_Stairs", GameStage.Act2);
            yield return new WaitForSeconds(4f);
            Report("basement");
            yield return Shot("07_basement_dark");
            GameSession.Caffeine = 50f;
            yield return new WaitForSeconds(1.5f);
            yield return Shot("08_basement_caffeine");
            yield return Cameras("09_basement_cam", 7, 8, 9);

            GameSession.Health = GameSession.MaxHealth;
            GameSession.Caffeine = 0f;
            GameSession.Pages = GameSession.TotalPages;
            LevelDirector.Instance.GoToScene(Scenes.Cafe, "Spawn_FromBasement", GameStage.Finale);
            yield return new WaitForSeconds(4f);
            Report("cafe finale");
            yield return Shot("10_cafe_finale");

            GameSession.HasDrink = true;
            LevelDirector.Instance.Win();
            yield return new WaitForSeconds(4f);
            Report("win");
            yield return Shot("11_win");

            yield return DeathToMenu();

            Debug.Log($"SMOKETEST RESULT: errors={errors}");
            Application.Quit(errors == 0 ? 0 : 1);
        }

        /// <summary>Смерть → экран поражения → кнопка «Главное меню» должна открыть меню.</summary>
        IEnumerator DeathToMenu()
        {
            GameSession.NewGame();
            GameSession.Stage = GameStage.Act1;
            GameSession.RegisterClosed = GameSession.LightsOff = true;
            yield return Load(Scenes.Cafe);
            LevelDirector.Instance.Player.Health.Damage(1000f);
            yield return new WaitForSeconds(2.5f);
            yield return Shot("12_lose");

            var button = GameObject.Find("EndScreen/MainMenu");
            if (button == null) { Debug.LogError("SMOKETEST: на экране поражения нет кнопки «Главное меню»"); yield break; }

            // Что лежит под кнопкой: если сверху что-то другое, клик мышью до неё не дойдёт.
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            string top = hits.Count > 0 ? hits[0].gameObject.name : "ничего";
            Debug.Log($"SMOKETEST [lose] под курсором на кнопке: {top}");
            if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(button.transform))
                Debug.LogError($"SMOKETEST: кнопку «Главное меню» перекрывает {top}");

            ExecuteEvents.Execute(button, pointer, ExecuteEvents.pointerClickHandler);
            yield return new WaitForSeconds(2f);
            if (SceneManager.GetActiveScene().name != Scenes.MainMenu)
                Debug.LogError("SMOKETEST: после смерти кнопка не открыла главное меню");
            Report("lose -> main menu");
            yield return Shot("13_menu_after_death");
        }

        IEnumerator Load(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return new WaitForSeconds(2f);
        }

        IEnumerator Shot(string name)
        {
            if (shotsDir == null) yield break;
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(shotsDir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        IEnumerator Cameras(string prefix, params int[] numbers)
        {
            if (shotsDir == null || SecurityTablet.Instance == null) yield break;
            SecurityTablet.Instance.Open();
            foreach (int n in numbers)
            {
                SecurityTablet.Instance.SelectCamera(n);
                yield return new WaitForSeconds(0.3f);
                yield return Shot($"{prefix}{n}");
            }
            SecurityTablet.Instance.Close();
        }

        void Report(string step)
        {
            var monster = MonsterAI.Active;
            string m = monster == null ? "none"
                : $"{monster.CurrentState} pos={monster.transform.position} onNavMesh={monster.GetComponent<NavMeshAgent>().isOnNavMesh}";
            var p = LevelDirector.Instance != null ? LevelDirector.Instance.Player : null;
            Debug.Log($"SMOKETEST [{step}] scene={SceneManager.GetActiveScene().name} stage={GameSession.Stage} " +
                      $"player={(p != null ? p.transform.position.ToString() : "none")} hp={GameSession.Health} monster={m} " +
                      $"cams={SecurityCamera.All.Count} errors={errors}");
        }
    }
}
