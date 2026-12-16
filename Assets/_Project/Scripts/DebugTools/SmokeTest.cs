using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastOrder
{
    public class SmokeTest : MonoBehaviour
    {
        int errors;
        int unreachable;
        int syllables;
        bool english;
        float luminance;
        string shotsDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-smoketest") < 0) return;
            Application.wantsToQuit += () =>
            {
                Debug.Log($"SMOKETEST quit requested t={Time.realtimeSinceStartup:0.0} " + Environment.StackTrace);
                return true;
            };
            var go = new GameObject("SmokeTest");
            DontDestroyOnLoad(go);
            go.AddComponent<SmokeTest>();
        }

        float nextTick;

        void Update()
        {
            if (Time.realtimeSinceStartup < nextTick) return;
            nextTick = Time.realtimeSinceStartup + 5f;
            Debug.Log($"SMOKETEST tick t={Time.realtimeSinceStartup:0} timeScale={Time.timeScale} scene={SceneManager.GetActiveScene().name} cine={EndingCinematic.IsPlaying} dialog={DialogueBox.IsOpen} end={EndScreen.IsShown}");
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

            Debug.Log("SMOKETEST start");
            english = Array.IndexOf(args, "-english") >= 0;
            if (english) GameSettings.UseLanguageForSession(1);
            Voices.Syllable += (speaker, length) => syllables++;
            GameSettings.Brightness = 0.5f;
            yield return new WaitForSeconds(1.5f);
            if (Array.IndexOf(args, "-animtest") >= 0)
            {
                yield return AnimTest();
                Debug.Log($"SMOKETEST RESULT: errors={errors} unreachable={unreachable}");
                Application.Quit(errors == 0 ? 0 : 1);
                yield break;
            }
            if (Array.IndexOf(args, "-endings") >= 0)
            {
                GameSession.NewGame();
                GameSession.Stage = GameStage.Finale;
                GameSession.Pages = GameSession.TotalPages;
                GameSession.ArabicaBurned = true;
                yield return Load(Scenes.Cafe);
                yield return Finish();
                yield break;
            }
            yield return Shot("01_menu");
            var menu = FindAnyObjectByType<MainMenu>();
            menu.ShowSettings();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("01b_menu_settings");
            menu.ShowCredits();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("01c_menu_credits");
            menu.ShowMain();
            GameSession.NewGame();
            yield return Load(Scenes.Cafe);
            Report("cafe prologue");
            yield return Shot("02_cafe_prologue");
            yield return Cameras("03_prologue_cam", 2, 3);
            yield return PauseSettings();

            ScanReach();
            var interactor = LevelDirector.Instance.Player.GetComponent<PlayerInteractor>();
            yield return SafeLook("03_safe_prologue");
            yield return new WaitForSeconds(4f);
            FindAnyObjectByType<DialogueTrigger>().Interact(interactor);
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("03b_dialogue");
            yield return SkipDialogue();
            if (!GameSession.Has(Story.TalkFlag)) Debug.LogError("SMOKETEST: разговор с гостем не засчитан");
            if (syllables == 0) Debug.LogError("SMOKETEST: в диалоге не прозвучал голос");

            var vera = Array.Find(FindObjectsByType<LoreNote>(FindObjectsSortMode.None), n => n.name.Contains("note_vera"));
            if (vera != null) vera.Interact(interactor);
            else Debug.LogError("SMOKETEST: нет записки Веры");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("03g2_vera_note");
            var longest = Story.Notes.OrderByDescending(n => n.text.Length).First();
            foreach (var n in Story.Notes.Select(n => n.text).Concat(Story.RecipePages).Concat(Story.ArabicaLabels))
            {
                Hud.Instance.ShowNote(n);
                if (!Hud.Instance.NoteFits) Debug.LogError($"SMOKETEST: текст не влезает в окно записки: {n.Substring(0, Mathf.Min(30, n.Length))}");
            }
            Hud.Instance.ShowNote($"<b>{longest.title}</b>\n\n{longest.text}");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("03g3_longest_note");
            Hud.Instance.HideNote();
            JournalUI.Instance.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("03h_journal");
            JournalUI.Instance.Close();
            if (GameSession.Journal.Count == 0) Debug.LogError("SMOKETEST: дневник пуст после записки");

            FindAnyObjectByType<CashRegister>().Interact(interactor);
            FindAnyObjectByType<LightSwitch>().Interact(interactor);
            yield return new WaitForSeconds(4.5f);
            if (GameSession.Stage != GameStage.Act1) Debug.LogError("SMOKETEST: превращение не запустилось");
            Report("cafe act1");
            yield return Shot("04_cafe_act1_dark");

            var player = LevelDirector.Instance.Player;
            NoiseSystem.Emit(player.transform.position, 100f, true, NoiseKind.Footsteps);
            yield return new WaitForSeconds(4f);
            Report("cafe after noise");
            yield return Cameras("05_act1_cam", 1, 2, 3, 4, 5, 6);
            yield return ChaseCheck();
            yield return SafeCheck(interactor);

            var phoneMonster = LevelDirector.Instance.Monster.gameObject;
            phoneMonster.SetActive(false);
            yield return new WaitForSeconds(15f);
            GameSession.Health = GameSession.MaxHealth;
            var phone = FindObjectsByType<Phone>(FindObjectsSortMode.None).First(p => p.name == "Phone");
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
            var stairs = FindAnyObjectByType<SceneExit>();
            stairs.Interact(LevelDirector.Instance.Player.GetComponent<PlayerInteractor>());
            yield return NightTwoCheck();
            Report("cafe finale");
            yield return Shot("10_cafe_finale");
            yield return ContinueCheck();

            yield return Finish();
        }

        static float FootY(GameObject go)
        {
            float min = float.MaxValue;
            var baked = new Mesh();
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.BakeMesh(baked, true);
                var m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                foreach (var v in baked.vertices) min = Mathf.Min(min, m.MultiplyPoint3x4(v).y);
            }
            Destroy(baked);
            return min;
        }

        IEnumerator AnimTest()
        {
            GameSession.NewGame();
            GameSession.Stage = GameStage.Prologue;
            yield return Load(Scenes.Cafe);
            var guest = FindAnyObjectByType<GuestActor>();
            if (guest != null)
            {
                var a = guest.GetComponentInChildren<Animator>();
                Debug.Log($"SMOKETEST ANIM guest root={guest.transform.position} foot={FootY(guest.gameObject):0.00} state={(a.GetCurrentAnimatorClipInfo(0).Length > 0 ? a.GetCurrentAnimatorClipInfo(0)[0].clip.name : "none")}");
            }

            GameSession.Stage = GameStage.Finale;
            yield return Load(Scenes.Cafe);
            var director = LevelDirector.Instance;
            var monster = director.Monster;
            for (int i = 0; i < 4; i++)
            {
                var ma = monster.GetComponentInChildren<Animator>();
                var clip = ma.GetCurrentAnimatorClipInfo(0);
                Debug.Log($"SMOKETEST ANIM monster pos={monster.transform.position} foot={FootY(monster.gameObject):0.00} speed={ma.GetFloat("Speed"):0.00} clips={clip.Length} {(clip.Length > 0 ? clip[0].clip.name : "")}");
                yield return new WaitForSeconds(1f);
            }

            var cine = FindAnyObjectByType<EndingCinematic>();
            var cam = cine.GetComponentInChildren<Camera>(true);
            director.Player.gameObject.SetActive(false);
            cam.enabled = true;
            cam.cullingMask = ~0;
            var lightGo = new GameObject("TestLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 10f;
            light.intensity = 8f;
            lightGo.transform.position = new Vector3(7f, 2.5f, 2.5f);
            var spot = new Vector3(7f, 0f, 4.2f);
            cam.transform.position = new Vector3(7f, 1.0f, 1.4f);
            cam.transform.rotation = Quaternion.LookRotation(spot + Vector3.up * 0.9f - cam.transform.position);
            cam.fieldOfView = 50f;

            monster.gameObject.SetActive(false);
            foreach (var a in cine.GetComponentsInChildren<Animator>(true))
            {
                float lift = a.transform.localPosition.y;
                foreach (var state in new[] { "Idle", "Walk", "SitDown", "StandUp" })
                {
                    a.gameObject.SetActive(true);
                    a.transform.SetPositionAndRotation(spot + Vector3.up * lift, Quaternion.Euler(0f, 90f, 0f));
                    a.Play(state, 0, 0f);
                    yield return new WaitForSecondsRealtime(state == "Walk" || state == "Idle" ? 0.6f : 1.6f);
                    var info = a.GetCurrentAnimatorClipInfo(0);
                    var hips = a.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Hips");
                    Debug.Log($"SMOKETEST ANIM {a.transform.parent.name} {state} foot={FootY(a.gameObject) - spot.y:0.00} hips={(hips != null ? hips.position.y : -1f):0.00} clips={info.Length} {(info.Length > 0 ? info[0].clip.name : "")} enabled={a.isActiveAndEnabled} mode={a.updateMode}");
                    yield return Shot($"anim_{a.transform.parent.name}_{state}");
                    a.gameObject.SetActive(false);
                }
                a.gameObject.SetActive(true);
                a.transform.SetPositionAndRotation(spot + Vector3.up * lift, Quaternion.Euler(0f, 180f, 0f));
                a.Play("Idle", 0, 0f);
                var camPos = cam.transform.position;
                var camRot = cam.transform.rotation;
                yield return FaceCheck(a, a.transform.parent.name, cam);
                cam.transform.SetPositionAndRotation(camPos, camRot);
                cam.fieldOfView = 50f;
                a.gameObject.SetActive(false);
            }

            monster.gameObject.SetActive(true);
            SetLayer(monster.gameObject, 0);
            monster.WarpTo(spot);
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForSeconds(1f);
                cam.transform.rotation = Quaternion.LookRotation(monster.transform.position + Vector3.up * 1f - cam.transform.position);
                float spread = ArmSpread(monster);
                Debug.Log($"SMOKETEST ANIM monster2 pos={monster.transform.position} foot={FootY(monster.gameObject):0.00} armSpread={spread:0.00}");
                if (spread > 0.3f) Debug.LogError($"SMOKETEST: руки монстра растопырены ({spread:0.00})");
                yield return Shot("anim_monster_" + i);
            }
        }

        static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        IEnumerator Finish()
        {
            yield return PlayEnding("11_ending_ashes", Ending.Ashes);
            if (GameSession.HasSave) Debug.LogError("SMOKETEST: после концовки сохранение не удалилось");

            GameSession.ArabicaBurned = false;
            GameSession.BeansEaten = GameSession.AddictionLevel;
            yield return Load(Scenes.Cafe);
            yield return PlayEnding("11_ending_new_regular", Ending.NewRegular);

            GameSession.BeansEaten = 0;
            yield return Load(Scenes.Cafe);
            yield return PlayEnding("11_ending_last_order", Ending.LastOrder);

            yield return DeathToMenu();

            foreach (Ending e in Enum.GetValues(typeof(Ending))) PlayerPrefs.DeleteKey("ending_" + (int)e);
            GameSession.DeleteSave();
            Debug.Log($"SMOKETEST RESULT: errors={errors} unreachable={unreachable}");
            Application.Quit(errors == 0 ? 0 : 1);
        }

        IEnumerator ChaseCheck()
        {
            var player = LevelDirector.Instance.Player;
            var monster = LevelDirector.Instance.Monster;
            var music = MusicDirector.Instance;
            if (music == null) { Debug.LogError("SMOKETEST: нет MusicDirector"); yield break; }
            GameSession.Health = GameSession.MaxHealth;
            var p = player.transform.position;
            var away = p + player.transform.forward * 5f;
            if (!NavMesh.SamplePosition(away, out NavMeshHit hit, 3f, NavMesh.AllAreas)) NavMesh.SamplePosition(p, out hit, 8f, NavMesh.AllAreas);
            monster.WarpTo(hit.position);
            yield return null;
            NoiseSystem.Emit(p, 30f, true, NoiseKind.Footsteps);
            yield return null;
            bool chasing = monster.Chasing;
            float peak = 0f;
            float stutterMin = 1f;
            var mutation = monster.GetComponent<MonsterMutation>();
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                peak = Mathf.Max(peak, music.ChaseLevel);
                if (mutation != null) stutterMin = Mathf.Min(stutterMin, mutation.Stutter);
                chasing |= monster.Chasing;
                yield return null;
            }
            Debug.Log($"SMOKETEST [chase] chasing={chasing} chaseLevel={peak:0.00} state={monster.CurrentState} stutterMin={stutterMin:0.00} hp={GameSession.Health}");
            if (!chasing) Debug.LogError("SMOKETEST: монстр не погнался за игроком на шум рядом");
            if (peak < 0.3f) Debug.LogError($"SMOKETEST: музыка погони не включилась ({peak:0.00})");
            monster.WarpTo(p + new Vector3(30f, 0f, 30f));
            GameSession.Health = GameSession.MaxHealth;
            yield return new WaitForSeconds(0.5f);
        }

        IEnumerator SafeLook(string shot)
        {
            var safe = FindAnyObjectByType<CodeSafe>();
            if (safe == null) yield break;
            var player = LevelDirector.Instance.Player;
            var pos = player.transform.position;
            var rot = player.transform.rotation;
            float brightness = GameSettings.Brightness;
            GameSettings.Brightness = 1f;
            Vector3 front = safe.transform.position + new Vector3(-1.2f, 0f, -0.5f);
            player.Teleport(new Vector3(front.x, pos.y, front.z), Quaternion.identity);
            player.SetLook(68f, 22f);
            yield return new WaitForSeconds(0.6f);
            yield return Shot(shot);
            GameSettings.Brightness = brightness;
            player.Teleport(pos, rot);
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator SafeCheck(PlayerInteractor interactor)
        {
            var safe = FindAnyObjectByType<CodeSafe>();
            if (safe == null) { Debug.LogError("SMOKETEST: в зале нет сейфа"); yield break; }
            var monster = LevelDirector.Instance.Monster.gameObject;
            monster.SetActive(false);
            var player = LevelDirector.Instance.Player;
            Vector3 front = safe.transform.position + Vector3.left * 1.3f;
            player.Teleport(new Vector3(front.x, player.transform.position.y, front.z), Quaternion.LookRotation(Vector3.right));
            player.SetLook(90f, 25f);
            var lamp = new GameObject("TestSafeLight").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 6f;
            lamp.intensity = 12f;
            lamp.transform.position = safe.transform.position + new Vector3(-1f, 1.9f, 0.6f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("05c_safe_closed");
            if (GameSession.HasBasementKey) Debug.LogError("SMOKETEST: ключ есть до открытия сейфа");

            safe.Interact(interactor);
            yield return new WaitForSecondsRealtime(0.5f);
            if (!KeypadUI.IsOpen) { Debug.LogError("SMOKETEST: кодовая панель не открылась"); monster.SetActive(true); yield break; }
            if (!player.IsLocked) Debug.LogError("SMOKETEST: игрок ходит во время ввода кода");
            foreach (int d in new[] { 1, 2, 3, 4 }) KeypadUI.Instance.Press(d);
            yield return Shot("05d_keypad");
            KeypadUI.Instance.Submit();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("05e_keypad_wrong");
            yield return new WaitForSecondsRealtime(1f);
            if (safe.IsOpen || safe.Failures != 1) Debug.LogError($"SMOKETEST: неверный код открыл сейф или не засчитан (open={safe.IsOpen} fails={safe.Failures})");

            foreach (int d in new[] { 2, 3, 4, 0 }) KeypadUI.Instance.Press(d);
            KeypadUI.Instance.Submit();
            yield return new WaitForSecondsRealtime(2f);
            if (!safe.IsOpen) Debug.LogError("SMOKETEST: код 2340 не открыл сейф");
            if (KeypadUI.IsOpen) Debug.LogError("SMOKETEST: панель не закрылась после верного кода");
            if (player.IsLocked) Debug.LogError("SMOKETEST: игрок остался заблокирован после сейфа");
            float bright = GameSettings.Brightness;
            GameSettings.Brightness = 1f;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("05f_safe_open");
            GameSettings.Brightness = bright;
            Destroy(lamp.gameObject);

            var key = FindObjectsByType<PickupItem>(FindObjectsInactive.Exclude).FirstOrDefault(i => i.name.Contains("cafe_key"));
            if (key == null) Debug.LogError("SMOKETEST: в открытом сейфе нет ключа");
            else
            {
                var ray = new Ray(player.CameraPivot.position, (key.GetComponent<Collider>().bounds.center - player.CameraPivot.position).normalized);
                bool visible = Physics.Raycast(ray, out RaycastHit hit, 3f, (1 << 0) | (1 << 7) | (1 << 8), QueryTriggerInteraction.Collide)
                               && hit.collider.GetComponentInParent<PickupItem>() == key;
                if (!visible) Debug.LogError($"SMOKETEST: ключ в сейфе нельзя навести взглядом (попали в {(hit.collider != null ? hit.collider.name : "ничего")})");
                key.Interact(interactor);
                yield return null;
                if (!GameSession.HasBasementKey) Debug.LogError("SMOKETEST: ключ из сейфа не взялся");
            }
            Debug.Log($"SMOKETEST [safe] open={safe.IsOpen} fails={safe.Failures} key={GameSession.HasBasementKey} objective={LevelDirector.Instance.CurrentObjective().Replace('\n', ' ')}");
            monster.SetActive(true);
        }

        IEnumerator NightTwoCheck()
        {
            float waited = 0f;
            while ((LevelDirector.Instance == null || LevelDirector.Instance.IsBasement || !IntroScreen.IsPlaying) && waited < 10f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (SceneManager.GetActiveScene().name != Scenes.Cafe || GameSession.Stage != GameStage.Night2)
            {
                Debug.LogError($"SMOKETEST: лестница из подвала не привела во вторую ночь ({SceneManager.GetActiveScene().name} {GameSession.Stage})");
                yield break;
            }
            if (!IntroScreen.IsPlaying) Debug.LogError("SMOKETEST: перед второй ночью не показалась заставка");
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("10a_night2_intro");
            var director = LevelDirector.Instance;
            var player = director.Player;
            if (!player.IsLocked) Debug.LogError("SMOKETEST: во время заставки игрок может ходить");
            FindAnyObjectByType<IntroScreen>()?.Skip();
            waited = 0f;
            while (IntroScreen.IsPlaying && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSeconds(0.5f);
            if (IntroScreen.IsPlaying || player.IsLocked) Debug.LogError("SMOKETEST: заставка второй ночи не закрылась");
            if (!GameSession.Has(NightTwo.IntroFlag)) Debug.LogError("SMOKETEST: заставка второй ночи не отмечена");
            if (Vector3.Distance(player.transform.position, new Vector3(-3f, player.transform.position.y, 1.3f)) > 1f)
                Debug.LogError($"SMOKETEST: во второй ночи игрок не у входа: {player.transform.position}");
            var monster = director.Monster;
            if (monster == null || !monster.gameObject.activeSelf || monster.HearingScale <= 1f)
                Debug.LogError("SMOKETEST: во второй ночи монстр не активен или не стал чутче");
            Report("cafe night2");
            ScanReach();
            yield return Shot("10c_night2");

            var interactor = player.GetComponent<PlayerInteractor>();
            var traps = FindObjectsByType<NoiseTrap>(FindObjectsSortMode.None);
            if (traps.Length < 5) Debug.LogError($"SMOKETEST: мало осколков во второй ночи: {traps.Length}");
            float heard = 0f;
            Action<NoiseEvent> listen = e => { if (e.FromPlayer) heard = Mathf.Max(heard, e.Radius); };
            NoiseSystem.OnNoise += listen;
            int before = NoiseTrap.Triggered;
            if (traps.Length > 0) traps[0].SendMessage("OnTriggerEnter", player.GetComponent<Collider>());
            NoiseSystem.OnNoise -= listen;
            if (NoiseTrap.Triggered != before + 1 || heard < 8f) Debug.LogError($"SMOKETEST: осколки не шумят (triggered={NoiseTrap.Triggered - before} radius={heard:0.0})");

            monster.gameObject.SetActive(false);
            GameSession.Health = GameSession.MaxHealth;
            var fuseBox = FindAnyObjectByType<LightSwitch>();
            if (!fuseBox.CanInteract(interactor) || !fuseBox.GetPrompt(interactor).Contains("0/3"))
                Debug.LogError($"SMOKETEST: щиток во второй ночи не ждёт предохранители: {fuseBox.GetPrompt(interactor)}");
            fuseBox.Interact(interactor);
            if (NightTwo.PowerOn) Debug.LogError("SMOKETEST: свет включился без предохранителей");
            var fuses = FindObjectsByType<PickupItem>(FindObjectsSortMode.None).Where(p => p.name.StartsWith("Fuse_")).ToArray();
            if (fuses.Length != NightTwo.TotalFuses) Debug.LogError($"SMOKETEST: предохранителей в зале {fuses.Length}, нужно {NightTwo.TotalFuses}");
            foreach (var f in fuses) f.Interact(interactor);
            yield return null;
            if (GameSession.Fuses != NightTwo.TotalFuses) Debug.LogError($"SMOKETEST: предохранители не посчитались: {GameSession.Fuses}");

            var stove = FindAnyObjectByType<Stove>();
            GameSession.Collected.Add(NightTwo.Sugar);
            if (!stove.GetPrompt(interactor).Contains("электричества")) Debug.LogError("SMOKETEST: плита работает без света");
            GameSession.Collected.Remove(NightTwo.Sugar);

            fuseBox.Interact(interactor);
            yield return new WaitForSeconds(2f);
            if (!NightTwo.PowerOn || !director.PowerApplied) Debug.LogError("SMOKETEST: свет не вернулся после предохранителей");
            yield return Shot("10d_night2_power");

            var phone = FindObjectsByType<Phone>(FindObjectsSortMode.None).FirstOrDefault(p => p.name == "WallPhone");
            if (phone == null) Debug.LogError("SMOKETEST: нет настенного телефона");
            else
            {
                waited = 0f;
                while (!phone.CanInteract(interactor) && waited < 45f) { waited += Time.deltaTime; yield return null; }
                if (!phone.CanInteract(interactor)) Debug.LogError("SMOKETEST: настенный телефон не зазвонил");
                else
                {
                    int syllablesBefore = syllables;
                    phone.Interact(interactor);
                    yield return new WaitForSecondsRealtime(2f);
                    yield return Shot("10e_supplier_call");
                    if (syllables <= syllablesBefore) Debug.LogError("SMOKETEST: у поставщика нет голоса");
                    yield return SkipDialogue();
                    if (!GameSession.Has(NightTwo.CallFlag)) Debug.LogError("SMOKETEST: звонок поставщика не засчитан");
                }
            }

            int journal = GameSession.Journal.Count;
            foreach (var note in FindObjectsByType<LoreNote>(FindObjectsSortMode.None).Where(n => n.name.Contains("note_vera_letter") || n.name.Contains("note_lida") || n.name.Contains("note_delivery")))
            {
                if (!note.CanInteract(interactor)) Debug.LogError($"SMOKETEST: записка {note.name} недоступна во второй ночи");
                note.Interact(interactor);
            }
            Hud.Instance.HideNote();
            if (GameSession.Journal.Count != journal + 3) Debug.LogError($"SMOKETEST: записки второй ночи не попали в дневник ({GameSession.Journal.Count - journal})");

            FindAnyObjectByType<IngredientSource>().Interact(interactor);
            foreach (var item in FindObjectsByType<PickupItem>(FindObjectsSortMode.None).Where(p => p.name.StartsWith("Ingredient_")).ToArray())
                item.Interact(interactor);
            yield return null;
            if (!GameSession.Has(NightTwo.Milk) || !GameSession.Has(NightTwo.Salt) || !GameSession.Has(NightTwo.Sugar))
                Debug.LogError($"SMOKETEST: не все ингредиенты собраны: {NightTwo.Objective().Replace('\n', ' ')}");
            if (GameSession.Stage != GameStage.Night2) Debug.LogError("SMOKETEST: вторая ночь закончилась раньше сиропа");

            var cookPos = stove.transform.position + new Vector3(0f, 0f, -1.3f);
            player.Teleport(new Vector3(cookPos.x, player.transform.position.y, cookPos.z), Quaternion.identity);
            player.SetLook(0f, 35f);
            stove.Interact(interactor);
            float bright = GameSettings.Brightness;
            GameSettings.Brightness = 1f;
            yield return new WaitForSeconds(2f);
            if (!stove.Cooking) Debug.LogError("SMOKETEST: плита не начала варить");
            yield return Shot("10f_stove");
            GameSettings.Brightness = bright;
            yield return new WaitForSeconds(5f);
            Debug.Log($"SMOKETEST [night2] stage={GameSession.Stage} fuses={GameSession.Fuses} power={NightTwo.PowerOn} syrup={GameSession.Has(NightTwo.Syrup)} traps={traps.Length} noise={heard:0.0} syllables={syllables} hearing={monster.HearingScale:0.00}");
            if (!GameSession.Has(NightTwo.Syrup)) Debug.LogError("SMOKETEST: сироп не сварился");
            if (GameSession.Stage != GameStage.Finale) Debug.LogError("SMOKETEST: после второй ночи не начался финал");
            var machine = FindAnyObjectByType<CoffeeMachine>();
            if (!machine.GetPrompt(interactor).StartsWith("Сварить")) Debug.LogError($"SMOKETEST: кофемашина не готова к финалу: {machine.GetPrompt(interactor)}");
            monster.gameObject.SetActive(true);
            GameSession.Health = GameSession.MaxHealth;
            yield return new WaitForSeconds(1f);
        }

        IEnumerator ContinueCheck()
        {
            if (!GameSession.HasSave) { Debug.LogError("SMOKETEST: нет сохранения после загрузки сцены"); yield break; }
            var stage = GameSession.Stage;
            int pages = GameSession.Pages;
            yield return Load(Scenes.MainMenu);
            var menu = FindAnyObjectByType<MainMenu>();
            var button = GameObject.Find("MenuUI/MainPanel/Continue");
            if (button == null || !button.activeInHierarchy) Debug.LogError("SMOKETEST: в меню нет кнопки «Продолжить смену»");
            yield return Shot("10b_menu_continue");
            GameSession.NewGame();
            menu.ContinueGame();
            yield return new WaitForSeconds(3f);
            string scene = SceneManager.GetActiveScene().name;
            Debug.Log($"SMOKETEST [continue] scene={scene} stage={GameSession.Stage} pages={GameSession.Pages}");
            if (scene != Scenes.Cafe || GameSession.Stage != stage || GameSession.Pages != pages)
                Debug.LogError($"SMOKETEST: «Продолжить» загрузило не то: {scene} {GameSession.Stage} {GameSession.Pages}");
            Report("continue");
        }

        IEnumerator FaceCheck(Animator actor, string name, Camera cam)
        {
            var face = actor.GetComponent<FaceRig>();
            if (face == null) { Debug.LogError($"SMOKETEST: у {name} нет FaceRig"); yield break; }
            var head = actor.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
            var eye = actor.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Eye.L");
            if (head == null || eye == null) { Debug.LogError($"SMOKETEST: у {name} нет головы или глаз"); yield break; }
            Vector3 front = actor.transform.forward;
            cam.transform.position = eye.position + front * 0.55f + Vector3.up * 0.02f - actor.transform.right * 0.03f;
            cam.transform.rotation = Quaternion.LookRotation(eye.position - actor.transform.right * 0.03f - cam.transform.position);
            cam.fieldOfView = 30f;
            yield return new WaitForSecondsRealtime(0.6f);
            Vector3 look = eye.forward;
            Vector3 toCam = (cam.transform.position - eye.position).normalized;
            float gaze = Vector3.Angle(look, toCam);
            yield return Shot($"face_{name}_open");
            face.Blink();
            yield return new WaitForSecondsRealtime(0.7f);
            float closed = 0f;
            face.Blink();
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                if (face.Closed > closed) closed = face.Closed;
                if (face.Closed > 0.9f) break;
                yield return null;
            }
            yield return Shot($"face_{name}_blink");
            int blinks = 0;
            bool wasClosed = false;
            for (float t = 0f; t < 7f; t += Time.unscaledDeltaTime)
            {
                bool c = face.Closed > 0.8f;
                if (c && !wasClosed) blinks++;
                wasClosed = c;
                yield return null;
            }
            Debug.Log($"SMOKETEST FACE {name} fps={1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f):0} gaze={gaze:0.0} target={face.HasTarget} closed={closed:0.00} blinks7s={blinks} lids={face.LidCount}");
            if (face.LidCount > 0 && closed < 0.9f) Debug.LogError($"SMOKETEST: {name} не моргает");
            if (face.LidCount > 0 && blinks < 1) Debug.LogError($"SMOKETEST: {name} не моргает сам");
            if (face.LidCount > 0 && gaze > 12f) Debug.LogError($"SMOKETEST: {name} не смотрит в камеру ({gaze:0.0}°)");
            if (!face.CanTalk) yield break;
            float mouth = 0f;
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                if (t < 0.45f && Time.frameCount % 6 == 0) face.Say(5f);
                mouth = Mathf.Max(mouth, face.Mouth);
                yield return null;
            }
            face.Say(5f);
            yield return new WaitForSecondsRealtime(0.08f);
            yield return Shot($"face_{name}_talk");
            Debug.Log($"SMOKETEST MOUTH {name} peak={mouth:0.00}");
            if (mouth < 0.3f) Debug.LogError($"SMOKETEST: у {name} не двигается рот");
        }

        static float ArmSpread(MonsterAI monster)
        {
            float worst = 0f;
            foreach (var side in new[] { ".L", ".R" })
            {
                var all = monster.GetComponentsInChildren<Transform>();
                var ua = all.FirstOrDefault(t => t.name == "UpperArm" + side);
                var la = all.FirstOrDefault(t => t.name == "LowerArm" + side);
                if (ua == null || la == null) continue;
                var d = monster.transform.InverseTransformDirection((la.position - ua.position).normalized);
                float sign = Mathf.Sign(monster.transform.InverseTransformPoint(ua.position).x);
                worst = Mathf.Max(worst, d.x * sign);
            }
            return worst;
        }

        IEnumerator PauseSettings()
        {
            var pause = FindAnyObjectByType<PauseMenu>();
            float volume = GameSettings.MasterVolume;
            float brightness = GameSettings.Brightness;

            pause.Pause();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03c_pause");
            pause.ShowControls();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03d_controls");
            pause.ShowSettings();
            yield return new WaitForSecondsRealtime(0.7f);

            var sliders = pause.GetComponentsInChildren<Slider>();
            if (sliders.Length != 6) { Debug.LogError($"SMOKETEST: в настройках {sliders.Length} ползунков вместо 6"); yield break; }

            foreach (var slider in sliders)
            {
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null, slider.handleRect.position)
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(slider.transform))
                    Debug.LogError($"SMOKETEST: ползунок {slider.transform.parent.name} перекрыт");
            }

            sliders[0].value = 0.3f;
            if (!Mathf.Approximately(AudioListener.volume, 0.3f)) Debug.LogError("SMOKETEST: ползунок громкости не сработал");

            sliders[1].value = 0f;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03e_brightness_0");
            yield return MeasureLuminance();
            float dark = luminance;
            sliders[1].value = 0.5f;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03f_brightness_50");
            sliders[1].value = 1f;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03g_brightness_100");
            yield return MeasureLuminance();
            Debug.Log($"SMOKETEST [brightness] 0%={dark:F3} 100%={luminance:F3}");
            if (luminance <= dark * 1.2f) Debug.LogError("SMOKETEST: ползунок яркости не меняет картинку");

            int quality = GameSettings.Quality;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            sliders[3].value = 0f;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03i_quality_low");
            if (GameSettings.Quality != 0 || urp == null || (!GameSettings.RetroFilter && !Mathf.Approximately(urp.renderScale, GameSettings.RenderScaleFor(0))) || urp.shadowDistance > 10.01f)
                Debug.LogError($"SMOKETEST: «Графика: низкое» не применилась (scale={urp?.renderScale} shadows={urp?.shadowDistance})");
            Debug.Log($"SMOKETEST [quality] low scale={urp?.renderScale} shadows={urp?.shadowDistance} ssao={GameSettings.SsaoEnabled}");
            sliders[3].value = 2f;
            yield return new WaitForSecondsRealtime(0.3f);
            if (GameSettings.Quality != 2 || !GameSettings.SsaoEnabled || urp.shadowDistance < 20f)
                Debug.LogError($"SMOKETEST: «Графика: высокое» не вернулась (scale={urp.renderScale} shadows={urp.shadowDistance} ssao={GameSettings.SsaoEnabled})");
            sliders[3].value = quality;

            int difficulty = GameSettings.Difficulty;
            sliders[4].value = 2f;
            if (GameSettings.Difficulty != 2 || GameSettings.DamageScale <= 1f) Debug.LogError("SMOKETEST: ползунок сложности не сработал");
            sliders[4].value = difficulty;

            int language = GameSettings.Language;
            if (!english) sliders[5].value = 1 - language;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03h_settings_other_language");
            if (!english && GameSettings.Language != 1 - language) Debug.LogError("SMOKETEST: ползунок языка не сработал");
            if (!english) sliders[5].value = language;
            yield return new WaitForSecondsRealtime(0.3f);

            sliders[0].value = volume;
            sliders[1].value = brightness;
            pause.ShowMain();
            pause.Resume();
            yield return new WaitForSecondsRealtime(0.7f);
            if (PauseMenu.IsPaused || Time.timeScale != 1f) Debug.LogError("SMOKETEST: игра не вышла из паузы");
        }

        IEnumerator MeasureLuminance()
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            float sum = 0f;
            var pixels = tex.GetPixels32();
            foreach (var p in pixels) sum += (p.r + p.g + p.b) / 765f;
            Destroy(tex);
            luminance = sum / pixels.Length;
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
            yield return new WaitForSecondsRealtime(6f);
            if (!EndingCinematic.IsPlaying) Debug.LogError($"SMOKETEST: заставка концовки {expected} не запустилась");
            yield return Shot(shot + "_cine1");
            float waited = 0f;
            while (!DialogueBox.IsOpen && waited < 30f) { waited += Time.unscaledDeltaTime; yield return null; }
            if (!DialogueBox.IsOpen) Debug.LogError($"SMOKETEST: в заставке {expected} не открылся диалог");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot(shot + "_dialogue");
            yield return SkipDialogue();
            for (int i = 2; i <= 4; i++)
            {
                yield return new WaitForSecondsRealtime(3.5f);
                if (EndScreen.IsShown) break;
                yield return Shot(shot + "_cine" + i);
            }
            waited = 0f;
            while (!EndScreen.IsShown && waited < 60f) { waited += Time.unscaledDeltaTime; yield return null; }
            if (!EndScreen.IsShown) Debug.LogError($"SMOKETEST: после концовки {expected} нет финального экрана");
            yield return new WaitForSecondsRealtime(1.5f);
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
            if (Loc.English) yield return ReportCyrillic(name);
            if (shotsDir == null) yield break;
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(shotsDir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        readonly HashSet<string> cyrillic = new HashSet<string>();

        IEnumerator ReportCyrillic(string step)
        {
            yield return new WaitForSecondsRealtime(0.3f);
            foreach (var t in FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.isActiveAndEnabled && Loc.HasCyrillic(t.text) && cyrillic.Add(t.text))
                    Debug.LogWarning($"SMOKETEST cyrillic [{step}] {t.name}: {t.text.Replace("\n", " | ")}");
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
            foreach (var a in FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (a.runtimeAnimatorController != null && a.isActiveAndEnabled && a.GetCurrentAnimatorClipInfoCount(0) == 0)
                    Debug.LogError($"SMOKETEST: аниматор {a.transform.parent?.name}/{a.name} не играет ни одного клипа");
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
