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
    public class SmokeTest : MonoBehaviour
    {
        int errors;
        int unreachable;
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

            ScanReach();
            var interactor = LevelDirector.Instance.Player.GetComponent<PlayerInteractor>();
            yield return new WaitForSeconds(4f);
            FindAnyObjectByType<DialogueTrigger>().Interact(interactor);
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("03b_dialogue");
            yield return SkipDialogue();
            if (!GameSession.Has(Story.TalkFlag)) Debug.LogError("SMOKETEST: разговор с гостем не засчитан");

            FindAnyObjectByType<CashRegister>().Interact(interactor);
            FindAnyObjectByType<LightSwitch>().Interact(interactor);
            yield return new WaitForSeconds(3f);
            if (GameSession.Stage != GameStage.Act1) Debug.LogError("SMOKETEST: превращение не запустилось");
            Report("cafe act1");
            yield return Shot("04_cafe_act1_dark");

            var player = LevelDirector.Instance.Player;
            NoiseSystem.Emit(player.transform.position, 100f, true, NoiseKind.Footsteps);
            yield return new WaitForSeconds(4f);
            Report("cafe after noise");
            yield return Cameras("05_act1_cam", 1, 2, 3, 4, 5, 6);

            var phoneMonster = LevelDirector.Instance.Monster.gameObject;
            phoneMonster.SetActive(false);
            yield return new WaitForSeconds(15f);
            GameSession.Health = GameSession.MaxHealth;
            var phone = FindAnyObjectByType<Phone>();
            if (!phone.CanInteract(interactor)) Debug.LogError("SMOKETEST: телефон не зазвонил");
            else
            {
                phone.Interact(interactor);
                yield return new WaitForSecondsRealtime(1f);
                if (!DialogueBox.IsOpen || Time.timeScale != 0f) Debug.LogError("SMOKETEST: на время диалога мир не встал на паузу");
                yield return Shot("05b_phone");
                yield return SkipDialogue();
                if (!GameSession.Has(Story.PhoneFlag)) Debug.LogError("SMOKETEST: звонок не засчитан");
            }
            phoneMonster.SetActive(true);

            GameSession.Beans = 2;
            player.Caffeine.EatBeans();
            player.Caffeine.EatBeans();
            yield return new WaitForSeconds(1.5f);
            yield return Shot("06_cafe_caffeine");

            GameSession.Health = GameSession.MaxHealth;
            GameSession.Caffeine = 0f;
            GameSession.HasBasementKey = true;
            GameSession.Pages = GameSession.CafePages;
            LevelDirector.Instance.GoToScene(Scenes.Basement, "Spawn_Stairs", GameStage.Act2);
            yield return new WaitForSeconds(4f);
            Report("basement");
            ScanReach();
            yield return Shot("07_basement_dark");
            GameSession.Caffeine = 50f;
            yield return new WaitForSeconds(1.5f);
            yield return Shot("08_basement_caffeine");
            yield return Cameras("09_basement_cam", 7, 8, 9);

            GameSession.Collected.Add(Story.FireLabel);
            var furnace = FindAnyObjectByType<ArabicaFurnace>();
            if (furnace == null) Debug.LogError("SMOKETEST: в подвале нет котла");
            else
            {
                furnace.Interact(null);
                yield return new WaitForSeconds(5f);
                if (!GameSession.ArabicaBurned) Debug.LogError("SMOKETEST: арабика не сгорела");
                yield return Shot("09b_furnace");
            }

            GameSession.Health = GameSession.MaxHealth;
            GameSession.Caffeine = 0f;
            GameSession.Pages = GameSession.TotalPages;
            LevelDirector.Instance.GoToScene(Scenes.Cafe, "Spawn_FromBasement", GameStage.Finale);
            yield return new WaitForSeconds(4f);
            Report("cafe finale");
            yield return Shot("10_cafe_finale");

            yield return PlayEnding("11_ending_ashes", Ending.Ashes);

            GameSession.ArabicaBurned = false;
            GameSession.BeansEaten = GameSession.AddictionLevel;
            yield return Load(Scenes.Cafe);
            yield return PlayEnding("11_ending_new_regular", Ending.NewRegular);

            GameSession.BeansEaten = 0;
            yield return Load(Scenes.Cafe);
            yield return PlayEnding("11_ending_last_order", Ending.LastOrder);

            yield return DeathToMenu();

            foreach (Ending e in Enum.GetValues(typeof(Ending))) PlayerPrefs.DeleteKey("ending_" + (int)e);
            Debug.Log($"SMOKETEST RESULT: errors={errors} unreachable={unreachable}");
            Application.Quit(errors == 0 ? 0 : 1);
        }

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

        void ScanReach()
        {
            var start = LevelDirector.Instance.Player.transform.position;
            int mask = (1 << 0) | (1 << 7) | (1 << 8);
            int total = 0;
            foreach (var target in FindObjectsByType<Interactable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var col = target.GetComponentInChildren<Collider>();
                if (col == null || target is ServeTarget) continue;
                total++;
                Vector3 center = col.bounds.center;
                bool ok = false;
                var path = new NavMeshPath();
                NavMesh.SamplePosition(start, out NavMeshHit from, 2f, NavMesh.AllAreas);
                for (int a = 0; a < 24 && !ok; a++)
                for (float r = 0.8f; r <= 2f && !ok; r += 0.4f)
                {
                    var p = center + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * r;
                    p.y = 0f;
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.3f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    var eye = hit.position + Vector3.up * 1.63f;
                    var dir = center - eye;
                    if (dir.magnitude > 2.4f) continue;
                    if (!Physics.Raycast(eye, dir.normalized, out RaycastHit ray, 2.4f, mask, QueryTriggerInteraction.Collide)) continue;
                    if (ray.collider.GetComponentInParent<Interactable>() == target) ok = true;
                }
                if (!ok)
                {
                    unreachable++;
                    Debug.LogWarning($"SMOKETEST REACH FAIL {SceneManager.GetActiveScene().name}: {target.GetType().Name} {target.name} {center}");
                }
            }
            Debug.Log($"SMOKETEST REACH {SceneManager.GetActiveScene().name}: checked={total}");
        }

        IEnumerator PlayEnding(string shot, Ending expected)
        {
            if (Story.ChooseEnding() != expected) Debug.LogError($"SMOKETEST: ожидалась концовка {expected}, а выбрана {Story.ChooseEnding()}");
            GameSession.HasDrink = true;
            LevelDirector.Instance.Win();
            yield return new WaitForSecondsRealtime(4f);
            yield return Shot(shot + "_dialogue");
            yield return SkipDialogue();
            yield return new WaitForSeconds(0.5f);
            if (!EndScreen.IsShown) Debug.LogError($"SMOKETEST: после концовки {expected} нет финального экрана");
            Report("ending " + expected);
            yield return Shot(shot);
        }

        IEnumerator SkipDialogue()
        {
            for (int i = 0; i < 200 && DialogueBox.IsOpen; i++)
            {
                DialogueBox.Instance.Advance();
                yield return new WaitForSecondsRealtime(0.1f);
            }
            if (DialogueBox.IsOpen) Debug.LogError("SMOKETEST: диалог не закрылся");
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
