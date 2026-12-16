using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastOrder
{
    public class LevelDirector : MonoBehaviour
    {
        public static LevelDirector Instance { get; private set; }

        [SerializeField] bool isBasement;
        [SerializeField] PlayerController player;
        [SerializeField] MonsterAI monster;

        [Header("Точки появления игрока (имя объекта = id точки)")]
        [SerializeField] Transform[] spawnPoints;

        [Header("Только для зала")]
        [SerializeField] GameObject regularGuest;
        [SerializeField] GuestActor guestActor;
        [SerializeField] Transform monsterStartAct1;
        [SerializeField] Transform monsterStartFinale;
        [SerializeField] Transform monsterStartNight2;
        [SerializeField] IntroScreen interlude;
        [SerializeField, Range(0.1f, 1f)] float brownout = 0.4f;
        [SerializeField] Light[] mainLights;
        [SerializeField] Light[] emergencyLights;

        [Header("Окружение (ambient)")]
        [SerializeField] Color ambientLit = new Color(0.25f, 0.22f, 0.2f);
        [SerializeField] Color ambientDark = new Color(0.05f, 0.06f, 0.08f);
        [SerializeField] Color ambientBasement = new Color(0.02f, 0.02f, 0.028f);

        public PlayerController Player => player;
        public MonsterAI Monster => monster;
        public bool IsBasement => isBasement;
        public Color BaseAmbient { get; private set; }
        public bool GameOver { get; private set; }

        void Awake()
        {
            Instance = this;
            if (!GameSession.IsStarted) GameSession.NewGame();
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Start()
        {
            PlacePlayerAtSpawn();
            ApplyStage();
            if (GameSession.Stage == GameStage.Night2 && !GameSession.Has(NightTwo.IntroFlag) && interlude != null)
            {
                StartCoroutine(NightTwoIntro());
                return;
            }
            ShowChapter();
            GameSession.SaveCheckpoint();
            ShowIntroHint();
        }

        IEnumerator NightTwoIntro()
        {
            player?.AddLock(this);
            bool done = false;
            interlude.Play(Story.NightTwoIntro, () => done = true);
            while (!done) yield return null;
            GameSession.Collected.Add(NightTwo.IntroFlag);
            player?.RemoveLock(this);
            Sfx.PlayAt(AudioLibrary.DoorLocked, player != null ? player.transform.position : transform.position, 1f);
            ShowChapter();
            GameSession.SaveCheckpoint();
            ShowIntroHint();
        }

        void ShowChapter()
        {
            string flag = "chapter_" + GameSession.Stage;
            if (GameSession.Has(flag)) return;
            GameSession.Collected.Add(flag);
            var title = Story.ChapterTitle(GameSession.Stage);
            ChapterCard.Instance?.Show(title[0], title[1]);
        }

        void ShowIntroHint()
        {
            var hud = Hud.Instance;
            if (hud == null) return;
            if (isBasement)
                hud.ShowMessage("Подвал. Без кофеина почти ничего не видно.\nЗёрна обостряют зрение, но сердце стучит громче.", 6f);
            else if (GameSession.Stage == GameStage.Prologue)
                hud.ShowMessage(Controls.UsingGamepad
                    ? "Смена закончилась. Пора закрываться.\nЛевый стик — ходить · LB — бег · R3 — присесть · A — действие\nY — съесть зёрна · View — камеры · ↑ — дневник · Start — пауза"
                    : "Смена закончилась. Пора закрываться.\nWASD — ходить · Shift — бег · C — присесть · E — действие\nQ — съесть зёрна · Tab — камеры · J — дневник · Esc — пауза", 12f);
            else if (GameSession.Stage == GameStage.Night2)
                hud.ShowMessage("Света нет. Свари рецепт до конца — нужны молоко, соль и жжёный сахар.\nНа полу осколки: по ним — только пригнувшись (C).", 7f);
            else if (GameSession.Stage == GameStage.Finale)
                hud.ShowMessage("Рецепт собран. Кофемашина — на баре. Варка громкая.\nКофемолка уведёт его в сторону.", 6f);
        }

        void Update()
        {
            if (!GameOver) GameSession.ClockSeconds += Time.deltaTime;

            bool needCursor = IntroScreen.IsPlaying || PauseMenu.IsPaused || SecurityTablet.IsOpen || EndScreen.IsShown || KeypadUI.IsOpen;
            Cursor.lockState = needCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = needCursor;
        }

        void PlacePlayerAtSpawn()
        {
            if (player == null || spawnPoints == null || spawnPoints.Length == 0) return;
            Transform spawn = spawnPoints[0];
            foreach (var s in spawnPoints)
                if (s != null && s.name == GameSession.SpawnPoint) spawn = s;
            player.Teleport(spawn.position, spawn.rotation);
        }

        void ApplyStage()
        {
            if (isBasement)
            {
                BaseAmbient = ambientBasement;
            }
            else
            {
                SetLights(!GameSession.LightsOff);
                BaseAmbient = GameSession.LightsOff ? ambientDark : ambientLit;
                if (regularGuest != null) regularGuest.SetActive(GameSession.Stage == GameStage.Prologue);
                if (GameSession.Stage >= GameStage.Night2 && NightTwo.PowerOn) ApplyPower();
            }

            if (monster != null)
            {
                bool active = GameSession.Stage != GameStage.Prologue;
                monster.gameObject.SetActive(active);
                Transform start = isBasement ? null
                    : GameSession.Stage == GameStage.Finale ? monsterStartFinale
                    : GameSession.Stage == GameStage.Night2 ? monsterStartNight2
                    : monsterStartAct1;
                if (active) monster.WarpTo(start != null ? start.position : monster.transform.position);
                if (active && GameSession.Stage >= GameStage.Night2) monster.Harden(1.2f, 1.12f, 0.6f);
            }
            Ambient.Apply(BaseAmbient);
        }

        void SetLights(bool mainOn)
        {
            foreach (var l in mainLights) if (l != null) l.enabled = mainOn;
            foreach (var l in emergencyLights) if (l != null) l.enabled = !mainOn;
        }

        public void OnPrologueStep()
        {
            if (GameSession.Stage != GameStage.Prologue) return;
            if (GameSession.RegisterClosed && GameSession.LightsOff && GameSession.Has(Story.TalkFlag))
                StartCoroutine(TransformationSequence());
        }

        public void OnStoryFlag(string flag)
        {
            if (flag == Story.TalkFlag) OnPrologueStep();
        }

        IEnumerator TransformationSequence()
        {
            player?.AddLock(this);
            if (guestActor != null && regularGuest != null && regularGuest.activeInHierarchy)
            {
                SetLights(true);
                Hud.Instance?.ShowMessage("Гость медленно поднимается из-за столика...", 2.5f);
                yield return guestActor.StandUp();
            }
            player?.RemoveLock(this);
            for (int i = 0; i < 8; i++)
            {
                SetLights(i % 2 == 1);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.2f));
            }
            SetLights(false);
            BaseAmbient = ambientDark;
            Ambient.Apply(BaseAmbient);

            yield return new WaitForSeconds(0.6f);
            Vector3 guestPos = regularGuest != null ? regularGuest.transform.position : transform.position;
            Sfx.PlayAt(AudioLibrary.MonsterScream, guestPos, 1f);
            if (regularGuest != null) regularGuest.SetActive(false);

            GameSession.Stage = GameStage.Act1;
            if (monster != null)
            {
                monster.gameObject.SetActive(true);
                monster.WarpTo(monsterStartAct1 != null ? monsterStartAct1.position : guestPos);
            }
            ShowChapter();
            Hud.Instance?.ShowMessage("Двери заперлись. Завсегдатай больше не человек.\nОн слепой и идёт на звук. Видно его только на камерах.\nЗёрна подсвечивают спрятанное — но сердце стучит громче.", 8f);
            GameSession.SaveCheckpoint();
        }

        void ApplyPower()
        {
            if (PowerApplied) return;
            PowerApplied = true;
            foreach (var l in mainLights)
            {
                if (l == null) continue;
                l.enabled = true;
                var flicker = l.GetComponent<LightFlicker>();
                if (flicker != null) flicker.Scale = brownout;
                else l.intensity *= brownout;
            }
            foreach (var l in emergencyLights) if (l != null) l.enabled = true;
            BaseAmbient = Color.Lerp(ambientDark, ambientLit, brownout);
            Ambient.Apply(BaseAmbient);
        }

        public bool PowerApplied { get; private set; }

        public void RestorePower(Vector3 at)
        {
            if (NightTwo.PowerOn) return;
            GameSession.Collected.Add(NightTwo.PowerFlag);
            StartCoroutine(PowerSequence(at));
        }

        IEnumerator PowerSequence(Vector3 at)
        {
            for (int i = 0; i < 6; i++)
            {
                SetLights(i % 2 == 0);
                yield return new WaitForSeconds(Random.Range(0.06f, 0.18f));
            }
            SetLights(false);
            ApplyPower();
            NoiseSystem.Emit(at, 22f, false, NoiseKind.Object);
            Sfx.PlayAt(AudioLibrary.Grinder, at + Vector3.right * 6f, 0.7f);
            Hud.Instance?.ShowMessage("Свет дали — вполсилы. Всё загудело разом.\nОн услышал. Спрячься или уходи от щитка!", 5f);
            OnNightTwoProgress();
        }

        public void OnNightTwoProgress()
        {
            if (GameSession.Stage != GameStage.Night2 || !NightTwo.Ready) return;
            GameSession.Stage = GameStage.Finale;
            GameSession.SpawnPoint = "Spawn_Start";
            ShowChapter();
            Hud.Instance?.ShowMessage("Всё для рецепта собрано. Кофемашина на баре — варка громкая.\nКофемолка уведёт его в сторону.", 6f);
            GameSession.SaveCheckpoint();
        }

        public void OnItemCollected(PickupKind kind)
        {
            if (kind == PickupKind.RecipePage && GameSession.Pages >= GameSession.TotalPages)
                Hud.Instance?.ShowMessage("Рецепт собран! Возвращайся к кофемашине.", 4f);
        }

        public void GoToScene(string sceneName, string spawnPoint, GameStage newStage)
        {
            GameSession.Stage = newStage;
            GameSession.SpawnPoint = spawnPoint;
            SceneManager.LoadScene(sceneName);
        }

        public string CurrentObjective()
        {
            int p = GameSession.Pages;
            switch (GameSession.Stage)
            {
                case GameStage.Prologue:
                    if (!GameSession.Has(Story.TalkFlag)) return "Поговори с последним гостем (четвёртый столик)";
                    if (!GameSession.RegisterClosed) return "Закрой кассу на барной стойке";
                    if (!GameSession.LightsOff) return "Выключи свет — щиток у входа";
                    return "Гость всё ещё здесь...";
                case GameStage.Act1:
                    if (p >= GameSession.CafePages && GameSession.HasBasementKey)
                        return "Открой дверь в подвал (подсобка)";
                    return $"Найди страницы рецепта: {Mathf.Min(p, GameSession.CafePages)}/{GameSession.CafePages}\n" +
                           (GameSession.HasBasementKey ? "Ключ от подвала: есть"
                               : GameSession.Has(CodeSafe.OpenFlag) ? "Возьми ключ из сейфа"
                               : "Ключ от подвала — в сейфе в коридоре. Нужен код");
                case GameStage.Act2:
                    if (p >= GameSession.TotalPages) return "Поднимись по лестнице в зал";
                    return $"Найди страницы в подвале: {p}/{GameSession.TotalPages}\nБез кофеина почти ничего не видно";
                case GameStage.Night2:
                    return NightTwo.Objective();
                case GameStage.Finale:
                    if (!GameSession.HasDrink) return "Свари «Последний заказ» на кофемашине (бар)";
                    return "Подай напиток Завсегдатаю.\nНайди его по камерам и подойди тихо";
            }
            return "";
        }

        public void PlayerDied()
        {
            if (GameOver) return;
            GameOver = true;
            StartCoroutine(ShowLoseLater());
        }

        IEnumerator ShowLoseLater()
        {
            yield return new WaitForSeconds(1.5f);
            bool overdose = player != null && player.Caffeine.Overdosed;
            EndScreen.Instance?.ShowLose(Story.LoseText(overdose));
        }

        public void Win()
        {
            if (GameOver) return;
            GameOver = true;
            if (player != null) player.AddLock(this);
            StartCoroutine(WinSequence());
        }

        IEnumerator WinSequence()
        {
            if (monster != null) monster.Serve();
            Hud.Instance?.ShowMessage("Завсегдатай делает глоток...", 2f);
            yield return new WaitForSeconds(2f);

            var ending = Story.ChooseEnding();
            if (EndingCinematic.Instance != null)
                yield return EndingCinematic.Instance.Play(ending, Story.EndingDialogue(ending));
            else if (DialogueBox.Instance != null)
                yield return DialogueBox.Instance.PlayAndWait(Story.EndingDialogue(ending));
            PlayerPrefs.SetInt("ending_" + (int)ending, 1);
            GameSession.DeleteSave();
            EndScreen.Instance?.ShowEnding(Story.EndingTitle(ending), Story.EndingText(ending), Story.EndingFooter(ending));
        }

        public void Retry()
        {
            GameSession.LoadCheckpoint();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ToMainMenu()
        {
            SceneManager.LoadScene(Scenes.MainMenu);
        }
    }
}
