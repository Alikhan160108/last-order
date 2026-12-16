using System.Collections.Generic;
using System.IO;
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
        static readonly Color TextColor = new Color(0.93f, 0.89f, 0.82f);
        static readonly Color DimText = new Color(0.62f, 0.58f, 0.52f);
        static readonly Color AmberText = new Color(1f, 0.68f, 0.3f);
        static readonly Color CctvText = new Color(0.75f, 0.92f, 0.72f);
        static readonly Color PanelColor = new Color(0.065f, 0.05f, 0.042f, 0.97f);
        static readonly Color BorderColor = new Color(1f, 0.72f, 0.4f, 0.16f);
        static readonly Color Ink = new Color(0.02f, 0.015f, 0.012f, 1f);

        const string FontsDir = Root + "/UI/Fonts";
        const string UiDir = Gen + "/UI";

        static GameObject gameplayUIPrefab;
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        static Font LoadFont(string file)
        {
            if (fonts.TryGetValue(file, out var f) && f != null) return f;
            f = LoadOrNull<Font>($"{FontsDir}/{file}.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fonts[file] = f;
            return f;
        }

        static Font BodyFont => LoadFont("PT_Sans-Web-Regular");
        static Font BoldFont => LoadFont("PT_Sans-Web-Bold");
        static Font TitleFont => LoadFont("PT_Serif-Web-Bold");
        static Font SerifFont => LoadFont("PT_Serif-Web-Regular");
        static Font ItalicFont => LoadFont("PT_Serif-Web-Italic");

        static Sprite RoundSprite => UISprite("Round");
        static Sprite RoundLineSprite => UISprite("RoundLine");
        static Sprite CircleSprite => UISprite("Circle");
        static Sprite GradientHSprite => UISprite("GradientH");
        static Sprite GradientVSprite => UISprite("GradientV");
        static Sprite VignetteSprite => UISprite("Vignette");
        static Sprite LineFadeSprite => UISprite("LineFade");

        static Sprite UISprite(string name)
        {
            if (sprites.TryGetValue(name, out var s) && s != null) return s;
            CreateUISprites();
            return sprites.TryGetValue(name, out s) ? s : null;
        }

        static void CreateUISprites()
        {
            Directory.CreateDirectory(UiDir);
            WriteSprite("Round", 64, 64, 22, (x, y) => RoundRect(x, y, 64, 64, 20f, 0f));
            WriteSprite("RoundLine", 64, 64, 22, (x, y) => RoundRect(x, y, 64, 64, 20f, 2f));
            WriteSprite("Circle", 64, 64, 0, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
                return Mathf.Clamp01(31f - d + 0.5f);
            });
            WriteSprite("GradientH", 512, 4, 0, (x, y) => Smooth(1f - x / 511f));
            WriteSprite("GradientV", 4, 512, 0, (x, y) => Smooth(1f - y / 511f));
            WriteSprite("LineFade", 512, 4, 0, (x, y) => Smooth(1f - Mathf.Abs(x / 511f * 2f - 1f)));
            WriteSprite("CornerBL", 256, 256, 0, (x, y) => Corner(x / 255f, y / 255f));
            WriteSprite("CornerTL", 256, 256, 0, (x, y) => Corner(x / 255f, 1f - y / 255f));
            WriteSprite("CornerBR", 256, 256, 0, (x, y) => Corner(1f - x / 255f, y / 255f));
            WriteSprite("Vignette", 256, 256, 0, (x, y) =>
            {
                var p = new Vector2(x / 255f * 2f - 1f, y / 255f * 2f - 1f);
                float d = Mathf.Sqrt(p.x * p.x * 0.8f + p.y * p.y * 1.1f);
                return Smooth(Mathf.InverseLerp(0.45f, 1.35f, d));
            });
        }

        static float Corner(float u, float v)
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return Mathf.Pow(Smooth(1f - d), 1.4f);
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float RoundRect(int x, int y, int w, int h, float radius, float stroke)
        {
            var p = new Vector2(x + 0.5f - w * 0.5f, y + 0.5f - h * 0.5f);
            var q = new Vector2(Mathf.Abs(p.x) - (w * 0.5f - radius - 1f), Mathf.Abs(p.y) - (h * 0.5f - radius - 1f));
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
            float fill = Mathf.Clamp01(0.5f - outside);
            if (stroke <= 0f) return fill;
            return fill * Mathf.Clamp01(outside + stroke + 0.5f);
        }

        static void WriteSprite(string name, int w, int h, int border, System.Func<int, int, float> alpha)
        {
            string path = $"{UiDir}/UI_{name}.png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x, y)) * 255f));
            tex.SetPixels32(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            sprites[name] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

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

        static Image SpriteImage(RectTransform rt, Sprite sprite, Color color, bool raycast = false, float radiusScale = 1f)
        {
            var img = UIImage(rt, color, raycast);
            img.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f / radiusScale;
            }
            return img;
        }

        static Image Rounded(RectTransform rt, Color color, bool raycast = false, float radius = 1f) =>
            SpriteImage(rt, RoundSprite, color, raycast, radius);

        static RectTransform Card(Transform parent, string name, Vector2 position, Vector2 size, bool fade = true)
        {
            var card = UIRect(parent, name, new Vector2(0.5f, 0.5f), position, size);
            var glow = UIRect(card, "Glow", new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), size + new Vector2(40f, 40f));
            Rounded(glow, new Color(0f, 0f, 0f, 0.45f), false, 2f);
            var bg = Stretch(card, "Background");
            Rounded(bg, PanelColor, true, 1.2f);
            var line = Stretch(card, "Border");
            SpriteImage(line, RoundLineSprite, BorderColor, false, 1.2f);
            var top = UIRect(card, "TopGlow", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x - 40f, 2f));
            SpriteImage(top, LineFadeSprite, new Color(1f, 0.7f, 0.35f, 0.5f));
            if (fade)
            {
                card.gameObject.AddComponent<CanvasGroup>();
                card.gameObject.AddComponent<UIFadeIn>();
            }
            return card;
        }

        static void Divider(Transform parent, string name, Vector2 anchor, Vector2 position, float width, float alpha = 0.55f)
        {
            var rt = UIRect(parent, name, anchor, position, new Vector2(width, 2f));
            SpriteImage(rt, LineFadeSprite, new Color(AmberText.r, AmberText.g, AmberText.b, alpha));
        }

        static void Backdrop(Transform parent, float dark, float vignette, bool raycast = true)
        {
            var bg = Stretch(parent, "Backdrop");
            UIImage(bg, new Color(Ink.r, Ink.g, Ink.b, dark), raycast);
            if (vignette > 0f)
            {
                var v = Stretch(bg, "Vignette");
                SpriteImage(v, VignetteSprite, new Color(0f, 0f, 0f, vignette));
            }
        }

        static Text Label(Transform parent, string name, string text, int size, Color color, Vector2 anchor,
            Vector2 position, Vector2 rectSize, TextAnchor align, Font font = null, bool shadow = true)
        {
            var rt = UIRect(parent, name, anchor, position, rectSize);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : BodyFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.55f);
                s.effectDistance = new Vector2(1.5f, -2f);
            }
            return t;
        }

        static Button MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 position,
            Vector2 size, UnityAction action, int fontSize = 28, bool fx = true, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = UIRect(parent, name, anchor, position, size);
            var img = Rounded(rt, fx ? new Color(0.09f, 0.075f, 0.065f, 0.78f) : Color.white, true, 0.7f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };

            var border = Stretch(rt, "Border");
            SpriteImage(border, RoundLineSprite, BorderColor, false, 0.7f);

            float pad = align == TextAnchor.MiddleLeft ? 34f : 0f;
            var label = Label(rt, "Text", text, fontSize, TextColor, new Vector2(0.5f, 0.5f), new Vector2(pad * 0.5f, 0f),
                size - new Vector2(pad, 0f), align, BoldFont);

            if (fx)
            {
                button.transition = Selectable.Transition.None;
                var accent = UIRect(rt, "Accent", new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(4f, size.y - 22f));
                Rounded(accent, AmberText, false, 0.1f);
                accent.localScale = new Vector3(1f, 0f, 1f);
                var buttonFx = rt.gameObject.AddComponent<ButtonFx>();
                Set(buttonFx, "background", img);
                Set(buttonFx, "label", label);
                Set(buttonFx, "accent", accent);
            }
            else
            {
                var colors = button.colors;
                colors.normalColor = new Color(0.14f, 0.13f, 0.12f, 0.95f);
                colors.highlightedColor = new Color(0.36f, 0.24f, 0.12f, 1f);
                colors.pressedColor = new Color(0.55f, 0.36f, 0.14f, 1f);
                colors.selectedColor = colors.normalColor;
                colors.fadeDuration = 0.12f;
                button.colors = colors;
            }
            if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);
            return button;
        }

        static Slider MakeSlider(Transform parent, string name, string text, Vector2 position, out Text value)
        {
            var row = UIRect(parent, name, new Vector2(0.5f, 0.5f), position, new Vector2(760f, 60f));
            Label(row, "Label", text, 28, TextColor, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(220f, 44f), TextAnchor.MiddleLeft);
            value = Label(row, "Value", "", 26, AmberText, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(100f, 44f), TextAnchor.MiddleRight, BoldFont);

            var track = UIRect(row, "Slider", new Vector2(0.5f, 0.5f), new Vector2(55f, 0f), new Vector2(420f, 40f));
            var background = Stretch(track, "Background");
            background.offsetMin = new Vector2(0f, 16f);
            background.offsetMax = new Vector2(0f, -16f);
            Rounded(background, new Color(1f, 1f, 1f, 0.1f), true, 0.2f);

            var fillArea = Stretch(track, "FillArea");
            fillArea.offsetMin = new Vector2(0f, 16f);
            fillArea.offsetMax = new Vector2(0f, -16f);
            var fill = Stretch(fillArea, "Fill");
            Rounded(fill, AmberText, false, 0.2f);

            var handleArea = Stretch(track, "HandleArea");
            handleArea.offsetMin = new Vector2(13f, 0f);
            handleArea.offsetMax = new Vector2(-13f, 0f);
            var handle = Stretch(handleArea, "Handle");
            handle.sizeDelta = new Vector2(26f, -14f);
            var halo = UIRect(handle, "Halo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            SpriteImage(halo, CircleSprite, new Color(1f, 0.7f, 0.35f, 0.16f));
            var handleImage = SpriteImage(handle, CircleSprite, Color.white, true);

            var slider = track.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handleImage;
            slider.fillRect = fill;
            slider.handleRect = handle;
            var colors = slider.colors;
            colors.normalColor = new Color(0.96f, 0.92f, 0.86f);
            colors.highlightedColor = new Color(1f, 0.82f, 0.55f);
            colors.pressedColor = AmberText;
            colors.selectedColor = colors.normalColor;
            colors.fadeDuration = 0.12f;
            slider.colors = colors;
            slider.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            return slider;
        }

        static UISwitch MakeSwitch(Transform parent, string name, string text, Vector2 position)
        {
            var row = UIRect(parent, name, new Vector2(0.5f, 0.5f), position, new Vector2(760f, 56f));
            UIImage(row, new Color(0f, 0f, 0f, 0f), true);
            Label(row, "Label", text, 28, TextColor, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(460f, 44f), TextAnchor.MiddleLeft);
            var value = Label(row, "Value", "", 26, AmberText, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(100f, 44f), TextAnchor.MiddleRight, BoldFont);
            var trackRect = UIRect(row, "Track", new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(84f, 34f));
            var track = Rounded(trackRect, new Color(0.2f, 0.18f, 0.17f), false, 0.82f);
            var knob = UIRect(trackRect, "Knob", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            SpriteImage(knob, CircleSprite, new Color(0.97f, 0.94f, 0.88f));
            var sw = row.gameObject.AddComponent<UISwitch>();
            Set(sw, "track", track);
            Set(sw, "knob", knob);
            Set(sw, "valueText", value);
            return sw;
        }

        static RectTransform Bar(Transform parent, string name, Vector2 position, Vector2 size, Color fillColor, out Image fillImage)
        {
            var bg = UIRect(parent, name, Vector2.zero, position, size);
            Rounded(bg, new Color(0f, 0f, 0f, 0.55f), false, size.y / 44f);
            var fill = Stretch(bg, "Fill");
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);
            fillImage = Rounded(fill, fillColor, false, (size.y - 4f) / 44f);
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

        [MenuItem("Last Order/Обновить интерфейс (без сцен)")]
        public static void RebuildGameplayUI()
        {
            CreateGameplayUIPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("LAST ORDER: интерфейс обновлён.");
        }

        static void CreateGameplayUIPrefab()
        {
            CreateUISprites();
            MakeCanvas("GameplayUI", 10, out GameObject root);
            var canvasT = root.transform;
            var uiSource = Audio2D(canvasT, "Audio_UI");
            var center = new Vector2(0.5f, 0.5f);

            var flashRect = Stretch(canvasT, "DamageFlash");
            var flash = SpriteImage(flashRect, VignetteSprite, new Color(0.6f, 0f, 0f, 0f));
            var hidden = Stretch(canvasT, "HiddenOverlay");
            SpriteImage(hidden, VignetteSprite, new Color(0f, 0f, 0f, 0.95f));
            Label(hidden, "Hint", "Ты в шкафу.\nЕсли сердце стучит громко (кофеин от 60), он услышит.", 24,
                DimText, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1200f, 80f), TextAnchor.MiddleCenter, ItalicFont);

            var hud = Stretch(canvasT, "HUD");
            var crosshair = UIRect(hud, "Crosshair", center, Vector2.zero, new Vector2(7f, 7f));
            SpriteImage(crosshair, CircleSprite, new Color(1f, 0.97f, 0.9f, 0.55f));
            var prompt = Label(hud, "Prompt", "", 28, TextColor, center, new Vector2(0f, -110f), new Vector2(1200f, 60f), TextAnchor.MiddleCenter, BoldFont);
            var message = Label(hud, "Message", "", 29, TextColor, center, new Vector2(0f, -240f), new Vector2(1400f, 160f), TextAnchor.MiddleCenter, ItalicFont);

            var objectiveBack = UIRect(hud, "ObjectiveBackdrop", new Vector2(0f, 1f), Vector2.zero, new Vector2(1100f, 420f));
            SpriteImage(objectiveBack, UISprite("CornerTL"), new Color(0f, 0f, 0f, 0.75f));
            var objAccent = UIRect(hud, "ObjectiveAccent", new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(3f, 84f));
            Rounded(objAccent, AmberText, false, 0.1f);
            Label(hud, "ObjectiveHeader", "ЗАДАНИЕ", 17, AmberText, new Vector2(0f, 1f), new Vector2(58f, -28f), new Vector2(600f, 26f), TextAnchor.UpperLeft, BoldFont);
            var objective = Label(hud, "Objective", "", 25, TextColor, new Vector2(0f, 1f), new Vector2(58f, -56f), new Vector2(900f, 120f), TextAnchor.UpperLeft);
            var heartText = Label(hud, "Heart", "СЕРДЦЕ СЛЫШНО", 32, new Color(0.95f, 0.2f, 0.14f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 50f), TextAnchor.MiddleCenter, BoldFont);

            var statsBack = UIRect(hud, "StatsBackdrop", Vector2.zero, Vector2.zero, new Vector2(1000f, 460f));
            SpriteImage(statsBack, UISprite("CornerBL"), new Color(0f, 0f, 0f, 0.75f));
            var stats = UIRect(hud, "Stats", Vector2.zero, new Vector2(40f, 40f), new Vector2(480f, 250f));
            Label(stats, "HealthLabel", "ЗДОРОВЬЕ", 16, DimText, Vector2.zero, new Vector2(0f, 218f), new Vector2(300f, 26f), TextAnchor.LowerLeft, BoldFont);
            var healthFill = Bar(stats, "HealthBar", new Vector2(0f, 196f), new Vector2(480f, 16f), new Color(0.78f, 0.16f, 0.12f), out _);
            Label(stats, "CaffeineLabel", "КОФЕИН  <color=#8a8378>·  30 подсветка  ·  60 сердце слышно  ·  100 передоз</color>", 16, DimText, Vector2.zero, new Vector2(0f, 160f), new Vector2(640f, 26f), TextAnchor.LowerLeft, BoldFont);
            var caffeineFill = Bar(stats, "CaffeineBar", new Vector2(0f, 138f), new Vector2(480f, 16f), AmberText, out Image caffeineImage);
            foreach (float mark in new[] { 0.3f, 0.6f })
            {
                var tick = UIRect(stats, "Tick" + mark, Vector2.zero, new Vector2(480f * mark, 134f), new Vector2(2f, 24f));
                UIImage(tick, new Color(1f, 1f, 1f, 0.5f));
            }
            Label(stats, "NoiseLabel", "ШУМ", 16, DimText, Vector2.zero, new Vector2(0f, 102f), new Vector2(300f, 26f), TextAnchor.LowerLeft, BoldFont);
            var noiseFill = Bar(stats, "NoiseBar", new Vector2(0f, 86f), new Vector2(480f, 10f), new Color(0.75f, 0.8f, 0.74f), out _);
            Label(stats, "StaminaLabel", "ВЫНОСЛИВОСТЬ", 16, DimText, Vector2.zero, new Vector2(0f, 52f), new Vector2(300f, 26f), TextAnchor.LowerLeft, BoldFont);
            var staminaFill = Bar(stats, "StaminaBar", new Vector2(0f, 36f), new Vector2(480f, 10f), new Color(0.62f, 0.78f, 0.9f), out Image staminaImage);

            var right = new Vector2(1f, 0f);
            var rightBack = UIRect(hud, "InventoryBackdrop", right, Vector2.zero, new Vector2(900f, 420f));
            SpriteImage(rightBack, UISprite("CornerBR"), new Color(0f, 0f, 0f, 0.75f));
            var pages = Label(hud, "Pages", "", 26, TextColor, right, new Vector2(-40f, 116f), new Vector2(560f, 36f), TextAnchor.LowerRight, BoldFont);
            var beans = Label(hud, "Beans", "", 24, AmberText, right, new Vector2(-40f, 78f), new Vector2(500f, 32f), TextAnchor.LowerRight);
            var key = Label(hud, "Key", "", 24, TextColor, right, new Vector2(-40f, 40f), new Vector2(500f, 32f), TextAnchor.LowerRight, ItalicFont);
            var journalHint = Label(hud, "JournalHint", "", 20, DimText, right, new Vector2(-40f, 158f), new Vector2(500f, 30f), TextAnchor.LowerRight, BoldFont);
            var battery = Label(hud, "Battery", "", 20, DimText, right, new Vector2(-40f, 192f), new Vector2(500f, 30f), TextAnchor.LowerRight, BoldFont);
            var flashText = Label(canvasT, "FlashWord", "", 130, new Color(0.78f, 0.06f, 0.05f, 0.85f), center, Vector2.zero, new Vector2(1400f, 200f), TextAnchor.MiddleCenter, TitleFont);
            flashText.enabled = false;

            var note = Card(hud, "Note", new Vector2(0f, 90f), new Vector2(920f, 440f));
            var noteText = Label(note, "Text", "", 28, new Color(0.95f, 0.88f, 0.74f), center, Vector2.zero, new Vector2(830f, 380f), TextAnchor.MiddleCenter, SerifFont);
            noteText.lineSpacing = 1.1f;

            var hudComp = root.AddComponent<Hud>();
            Set(hudComp, "healthFill", healthFill);
            Set(hudComp, "caffeineFill", caffeineFill);
            Set(hudComp, "caffeineFillImage", caffeineImage);
            Set(hudComp, "noiseFill", noiseFill);
            Set(hudComp, "staminaFill", staminaFill);
            Set(hudComp, "staminaFillImage", staminaImage);
            Set(hudComp, "batteryText", battery);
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
            Set(hudComp, "flashText", flashText);
            Set(hudComp, "journalHint", journalHint);

            BuildCinemaOverlay(root);
            BuildDialogueBox(root);
            BuildChapterCard(root);
            BuildTablet(root, uiSource);
            BuildJournal(root, uiSource);
            BuildKeypad(root, uiSource);
            BuildPause(root, uiSource);
            BuildEndScreen(root);
            BuildIntro(root);

            gameplayUIPrefab = SavePrefab(root, "GameplayUI");
        }

        static void BuildCinemaOverlay(GameObject root)
        {
            var cinema = Stretch(root.transform, "Cinema");
            var fadeRect = Stretch(cinema, "Fade");
            var fade = UIImage(fadeRect, new Color(0f, 0f, 0f, 0f), false);

            var top = UIRect(cinema, "TopBar", new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = new Vector2(1f, 1f);
            UIImage(top, Color.black);
            var bottom = UIRect(cinema, "BottomBar", new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            bottom.anchorMin = new Vector2(0f, 0f);
            bottom.anchorMax = new Vector2(1f, 0f);
            UIImage(bottom, Color.black);

            var captionRect = UIRect(cinema, "Caption", new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(1600f, 80f));
            var captionGroup = captionRect.gameObject.AddComponent<CanvasGroup>();
            captionGroup.blocksRaycasts = false;
            var caption = Label(captionRect, "Text", "", 34, new Color(0.96f, 0.91f, 0.82f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 80f), TextAnchor.MiddleCenter, ItalicFont);
            var skip = Label(cinema, "Skip", "Esc — пропустить", 18, new Color(0.6f, 0.56f, 0.5f, 0.8f), new Vector2(1f, 1f), new Vector2(-40f, -24f), new Vector2(400f, 30f), TextAnchor.UpperRight, BoldFont);

            var comp = root.AddComponent<CinemaOverlay>();
            Set(comp, "root", cinema.gameObject);
            Set(comp, "topBar", top);
            Set(comp, "bottomBar", bottom);
            Set(comp, "fade", fade);
            Set(comp, "caption", caption);
            Set(comp, "captionGroup", captionGroup);
            Set(comp, "skipHint", skip.gameObject);
        }

        static void BuildDialogueBox(GameObject root)
        {
            var dialogue = Stretch(root.transform, "Dialogue");
            var shade = UIRect(dialogue, "Shade", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 460f));
            shade.anchorMin = new Vector2(0f, 0f);
            shade.anchorMax = new Vector2(1f, 0f);
            SpriteImage(shade, GradientVSprite, new Color(0f, 0f, 0f, 0.85f));

            var panel = UIRect(dialogue, "Panel", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1440f, 230f));
            panel.gameObject.AddComponent<CanvasGroup>();
            Set(panel.gameObject.AddComponent<UIFadeIn>(), "seconds", 0.25f);
            var bg = Stretch(panel, "Background");
            Rounded(bg, new Color(0.05f, 0.04f, 0.035f, 0.88f), false, 1.2f);
            var line = Stretch(panel, "Border");
            SpriteImage(line, RoundLineSprite, BorderColor, false, 1.2f);
            var stripe = UIRect(panel, "Stripe", new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(4f, 150f));
            Rounded(stripe, AmberText, false, 0.1f);
            var speaker = Label(panel, "Speaker", "", 30, AmberText, new Vector2(0f, 1f), new Vector2(56f, -24f), new Vector2(900f, 44f), TextAnchor.UpperLeft, TitleFont);
            Divider(panel, "SpeakerLine", new Vector2(0f, 1f), new Vector2(40f, -74f), 420f, 0.4f);
            var body = Label(panel, "Body", "", 31, TextColor, new Vector2(0f, 1f), new Vector2(56f, -88f), new Vector2(1330f, 130f), TextAnchor.UpperLeft, SerifFont);
            body.lineSpacing = 1.08f;
            var hint = Label(panel, "Continue", "E  ›", 20, DimText, new Vector2(1f, 0f), new Vector2(-36f, 18f), new Vector2(300f, 30f), TextAnchor.LowerRight, BoldFont);

            var box = root.AddComponent<DialogueBox>();
            Set(box, "root", dialogue.gameObject);
            Set(box, "speakerText", speaker);
            Set(box, "bodyText", body);
            Set(box, "continueHint", hint.gameObject);
        }

        static void BuildChapterCard(GameObject root)
        {
            var center = new Vector2(0.5f, 0.5f);
            var card = Stretch(root.transform, "ChapterCard");
            SpriteImage(card, VignetteSprite, new Color(0f, 0f, 0f, 0.9f));
            var band = UIRect(card, "Band", center, new Vector2(0f, 20f), new Vector2(0f, 300f));
            band.anchorMin = new Vector2(0f, 0.5f);
            band.anchorMax = new Vector2(1f, 0.5f);
            SpriteImage(band, LineFadeSprite, new Color(0f, 0f, 0f, 0.6f));
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var chapter = Label(card, "Chapter", "", 26, DimText, center, new Vector2(0f, 82f), new Vector2(1200f, 44f), TextAnchor.MiddleCenter, BoldFont);
            Divider(card, "Line", center, new Vector2(0f, 52f), 520f);
            var title = Label(card, "Title", "", 84, AmberText, center, new Vector2(0f, -16f), new Vector2(1700f, 120f), TextAnchor.MiddleCenter, TitleFont);

            var comp = root.AddComponent<ChapterCard>();
            Set(comp, "group", group);
            Set(comp, "chapterText", chapter);
            Set(comp, "titleText", title);
        }

        static void BuildTablet(GameObject root, AudioSource uiSource)
        {
            var center = new Vector2(0.5f, 0.5f);
            var tabletRoot = Stretch(root.transform, "Tablet");
            UIImage(tabletRoot, new Color(0f, 0f, 0f, 0.8f), true);
            var frame = UIRect(tabletRoot, "Frame", center, new Vector2(0f, 10f), new Vector2(1100f, 960f));
            Rounded(frame, new Color(0.075f, 0.075f, 0.08f, 1f), false, 2.2f);
            var bezel = Stretch(frame, "Bezel");
            SpriteImage(bezel, RoundLineSprite, new Color(1f, 1f, 1f, 0.08f), false, 2.2f);

            var feedRect = UIRect(frame, "Feed", center, new Vector2(0f, 60f), new Vector2(960f, 720f));
            var feed = feedRect.gameObject.AddComponent<RawImage>();
            feed.material = LoadOrNull<Material>($"{Gen}/Materials/M_CCTV.mat");
            feed.raycastTarget = false;

            var noSignal = UIRect(frame, "NoSignal", center, new Vector2(0f, 60f), new Vector2(960f, 720f));
            UIImage(noSignal, new Color(0.03f, 0.04f, 0.03f, 1f));
            Label(noSignal, "Text", "НЕТ СИГНАЛА\n<size=24>камера в другой части здания</size>", 56, CctvText, center, Vector2.zero, new Vector2(900f, 300f), TextAnchor.MiddleCenter, BoldFont);

            var camLabel = Label(frame, "CameraLabel", "CAM 01", 30, CctvText, new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(600f, 40f), TextAnchor.UpperLeft, BoldFont);
            var time = Label(frame, "Time", "23:40:00", 30, CctvText, new Vector2(1f, 1f), new Vector2(-90f, -60f), new Vector2(300f, 40f), TextAnchor.UpperRight, BoldFont);
            var rec = Label(frame, "Rec", "● REC", 26, new Color(1f, 0.2f, 0.15f), new Vector2(1f, 1f), new Vector2(-90f, -100f), new Vector2(300f, 36f), TextAnchor.UpperRight, BoldFont);

            var tablet = root.AddComponent<SecurityTablet>();
            var buttons = new Image[9];
            for (int i = 0; i < 9; i++)
            {
                var b = MakeButton(frame, $"Cam{i + 1}", (i + 1).ToString(), center, new Vector2(-400f + i * 100f, -360f), new Vector2(86f, 50f), null, 26, false);
                UnityEventTools.AddIntPersistentListener(b.onClick, tablet.SelectCamera, i + 1);
                buttons[i] = b.GetComponent<Image>();
            }
            Label(frame, "Hint", "Пока смотришь в планшет, ты беззащитен", 21, DimText,
                center, new Vector2(0f, -436f), new Vector2(1060f, 40f), TextAnchor.MiddleCenter, ItalicFont);

            Set(tablet, "tabletRoot", tabletRoot.gameObject);
            Set(tablet, "feed", feed);
            Set(tablet, "noSignal", noSignal.gameObject);
            Set(tablet, "cameraLabel", camLabel);
            Set(tablet, "timeLabel", time);
            Set(tablet, "recLabel", rec);
            Set(tablet, "cameraButtons", buttons);
            Set(tablet, "uiSource", uiSource);
        }

        static void BuildKeypad(GameObject root, AudioSource uiSource)
        {
            var center = new Vector2(0.5f, 0.5f);
            var keypadRoot = Stretch(root.transform, "Keypad");
            Backdrop(keypadRoot, 0.35f, 0.6f);
            var card = Card(keypadRoot, "Card", new Vector2(0f, -10f), new Vector2(520f, 820f));
            Label(card, "Title", "Сейф", 52, AmberText, center, new Vector2(0f, 352f), new Vector2(460f, 70f), TextAnchor.MiddleCenter, TitleFont);
            var screen = UIRect(card, "Screen", center, new Vector2(0f, 262f), new Vector2(400f, 96f));
            Rounded(screen, new Color(0.02f, 0.06f, 0.03f, 1f), false, 0.5f);
            var display = Label(screen, "Display", "_ _ _ _", 60, new Color(0.55f, 1f, 0.6f), center, Vector2.zero, new Vector2(380f, 90f), TextAnchor.MiddleCenter, BoldFont, false);
            var status = Label(card, "Status", "", 19, DimText, center, new Vector2(0f, 190f), new Vector2(480f, 50f), TextAnchor.MiddleCenter, ItalicFont);
            var keypad = root.AddComponent<KeypadUI>();
            for (int i = 0; i < 12; i++)
            {
                int col = i % 3, row = i / 3;
                var pos = new Vector2((col - 1) * 128f, 104f - row * 100f);
                if (i == 9) { MakeButton(card, "Clear", "Сброс", center, pos, new Vector2(116f, 86f), keypad.Clear, 24); continue; }
                if (i == 11) { MakeButton(card, "Enter", "ОК", center, pos, new Vector2(116f, 86f), keypad.Submit, 30); continue; }
                int digit = i == 10 ? 0 : i + 1;
                var button = MakeButton(card, "Digit" + digit, digit.ToString(), center, pos, new Vector2(116f, 86f), null, 40);
                UnityEventTools.AddIntPersistentListener(button.onClick, keypad.Press, digit);
            }
            MakeButton(card, "Close", "Отойти", center, new Vector2(0f, -336f), new Vector2(320f, 62f), keypad.Close);
            Set(keypad, "root", keypadRoot.gameObject);
            Set(keypad, "display", display);
            Set(keypad, "status", status);
            Set(keypad, "uiSource", uiSource);
        }

        static void BuildJournal(GameObject root, AudioSource uiSource)
        {
            var center = new Vector2(0.5f, 0.5f);
            var journalRoot = Stretch(root.transform, "Journal");
            Backdrop(journalRoot, 0.78f, 0.8f);
            var book = UIRect(journalRoot, "Book", center, Vector2.zero, new Vector2(1240f, 880f));
            book.gameObject.AddComponent<CanvasGroup>();
            book.gameObject.AddComponent<UIFadeIn>();
            var shadow = UIRect(book, "Shadow", center, new Vector2(0f, -14f), new Vector2(1300f, 940f));
            Rounded(shadow, new Color(0f, 0f, 0f, 0.5f), false, 2.5f);
            var cover = Stretch(book, "Cover");
            Rounded(cover, new Color(0.2f, 0.12f, 0.07f, 1f), false, 1.5f);
            var page = UIRect(book, "Page", center, Vector2.zero, new Vector2(1180f, 820f));
            Rounded(page, new Color(0.86f, 0.8f, 0.68f, 1f), false, 0.6f);
            var pageShade = Stretch(page, "Aging");
            SpriteImage(pageShade, VignetteSprite, new Color(0.45f, 0.3f, 0.15f, 0.35f));
            var ink = new Color(0.16f, 0.11f, 0.07f);
            Label(page, "Header", "ДНЕВНИК НОЧНОЙ СМЕНЫ", 20, new Color(0.45f, 0.33f, 0.2f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(1000f, 30f), TextAnchor.MiddleCenter, BoldFont, false);
            var rule = UIRect(page, "Rule", new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(900f, 2f));
            SpriteImage(rule, LineFadeSprite, new Color(0.45f, 0.2f, 0.1f, 0.5f));
            var title = Label(page, "Title", "", 40, new Color(0.45f, 0.1f, 0.06f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(1060f, 60f), TextAnchor.MiddleCenter, TitleFont, false);
            var body = Label(page, "Body", "", 28, ink, new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(1040f, 560f), TextAnchor.UpperLeft, SerifFont, false);
            body.lineSpacing = 1.12f;
            var counter = Label(page, "Counter", "", 20, new Color(0.4f, 0.3f, 0.2f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1000f, 30f), TextAnchor.MiddleCenter, ItalicFont, false);

            var journal = root.AddComponent<JournalUI>();
            MakeButton(page, "Prev", "‹", new Vector2(0f, 0f), new Vector2(30f, 20f), new Vector2(70f, 60f), journal.Previous, 40);
            MakeButton(page, "Next", "›", new Vector2(1f, 0f), new Vector2(-30f, 20f), new Vector2(70f, 60f), journal.Next, 40);
            Set(journal, "root", journalRoot.gameObject);
            Set(journal, "titleText", title);
            Set(journal, "bodyText", body);
            Set(journal, "counterText", counter);
            Set(journal, "uiSource", uiSource);
        }

        static GameObject BuildSettings(Transform parent, AudioSource uiSource, UnityAction back, bool inGame)
        {
            var center = new Vector2(0.5f, 0.5f);
            var settings = Stretch(parent, "SettingsPanel");
            Backdrop(settings, inGame ? 0.1f : 0.55f, inGame ? 0.35f : 0.7f);
            var box = Card(settings, "Box", new Vector2(0f, 10f), new Vector2(940f, 960f));
            Label(box, "Title", "Настройки", 58, AmberText, center, new Vector2(0f, 420f), new Vector2(800f, 80f), TextAnchor.MiddleCenter, TitleFont);
            Divider(box, "Line", center, new Vector2(0f, 376f), 560f);
            Label(box, "SectionA", "ЗВУК И ИЗОБРАЖЕНИЕ", 16, DimText, center, new Vector2(0f, 340f), new Vector2(760f, 24f), TextAnchor.MiddleLeft, BoldFont);
            var volume = MakeSlider(box, "Volume", "Громкость", new Vector2(0f, 292f), out Text volumeValue);
            var brightness = MakeSlider(box, "Brightness", "Яркость", new Vector2(0f, 228f), out Text brightnessValue);
            var sensitivity = MakeSlider(box, "Sensitivity", "Мышь", new Vector2(0f, 164f), out Text sensitivityValue);
            var quality = MakeSlider(box, "Quality", "Графика", new Vector2(0f, 100f), out Text qualityValue);
            quality.wholeNumbers = true;
            quality.minValue = 0f;
            quality.maxValue = 2f;
            qualityValue.rectTransform.sizeDelta = new Vector2(150f, 44f);
            Label(box, "SectionC", "ИГРА", 16, DimText, center, new Vector2(0f, 50f), new Vector2(760f, 24f), TextAnchor.MiddleLeft, BoldFont);
            var difficulty = MakeSlider(box, "Difficulty", "Сложность", new Vector2(0f, 4f), out Text difficultyValue);
            difficulty.wholeNumbers = true;
            difficulty.maxValue = 2f;
            difficultyValue.rectTransform.sizeDelta = new Vector2(150f, 44f);
            var language = MakeSlider(box, "Language", "Язык", new Vector2(0f, -60f), out Text languageValue);
            language.wholeNumbers = true;
            language.maxValue = 1f;
            languageValue.rectTransform.sizeDelta = new Vector2(150f, 44f);
            Label(box, "SectionB", "ЭКРАН", 16, DimText, center, new Vector2(0f, -112f), new Vector2(760f, 24f), TextAnchor.MiddleLeft, BoldFont);
            var fullscreen = MakeSwitch(box, "Fullscreen", "Полный экран", new Vector2(0f, -160f));
            var retro = MakeSwitch(box, "Retro", "Ретро-фильтр (крупные пиксели)", new Vector2(0f, -222f));
            MakeButton(box, "Back", "Назад", center, new Vector2(0f, -400f), new Vector2(360f, 62f), back);

            var comp = box.gameObject.AddComponent<SettingsPanel>();
            Set(comp, "volume", volume);
            Set(comp, "brightness", brightness);
            Set(comp, "sensitivity", sensitivity);
            Set(comp, "volumeValue", volumeValue);
            Set(comp, "brightnessValue", brightnessValue);
            Set(comp, "sensitivityValue", sensitivityValue);
            Set(comp, "quality", quality);
            Set(comp, "qualityValue", qualityValue);
            Set(comp, "difficulty", difficulty);
            Set(comp, "difficultyValue", difficultyValue);
            Set(comp, "language", language);
            Set(comp, "languageValue", languageValue);
            Set(comp, "retro", retro);
            Set(comp, "fullscreen", fullscreen);
            Set(comp, "uiSource", uiSource);
            return settings.gameObject;
        }

        static void BuildPause(GameObject root, AudioSource uiSource)
        {
            var center = new Vector2(0.5f, 0.5f);
            var pauseRoot = Stretch(root.transform, "Pause");
            var pause = root.AddComponent<PauseMenu>();

            var main = Stretch(pauseRoot, "MainPanel");
            Backdrop(main, 0.6f, 0.85f);
            var card = Card(main, "Card", Vector2.zero, new Vector2(560f, 720f));
            Label(card, "Title", "Пауза", 66, AmberText, center, new Vector2(0f, 292f), new Vector2(500f, 90f), TextAnchor.MiddleCenter, TitleFont);
            Label(card, "Subtitle", "смена ещё не окончена", 22, DimText, center, new Vector2(0f, 240f), new Vector2(500f, 30f), TextAnchor.MiddleCenter, ItalicFont);
            Divider(card, "Line", center, new Vector2(0f, 212f), 380f);
            var items = new (string name, string text, UnityAction action)[]
            {
                ("Resume", "Продолжить", pause.Resume),
                ("Journal", "Дневник", pause.OpenJournal),
                ("Settings", "Настройки", pause.ShowSettings),
                ("Controls", "Управление", pause.ShowControls),
                ("MainMenu", "Главное меню", pause.ToMainMenu),
                ("Quit", "Выход", pause.Quit),
            };
            for (int i = 0; i < items.Length; i++)
                MakeButton(card, items[i].name, items[i].text, center, new Vector2(0f, 140f - i * 80f), new Vector2(420f, 62f), items[i].action);

            var settings = BuildSettings(pauseRoot, uiSource, pause.ShowMain, true);

            var controls = Stretch(pauseRoot, "ControlsPanel");
            Backdrop(controls, 0.6f, 0.85f);
            var ccard = Card(controls, "Card", Vector2.zero, new Vector2(1040f, 920f));
            Label(ccard, "Title", "Управление", 58, AmberText, center, new Vector2(0f, 395f), new Vector2(800f, 80f), TextAnchor.MiddleCenter, TitleFont);
            Divider(ccard, "Line", center, new Vector2(0f, 350f), 560f);
            var bindings = new[,]
            {
                { "W A S D", "Левый стик", "движение" },
                { "Мышь", "Правый стик", "осмотреться" },
                { "Shift", "LB / L3", "бег (громко, тратит выносливость)" },
                { "C", "R3", "присесть (тихо)" },
                { "E", "A", "действие, спрятаться в шкаф" },
                { "E / Пробел / ЛКМ", "A", "дальше в диалоге" },
                { "F", "X", "фонарик" },
                { "Q", "Y", "съесть зёрна" },
                { "J", "↑", "дневник (A / D — листать)" },
                { "Tab", "View", "планшет с камерами" },
                { "1–9, A / D", "LB / RB", "переключить камеру" },
                { "Esc", "Start / B", "пауза, закрыть планшет" },
            };
            Label(ccard, "HeadKeys", "КЛАВИАТУРА", 15, DimText, center, new Vector2(-330f, 318f), new Vector2(220f, 24f), TextAnchor.MiddleCenter, BoldFont);
            Label(ccard, "HeadPad", "ГЕЙМПАД", 15, DimText, center, new Vector2(-120f, 318f), new Vector2(200f, 24f), TextAnchor.MiddleCenter, BoldFont);
            for (int i = 0; i < bindings.GetLength(0); i++)
            {
                float y = 280f - i * 52f;
                for (int col = 0; col < 2; col++)
                {
                    string keyName = bindings[i, col];
                    float w = Mathf.Min(30f + keyName.Length * 13f, 200f);
                    var chip = UIRect(ccard, (col == 0 ? "Key" : "Pad") + i, center, new Vector2(col == 0 ? -330f : -120f, y), new Vector2(w, 40f));
                    Rounded(chip, new Color(1f, 0.7f, 0.35f, col == 0 ? 0.12f : 0.07f), false, 0.5f);
                    var chipLine = Stretch(chip, "Border");
                    SpriteImage(chipLine, RoundLineSprite, new Color(1f, 0.7f, 0.35f, 0.35f), false, 0.5f);
                    Label(chip, "Text", keyName, 20, AmberText, center, Vector2.zero, new Vector2(w, 40f), TextAnchor.MiddleCenter, BoldFont, false);
                }
                Label(ccard, "Action" + i, bindings[i, 2], 25, TextColor, center, new Vector2(250f, y), new Vector2(500f, 48f), TextAnchor.MiddleLeft);
            }
            MakeButton(ccard, "Back", "Назад", center, new Vector2(0f, -385f), new Vector2(360f, 62f), pause.ShowMain);

            Set(pause, "pauseRoot", pauseRoot.gameObject);
            Set(pause, "mainPanel", main.gameObject);
            Set(pause, "settingsPanel", settings);
            Set(pause, "controlsPanel", controls.gameObject);
            Set(pause, "uiSource", uiSource);
        }

        static void BuildEndScreen(GameObject root)
        {
            var center = new Vector2(0.5f, 0.5f);
            var endRoot = Stretch(root.transform, "EndScreen");
            var bg = UIImage(endRoot, Color.black, true);
            var vignette = Stretch(endRoot, "Vignette");
            SpriteImage(vignette, VignetteSprite, new Color(0f, 0f, 0f, 0.9f));
            var end = root.AddComponent<EndScreen>();
            var content = Stretch(endRoot, "Content");
            content.gameObject.AddComponent<CanvasGroup>();
            var fade = content.gameObject.AddComponent<UIFadeIn>();
            Set(fade, "seconds", 1.4f);
            var title = Label(content, "Title", "", 76, AmberText, center, new Vector2(0f, 390f), new Vector2(1600f, 110f), TextAnchor.MiddleCenter, TitleFont);
            Divider(content, "Line", center, new Vector2(0f, 326f), 700f);
            var body = Label(content, "Body", "", 29, TextColor, center, new Vector2(0f, 50f), new Vector2(1500f, 520f), TextAnchor.MiddleCenter, SerifFont);
            body.lineSpacing = 1.12f;
            var retry = MakeButton(endRoot, "Retry", "Повторить главу", center, new Vector2(0f, -280f), new Vector2(420f, 64f), end.Retry);
            MakeButton(endRoot, "MainMenu", "Главное меню", center, new Vector2(0f, -364f), new Vector2(420f, 64f), end.ToMainMenu);
            Set(end, "root", endRoot.gameObject);
            Set(end, "background", bg);
            Set(end, "title", title);
            Set(end, "body", body);
            Set(end, "retryButton", retry.gameObject);
        }

        static void BuildMainMenuUI(Transform sceneRoot)
        {
            CreateUISprites();
            MakeCanvas("MenuUI", 10, out GameObject root);
            root.transform.SetParent(sceneRoot, false);
            var uiSource = Audio2D(root.transform, "Audio_UI");
            var menu = root.AddComponent<MainMenu>();
            var left = new Vector2(0f, 0.5f);
            var center = new Vector2(0.5f, 0.5f);

            var vignette = Stretch(root.transform, "Vignette");
            SpriteImage(vignette, VignetteSprite, new Color(0f, 0f, 0f, 0.75f));

            var main = Stretch(root.transform, "MainPanel");
            main.gameObject.AddComponent<CanvasGroup>();
            var mainFade = main.gameObject.AddComponent<UIFadeIn>();
            Set(mainFade, "seconds", 1.2f);
            var shade = UIRect(main, "Shade", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1150f, 0f));
            shade.anchorMin = new Vector2(0f, 0f);
            shade.anchorMax = new Vector2(0f, 1f);
            SpriteImage(shade, GradientHSprite, new Color(Ink.r, Ink.g, Ink.b, 0.94f));
            var title = Label(main, "Title", "ПОСЛЕДНИЙ\n<color=#ffad4d>ЗАКАЗ</color>", 112, new Color(0.95f, 0.9f, 0.8f), left, new Vector2(120f, 260f), new Vector2(900f, 260f), TextAnchor.MiddleLeft, TitleFont);
            title.lineSpacing = 0.85f;
            Divider(main, "Line", left, new Vector2(80f, 118f), 520f, 0.7f);
            Label(main, "Subtitle", "ночная смена · «Чёрная арабика» · три концовки", 26, DimText, left, new Vector2(124f, 84f), new Vector2(800f, 40f), TextAnchor.MiddleLeft, ItalicFont);
            var items = new (string name, string text, UnityAction action)[]
            {
                ("Continue", "Продолжить смену", menu.ContinueGame),
                ("Start", "Новая смена", menu.StartGame),
                ("Settings", "Настройки", menu.ShowSettings),
                ("Credits", "Титры", menu.ShowCredits),
                ("Quit", "Выход", menu.Quit),
            };
            var menuButtons = new GameObject[items.Length];
            for (int i = 0; i < items.Length; i++)
                menuButtons[i] = MakeButton(main, items[i].name, items[i].text, left, new Vector2(120f, 20f - i * 74f), new Vector2(420f, 62f), items[i].action, 28, true, TextAnchor.MiddleLeft).gameObject;
            Set(menu, "continueButton", menuButtons[0]);
            var endings = Label(main, "Endings", "", 22, AmberText, left, new Vector2(124f, -348f), new Vector2(600f, 32f), TextAnchor.MiddleLeft, BoldFont);
            Label(main, "Footer", "Маулет Алихан · 2026 · PEGI 16 (вымышленные наркотики, насилие)", 19, DimText,
                new Vector2(0f, 0f), new Vector2(120f, 40f), new Vector2(1000f, 30f), TextAnchor.LowerLeft);

            var settings = BuildSettings(root.transform, uiSource, menu.BackToMain, false);

            var credits = Stretch(root.transform, "CreditsPanel");
            Backdrop(credits, 0.75f, 0.85f);
            var ccard = Card(credits, "Card", Vector2.zero, new Vector2(1560f, 960f));
            Label(ccard, "Header", "Титры", 58, AmberText, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(800f, 80f), TextAnchor.MiddleCenter, TitleFont);
            Divider(ccard, "Line", new Vector2(0.5f, 1f), new Vector2(0f, -112f), 560f);
            var creditsText = Label(ccard, "Text", "", 22, TextColor, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1440f, 700f), TextAnchor.UpperCenter, SerifFont);
            creditsText.lineSpacing = 1.08f;
            MakeButton(ccard, "Back", "Назад", new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(360f, 62f), menu.BackToMain);

            Set(menu, "mainPanel", main.gameObject);
            Set(menu, "creditsPanel", credits.gameObject);
            Set(menu, "settingsPanel", settings);
            Set(menu, "creditsText", creditsText);
            Set(menu, "creditsFile", LoadOrNull<TextAsset>(Root + "/UI/Credits.txt"));
            Set(menu, "uiSource", uiSource);
            Set(menu, "endingsText", endings);

            Set(menu, "intro", BuildIntro(root));
        }

        static IntroScreen BuildIntro(GameObject root)
        {
            var center = new Vector2(0.5f, 0.5f);
            var intro = Stretch(root.transform, "Intro");
            UIImage(intro, Ink, true);
            var introVignette = Stretch(intro, "Vignette");
            SpriteImage(introVignette, VignetteSprite, new Color(0f, 0f, 0f, 1f));
            var introGroup = intro.gameObject.AddComponent<CanvasGroup>();
            var introBody = Label(intro, "Body", "", 36, TextColor, center, new Vector2(0f, 40f), new Vector2(1300f, 600f), TextAnchor.MiddleLeft, SerifFont);
            introBody.lineSpacing = 1.18f;
            var introHint = Label(intro, "Hint", "Пробел — дальше · Esc — пропустить", 20, DimText, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1000f, 30f), TextAnchor.MiddleCenter, BoldFont);
            var introComp = root.AddComponent<IntroScreen>();
            Set(introComp, "root", intro.gameObject);
            Set(introComp, "group", introGroup);
            Set(introComp, "body", introBody);
            Set(introComp, "hint", introHint);
            return introComp;
        }
    }
}
