using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        static readonly Color TextColor = new Color(0.88f, 0.86f, 0.8f);
        static readonly Color DimText = new Color(0.55f, 0.58f, 0.55f);
        static readonly Color AmberText = new Color(1f, 0.62f, 0.15f);
        static readonly Color CctvText = new Color(0.75f, 0.92f, 0.72f);

        static GameObject gameplayUIPrefab;
        static Font uiFont;

        static Font UIFont => uiFont != null ? uiFont : (uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        static RectTransform UIRect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        static RectTransform Stretch(Transform parent, string name)
        {
            var rt = UIRect(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            return rt;
        }

        static Image UIImage(RectTransform rt, Color color, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        static Text Label(Transform parent, string name, string text, int size, Color color, Vector2 anchor,
            Vector2 position, Vector2 rectSize, TextAnchor align)
        {
            var rt = UIRect(parent, name, anchor, position, rectSize);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UIFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static Button MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 position,
            Vector2 size, UnityAction action, int fontSize = 32)
        {
            var rt = UIRect(parent, name, anchor, position, size);
            var img = UIImage(rt, Color.white, true);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.normalColor = new Color(0.14f, 0.14f, 0.14f, 0.92f);
            colors.highlightedColor = new Color(0.38f, 0.25f, 0.1f, 1f);
            colors.pressedColor = new Color(0.55f, 0.36f, 0.12f, 1f);
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label(rt, "Text", text, fontSize, TextColor, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAnchor.MiddleCenter);
            label.raycastTarget = false;
            if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);
            return button;
        }

        static RectTransform Bar(Transform parent, string name, Vector2 position, Vector2 size, Color fillColor, out Image fillImage)
        {
            var bg = UIRect(parent, name, Vector2.zero, position, size);
            UIImage(bg, new Color(0f, 0f, 0f, 0.6f));
            var fill = Stretch(bg, "Fill");
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);
            fillImage = UIImage(fill, fillColor);
            return fill;
        }

        static Canvas MakeCanvas(string name, int order, out GameObject go)
        {
            go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        static void AddEventSystem(Transform parent)
        {
            var go = Group(parent, "EventSystem");
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        static void CreateGameplayUIPrefab()
        {
            MakeCanvas("GameplayUI", 10, out GameObject root);
            var canvasT = root.transform;
            var uiSource = Audio2D(canvasT, "Audio_UI");
            var center = new Vector2(0.5f, 0.5f);

            var flash = UIImage(Stretch(canvasT, "DamageFlash"), new Color(0.6f, 0f, 0f, 0f));
            var hidden = Stretch(canvasT, "HiddenOverlay");
            UIImage(hidden, new Color(0f, 0f, 0f, 0.35f));
            Label(hidden, "Hint", "Ты в шкафу.\nЕсли сердце стучит громко (кофеин от 60), он услышит.", 24,
                DimText, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1200f, 80f), TextAnchor.MiddleCenter);

            var hud = Stretch(canvasT, "HUD");
            var crosshair = UIRect(hud, "Crosshair", center, Vector2.zero, new Vector2(6f, 6f));
            UIImage(crosshair, new Color(1f, 1f, 1f, 0.6f));
            var prompt = Label(hud, "Prompt", "", 30, TextColor, center, new Vector2(0f, -110f), new Vector2(1200f, 60f), TextAnchor.MiddleCenter);
            var message = Label(hud, "Message", "", 28, TextColor, center, new Vector2(0f, -230f), new Vector2(1400f, 150f), TextAnchor.MiddleCenter);
            Label(hud, "ObjectiveHeader", "ЗАДАНИЕ", 18, DimText, new Vector2(0f, 1f), new Vector2(40f, -28f), new Vector2(600f, 30f), TextAnchor.UpperLeft);
            var objective = Label(hud, "Objective", "", 26, TextColor, new Vector2(0f, 1f), new Vector2(40f, -56f), new Vector2(900f, 120f), TextAnchor.UpperLeft);
            var heartText = Label(hud, "Heart", "СЕРДЦЕ СЛЫШНО", 34, new Color(0.9f, 0.15f, 0.1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 50f), TextAnchor.MiddleCenter);

            var stats = UIRect(hud, "Stats", Vector2.zero, new Vector2(40f, 40f), new Vector2(480f, 200f));
            Label(stats, "HealthLabel", "ЗДОРОВЬЕ", 18, DimText, Vector2.zero, new Vector2(0f, 168f), new Vector2(300f, 26f), TextAnchor.LowerLeft);
            var healthFill = Bar(stats, "HealthBar", new Vector2(0f, 142f), new Vector2(480f, 22f), new Color(0.7f, 0.1f, 0.08f), out _);
            Label(stats, "CaffeineLabel", "КОФЕИН  ·  30 подсветка  ·  60 сердце слышно  ·  100 передоз", 18, DimText, Vector2.zero, new Vector2(0f, 110f), new Vector2(600f, 26f), TextAnchor.LowerLeft);
            var caffeineFill = Bar(stats, "CaffeineBar", new Vector2(0f, 84f), new Vector2(480f, 22f), AmberText, out Image caffeineImage);
            foreach (float mark in new[] { 0.3f, 0.6f })
            {
                var tick = UIRect(stats, "Tick" + mark, Vector2.zero, new Vector2(480f * mark, 80f), new Vector2(2f, 30f));
                UIImage(tick, new Color(1f, 1f, 1f, 0.7f));
            }
            Label(stats, "NoiseLabel", "ШУМ", 18, DimText, Vector2.zero, new Vector2(0f, 52f), new Vector2(300f, 26f), TextAnchor.LowerLeft);
            var noiseFill = Bar(stats, "NoiseBar", new Vector2(0f, 34f), new Vector2(480f, 12f), new Color(0.7f, 0.76f, 0.7f), out _);

            var right = new Vector2(1f, 0f);
            var pages = Label(hud, "Pages", "", 28, TextColor, right, new Vector2(-40f, 116f), new Vector2(500f, 36f), TextAnchor.LowerRight);
            var beans = Label(hud, "Beans", "", 24, AmberText, right, new Vector2(-40f, 78f), new Vector2(500f, 32f), TextAnchor.LowerRight);
            var key = Label(hud, "Key", "", 24, TextColor, right, new Vector2(-40f, 40f), new Vector2(500f, 32f), TextAnchor.LowerRight);

            var note = UIRect(hud, "Note", center, new Vector2(0f, 90f), new Vector2(900f, 420f));
            UIImage(note, new Color(0.13f, 0.11f, 0.08f, 0.94f));
            var noteText = Label(note, "Text", "", 28, new Color(0.92f, 0.86f, 0.7f), center, Vector2.zero, new Vector2(820f, 360f), TextAnchor.MiddleCenter);

            var hudComp = root.AddComponent<Hud>();
            Set(hudComp, "healthFill", healthFill);
            Set(hudComp, "caffeineFill", caffeineFill);
            Set(hudComp, "caffeineFillImage", caffeineImage);
            Set(hudComp, "noiseFill", noiseFill);
            Set(hudComp, "objectiveText", objective);
            Set(hudComp, "promptText", prompt);
            Set(hudComp, "messageText", message);
            Set(hudComp, "pagesText", pages);
            Set(hudComp, "beansText", beans);
            Set(hudComp, "keyText", key);
            Set(hudComp, "heartText", heartText);
            Set(hudComp, "hudRoot", hud.gameObject);
            Set(hudComp, "crosshair", crosshair.gameObject);
            Set(hudComp, "notePanel", note.gameObject);
            Set(hudComp, "noteText", noteText);
            Set(hudComp, "damageFlash", flash);
            Set(hudComp, "hiddenOverlay", hidden.gameObject);

            BuildDialogueBox(root);
            BuildChapterCard(root);
            BuildTablet(root, uiSource);
            BuildPause(root);
            BuildEndScreen(root);

            gameplayUIPrefab = SavePrefab(root, "GameplayUI");
        }

        static void BuildDialogueBox(GameObject root)
        {
            var panel = UIRect(root.transform, "Dialogue", new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1500f, 260f));
            UIImage(panel, new Color(0.05f, 0.04f, 0.035f, 0.94f));
            var stripe = UIRect(panel, "Stripe", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 260f));
            UIImage(stripe, AmberText);
            var speaker = Label(panel, "Speaker", "", 30, AmberText, new Vector2(0f, 1f), new Vector2(50f, -24f), new Vector2(900f, 44f), TextAnchor.UpperLeft);
            var body = Label(panel, "Body", "", 30, TextColor, new Vector2(0f, 1f), new Vector2(50f, -78f), new Vector2(1400f, 150f), TextAnchor.UpperLeft);
            var hint = Label(panel, "Continue", "»", 20, DimText, new Vector2(1f, 0f), new Vector2(-40f, 20f), new Vector2(400f, 30f), TextAnchor.LowerRight);

            var box = root.AddComponent<DialogueBox>();
            Set(box, "root", panel.gameObject);
            Set(box, "speakerText", speaker);
            Set(box, "bodyText", body);
            Set(box, "continueHint", hint.gameObject);
        }

        static void BuildChapterCard(GameObject root)
        {
            var center = new Vector2(0.5f, 0.5f);
            var card = Stretch(root.transform, "ChapterCard");
            UIImage(card, new Color(0f, 0f, 0f, 0.55f));
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var chapter = Label(card, "Chapter", "", 30, DimText, center, new Vector2(0f, 70f), new Vector2(1200f, 50f), TextAnchor.MiddleCenter);
            var title = Label(card, "Title", "", 80, AmberText, center, new Vector2(0f, -10f), new Vector2(1600f, 110f), TextAnchor.MiddleCenter);

            var comp = root.AddComponent<ChapterCard>();
            Set(comp, "group", group);
            Set(comp, "chapterText", chapter);
            Set(comp, "titleText", title);
        }

        static void BuildTablet(GameObject root, AudioSource uiSource)
        {
            var center = new Vector2(0.5f, 0.5f);
            var tabletRoot = Stretch(root.transform, "Tablet");
            UIImage(tabletRoot, new Color(0f, 0f, 0f, 0.85f), true);
            var frame = UIRect(tabletRoot, "Frame", center, new Vector2(0f, 10f), new Vector2(1100f, 960f));
            UIImage(frame, new Color(0.07f, 0.07f, 0.075f, 1f));

            var feedRect = UIRect(frame, "Feed", center, new Vector2(0f, 60f), new Vector2(960f, 720f));
            var feed = feedRect.gameObject.AddComponent<RawImage>();
            feed.material = LoadOrNull<Material>($"{Gen}/Materials/M_CCTV.mat");
            feed.raycastTarget = false;

            var noSignal = UIRect(frame, "NoSignal", center, new Vector2(0f, 60f), new Vector2(960f, 720f));
            UIImage(noSignal, new Color(0.03f, 0.04f, 0.03f, 1f));
            Label(noSignal, "Text", "НЕТ СИГНАЛА\n<size=24>камера в другой части здания</size>", 56, CctvText, center, Vector2.zero, new Vector2(900f, 300f), TextAnchor.MiddleCenter);

            var camLabel = Label(frame, "CameraLabel", "CAM 01", 30, CctvText, new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(600f, 40f), TextAnchor.UpperLeft);
            var time = Label(frame, "Time", "23:40:00", 30, CctvText, new Vector2(1f, 1f), new Vector2(-90f, -60f), new Vector2(300f, 40f), TextAnchor.UpperRight);
            var rec = Label(frame, "Rec", "● REC", 26, new Color(1f, 0.2f, 0.15f), new Vector2(1f, 1f), new Vector2(-90f, -100f), new Vector2(300f, 36f), TextAnchor.UpperRight);

            var tablet = root.AddComponent<SecurityTablet>();
            var buttons = new Image[9];
            for (int i = 0; i < 9; i++)
            {
                var b = MakeButton(frame, $"Cam{i + 1}", (i + 1).ToString(), center, new Vector2(-400f + i * 100f, -360f), new Vector2(86f, 50f), null, 26);
                UnityEventTools.AddIntPersistentListener(b.onClick, tablet.SelectCamera, i + 1);
                buttons[i] = b.GetComponent<Image>();
            }
            Label(frame, "Hint", "Пока смотришь в планшет, ты беззащитен", 22, DimText,
                center, new Vector2(0f, -436f), new Vector2(1060f, 40f), TextAnchor.MiddleCenter);

            Set(tablet, "tabletRoot", tabletRoot.gameObject);
            Set(tablet, "feed", feed);
            Set(tablet, "noSignal", noSignal.gameObject);
            Set(tablet, "cameraLabel", camLabel);
            Set(tablet, "timeLabel", time);
            Set(tablet, "recLabel", rec);
            Set(tablet, "cameraButtons", buttons);
            Set(tablet, "uiSource", uiSource);
        }

        static void BuildPause(GameObject root)
        {
            var center = new Vector2(0.5f, 0.5f);
            var pauseRoot = Stretch(root.transform, "Pause");
            UIImage(pauseRoot, new Color(0f, 0f, 0f, 0.8f), true);
            var pause = root.AddComponent<PauseMenu>();
            Label(pauseRoot, "Title", "ПАУЗА", 72, AmberText, center, new Vector2(0f, 270f), new Vector2(800f, 100f), TextAnchor.MiddleCenter);
            MakeButton(pauseRoot, "Resume", "Продолжить", center, new Vector2(0f, 110f), new Vector2(440f, 70f), pause.Resume);
            MakeButton(pauseRoot, "MainMenu", "Главное меню", center, new Vector2(0f, 20f), new Vector2(440f, 70f), pause.ToMainMenu);
            MakeButton(pauseRoot, "Quit", "Выход", center, new Vector2(0f, -70f), new Vector2(440f, 70f), pause.Quit);
            Label(pauseRoot, "Controls",
                "WASD — движение   Shift — бег (громко)   C — присесть (тихо)\n" +
                "E — действие / спрятаться / дальше в диалоге   Q — съесть зёрна   Tab — камеры   Esc — пауза",
                24, DimText, center, new Vector2(0f, -260f), new Vector2(1400f, 100f), TextAnchor.MiddleCenter);
            Set(pause, "pauseRoot", pauseRoot.gameObject);
        }

        static void BuildEndScreen(GameObject root)
        {
            var center = new Vector2(0.5f, 0.5f);
            var endRoot = Stretch(root.transform, "EndScreen");
            var bg = UIImage(endRoot, Color.black, true);
            var end = root.AddComponent<EndScreen>();
            var title = Label(endRoot, "Title", "", 64, AmberText, center, new Vector2(0f, 380f), new Vector2(1400f, 100f), TextAnchor.MiddleCenter);
            var body = Label(endRoot, "Body", "", 27, TextColor, center, new Vector2(0f, 60f), new Vector2(1500f, 520f), TextAnchor.MiddleCenter);
            var retry = MakeButton(endRoot, "Retry", "Повторить главу", center, new Vector2(0f, -250f), new Vector2(440f, 70f), end.Retry);
            MakeButton(endRoot, "MainMenu", "Главное меню", center, new Vector2(0f, -340f), new Vector2(440f, 70f), end.ToMainMenu);
            Set(end, "root", endRoot.gameObject);
            Set(end, "background", bg);
            Set(end, "title", title);
            Set(end, "body", body);
            Set(end, "retryButton", retry.gameObject);
        }

        static void BuildMainMenuUI(Transform sceneRoot)
        {
            MakeCanvas("MenuUI", 10, out GameObject root);
            root.transform.SetParent(sceneRoot, false);
            var uiSource = Audio2D(root.transform, "Audio_UI");
            var menu = root.AddComponent<MainMenu>();
            var left = new Vector2(0f, 0.5f);

            var main = Stretch(root.transform, "MainPanel");
            var shade = UIRect(main, "Shade", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(900f, 2000f));
            UIImage(shade, new Color(0f, 0f, 0f, 0.65f));
            Label(main, "Title", "ПОСЛЕДНИЙ\nЗАКАЗ", 96, AmberText, left, new Vector2(120f, 250f), new Vector2(800f, 240f), TextAnchor.MiddleLeft);
            Label(main, "Subtitle", "ночная смена · «Чёрная арабика» · три концовки", 26, DimText, left, new Vector2(124f, 100f), new Vector2(800f, 40f), TextAnchor.MiddleLeft);
            MakeButton(main, "Start", "Начать", left, new Vector2(120f, -10f), new Vector2(400f, 70f), menu.StartGame);
            MakeButton(main, "Credits", "Титры", left, new Vector2(120f, -100f), new Vector2(400f, 70f), menu.ShowCredits);
            MakeButton(main, "Quit", "Выход", left, new Vector2(120f, -190f), new Vector2(400f, 70f), menu.Quit);
            var endings = Label(main, "Endings", "", 24, AmberText, left, new Vector2(124f, -270f), new Vector2(600f, 36f), TextAnchor.MiddleLeft);
            Label(main, "Footer", "Маулет Алихан · 2026 · PEGI 16 (вымышленные наркотики, насилие)", 20, DimText,
                new Vector2(0f, 0f), new Vector2(120f, 40f), new Vector2(1000f, 30f), TextAnchor.LowerLeft);

            var credits = Stretch(root.transform, "CreditsPanel");
            UIImage(credits, new Color(0f, 0f, 0f, 0.93f), true);
            var center = new Vector2(0.5f, 0.5f);
            Label(credits, "Header", "ТИТРЫ", 56, AmberText, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(800f, 80f), TextAnchor.MiddleCenter);
            var creditsText = Label(credits, "Text", "", 22, TextColor, center, new Vector2(0f, 10f), new Vector2(1500f, 800f), TextAnchor.UpperCenter);
            MakeButton(credits, "Back", "Назад", new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(360f, 64f), menu.ShowMain);

            Set(menu, "mainPanel", main.gameObject);
            Set(menu, "creditsPanel", credits.gameObject);
            Set(menu, "creditsText", creditsText);
            Set(menu, "creditsFile", LoadOrNull<TextAsset>(Root + "/UI/Credits.txt"));
            Set(menu, "uiSource", uiSource);
            Set(menu, "endingsText", endings);
        }
    }
}
