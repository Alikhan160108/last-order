using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace LastOrder.EditorTools
{
    /// <summary>
    /// Генератор проекта: меню «Last Order → Собрать сцены».
    /// Создаёт материалы, временные модели персонажей с анимациями, интерфейс и все 3 сцены
    /// (меню, зал, подвал) из примитивов Unity — это «серый» прототип уровня (graybox).
    /// ВНИМАНИЕ: повторный запуск перезаписывает сцены и всё в Assets/_Project/Generated.
    /// Свои модели, звуки и текстуры клади в другие папки (Models, Audio, Materials).
    /// Разделён на несколько файлов: Characters, UI, Levels, Build.
    /// </summary>
    public static partial class LastOrderBuilder
    {
        const string Root = "Assets/_Project";
        const string Gen = Root + "/Generated";
        const string ScenesDir = Root + "/Scenes";

        // Слои (Project Settings → Tags and Layers)
        public const int LayerPlayerBody = 6; // тело Саши: видно только на камерах
        public const int LayerCCTVOnly = 7;   // монстр: видно только на камерах
        public const int LayerPickup = 8;     // собираемые предметы
        public const int LayerPlayer = 9;     // капсула игрока

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        [MenuItem("Last Order/Собрать сцены (перезаписать)")]
        static void BuildAllMenu()
        {
            if (!EditorUtility.DisplayDialog("Last Order",
                    "Пересоздать сцены, префабы и материалы в Generated?\nРучные правки в сценах будут потеряны.",
                    "Собрать", "Отмена")) return;
            BuildAll();
        }

        /// <summary>Точка входа и для меню, и для batchmode (-executeMethod LastOrder.EditorTools.LastOrderBuilder.BuildAll).</summary>
        public static void BuildAll()
        {
            EnsureFolders();
            SetupProjectSettings();
            CreateMaterials();
            CreateAudioLibrary();
            CreateVolumeProfiles();
            CreateCharacters();
            CreateGameplayUIPrefab();

            BuildMainMenuScene();
            BuildCafeScene();
            BuildBasementScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenesDir + "/" + Scenes.MainMenu + ".unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/" + Scenes.Cafe + ".unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/" + Scenes.Basement + ".unity", true),
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(ScenesDir + "/" + Scenes.MainMenu + ".unity");
            Debug.Log("LAST ORDER: сцены собраны.");
        }

        // ------------------------------------------------------------------ настройки проекта

        static void EnsureFolders()
        {
            foreach (var dir in new[] { Gen, Gen + "/Materials", Gen + "/Animations", Gen + "/Prefabs", Gen + "/Settings", Gen + "/NavMesh", Root + "/Resources" })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        static void SetupProjectSettings()
        {
            // Слои
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            layers.GetArrayElementAtIndex(LayerPlayerBody).stringValue = "PlayerBody";
            layers.GetArrayElementAtIndex(LayerCCTVOnly).stringValue = "CCTVOnly";
            layers.GetArrayElementAtIndex(LayerPickup).stringValue = "Pickup";
            layers.GetArrayElementAtIndex(LayerPlayer).stringValue = "Player";
            tagManager.ApplyModifiedPropertiesWithoutUndo();

            // Игрок
            PlayerSettings.productName = "Последний заказ";
            PlayerSettings.companyName = "Maulet Alikhan";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;

            // URP: без MSAA — ступенчатые края как на PS1
            foreach (var asset in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(asset);
                if (urp == null) continue;
                urp.msaaSampleCount = 1;
                EditorUtility.SetDirty(urp);
            }
        }

        // ------------------------------------------------------------------ материалы

        static void CreateMaterials()
        {
            materials.Clear();
            // Окружение
            Lit("FloorCafe", 0.20f, 0.18f, 0.17f);
            Lit("FloorTile", 0.30f, 0.30f, 0.31f);
            Lit("FloorBasement", 0.16f, 0.16f, 0.17f);
            Lit("WallCafe", 0.34f, 0.32f, 0.30f);
            Lit("WallKitchen", 0.40f, 0.42f, 0.42f);
            Lit("WallBasement", 0.26f, 0.19f, 0.17f);
            Lit("Ceiling", 0.14f, 0.14f, 0.15f);
            Lit("Wood", 0.33f, 0.21f, 0.12f);
            Lit("WoodDark", 0.17f, 0.10f, 0.06f);
            Lit("Metal", 0.45f, 0.47f, 0.50f);
            Lit("MetalDark", 0.14f, 0.14f, 0.16f);
            Lit("Rust", 0.35f, 0.18f, 0.09f);
            Lit("Fabric", 0.26f, 0.11f, 0.11f);
            Lit("Marble", 0.58f, 0.58f, 0.56f);
            Lit("Glass", 0.04f, 0.06f, 0.09f);
            Lit("Door", 0.24f, 0.15f, 0.09f);
            Lit("Sack", 0.36f, 0.30f, 0.20f);
            Lit("Cardboard", 0.42f, 0.32f, 0.20f);
            Lit("Poster", 0.45f, 0.12f, 0.08f);
            Lit("Plant", 0.10f, 0.22f, 0.10f);
            Lit("Ceramic", 0.88f, 0.87f, 0.84f);
            // Предметы
            Lit("Paper", 0.85f, 0.81f, 0.68f);
            Lit("BeansBag", 0.12f, 0.07f, 0.04f);
            Lit("Label", 0.70f, 0.55f, 0.20f);
            Lit("Water", 0.35f, 0.55f, 0.75f);
            Lit("Brass", 0.78f, 0.62f, 0.28f);
            // Персонажи
            Lit("Skin", 0.72f, 0.57f, 0.47f);
            Lit("Shirt", 0.82f, 0.82f, 0.78f);
            Lit("Apron", 0.10f, 0.20f, 0.17f);
            Lit("Pants", 0.14f, 0.14f, 0.19f);
            Lit("Hair", 0.13f, 0.08f, 0.06f);
            Lit("GuestCoat", 0.32f, 0.27f, 0.22f);
            Lit("MonsterSkin", 0.36f, 0.34f, 0.31f);
            Lit("MonsterDark", 0.07f, 0.05f, 0.05f);
            // Светящиеся (Unlit)
            Unlit("GlowAmber", 1.00f, 0.62f, 0.15f);
            Unlit("LedRed", 1.00f, 0.08f, 0.05f);
            Unlit("LedGreen", 0.20f, 1.00f, 0.35f);
            Unlit("BulbWarm", 1.00f, 0.86f, 0.62f);
            Unlit("BulbCold", 0.55f, 0.70f, 1.00f);
            Unlit("BoilerFire", 1.00f, 0.35f, 0.10f);

            // Материал картинки камер (кастомный UI-шейдер)
            var cctv = new Material(Shader.Find("LastOrder/UI/CCTV")) { name = "CCTV" };
            SaveMaterial(cctv, "CCTV");
        }

        static Material Lit(string name, float r, float g, float b)
        {
            // Simple Lit (Ламберт) ближе к освещению старых консолей, чем PBR Lit.
            var m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { name = name };
            m.SetColor("_BaseColor", new Color(r, g, b));
            m.SetColor("_SpecColor", Color.black);
            m.SetFloat("_Smoothness", 0.05f);
            return SaveMaterial(m, name);
        }

        static Material Unlit(string name, float r, float g, float b)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
            m.SetColor("_BaseColor", new Color(r, g, b));
            return SaveMaterial(m, name);
        }

        static Material SaveMaterial(Material m, string name)
        {
            string path = $"{Gen}/Materials/M_{name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            materials[name] = m;
            return m;
        }

        static Material M(string name) => materials.TryGetValue(name, out var m) ? m : throw new Exception("Нет материала " + name);

        // ------------------------------------------------------------------ звук и пост-эффекты

        static void CreateAudioLibrary()
        {
            // Не перезаписываем: в этом ассете хранятся звуки, которые назначил автор.
            const string path = Root + "/Resources/AudioLibrary.asset";
            if (AssetDatabase.LoadAssetAtPath<AudioLibrary>(path) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<AudioLibrary>(), path);
        }

        static VolumeProfile moodProfile, caffeineProfile, overdoseProfile;

        static void CreateVolumeProfiles()
        {
            moodProfile = Profile("VP_Mood", p =>
            {
                var color = p.Add<ColorAdjustments>();
                color.saturation.Override(-35f);
                color.contrast.Override(18f);
                color.colorFilter.Override(new Color(0.85f, 0.93f, 1f));
                color.postExposure.Override(0.2f);
                p.Add<Vignette>().intensity.Override(0.38f);
                var grain = p.Add<FilmGrain>();
                grain.type.Override(FilmGrainLookup.Medium3);
                grain.intensity.Override(0.45f);
                p.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            });
            caffeineProfile = Profile("VP_Caffeine", p =>
            {
                p.Add<ChromaticAberration>().intensity.Override(0.7f);
                p.Add<LensDistortion>().intensity.Override(-0.25f);
                var color = p.Add<ColorAdjustments>();
                color.saturation.Override(25f);
                color.colorFilter.Override(new Color(1f, 0.9f, 0.75f));
            });
            overdoseProfile = Profile("VP_Overdose", p =>
            {
                var color = p.Add<ColorAdjustments>();
                color.colorFilter.Override(new Color(1f, 0.45f, 0.4f));
                color.contrast.Override(40f);
                var v = p.Add<Vignette>();
                v.intensity.Override(0.6f);
                v.color.Override(new Color(0.4f, 0f, 0f));
                p.Add<LensDistortion>().intensity.Override(-0.5f);
            });
        }

        static VolumeProfile Profile(string name, Action<VolumeProfile> fill)
        {
            string path = $"{Gen}/Settings/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            fill(profile);
            foreach (var component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static Volume AddVolume(Transform parent, string name, VolumeProfile profile, float weight, int priority)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            volume.weight = weight;
            volume.priority = priority;
            return volume;
        }

        // ------------------------------------------------------------------ общие помощники

        /// <summary>Записать значение в [SerializeField]-поле компонента по имени.</summary>
        static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new Exception($"{target.GetType().Name}.{field} не найдено");
            switch (value)
            {
                case null: p.objectReferenceValue = null; break;
                case Object o: p.objectReferenceValue = o; break;
                case Object[] arr:
                    p.arraySize = arr.Length;
                    for (int i = 0; i < arr.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
                    break;
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
                case Color c: p.colorValue = c; break;
                case Vector3 v: p.vector3Value = v; break;
                case Enum e: p.intValue = Convert.ToInt32(e); break;
                case LayerMask mask: p.intValue = mask.value; break;
                default: throw new Exception("Неподдерживаемый тип " + value.GetType());
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Group(Transform parent, string name, Vector3 position = default)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go;
        }

        /// <summary>Примитив Unity с материалом. collider=false — убрать коллайдер (декор, части тела).</summary>
        static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale,
            Material material, bool collider = true, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, string material,
            bool collider = true, float yaw = 0f) =>
            Prim(PrimitiveType.Cube, parent, name, position, size, M(material), collider, new Vector3(0f, yaw, 0f));

        static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        static AudioSource Audio3D(Transform parent, string name, float maxDistance = 20f, float minDistance = 1f)
        {
            var go = Group(parent, name);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            return s;
        }

        static AudioSource Audio2D(Transform parent, string name)
        {
            var go = Group(parent, name);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        static Light PointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = Group(parent, name, position);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        static T LoadOrNull<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
    }
}
