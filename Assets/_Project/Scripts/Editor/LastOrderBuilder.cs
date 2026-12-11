using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        const string Root = "Assets/_Project";
        const string Gen = Root + "/Generated";
        const string ScenesDir = Root + "/Scenes";

        public const int LayerPlayerBody = 6;
        public const int LayerCCTVOnly = 7;
        public const int LayerPickup = 8;
        public const int LayerPlayer = 9;

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        [MenuItem("Last Order/Собрать сцены (перезаписать)")]
        static void BuildAllMenu()
        {
            if (!EditorUtility.DisplayDialog("Last Order",
                    "Пересоздать сцены, префабы и материалы в Generated?\nРучные правки в сценах будут потеряны.",
                    "Собрать", "Отмена")) return;
            BuildAll();
        }

        public static void BuildAll()
        {
            EnsureFolders();
            SetupProjectSettings();
            SetupRendering();
            SetupPropMaterials();
            ResetSlabMeshes();
            CreateMaterials();
            CreateFxAssets();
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

        static void EnsureFolders()
        {
            foreach (var dir in new[] { Gen, Gen + "/Materials", Gen + "/Materials/Props", Gen + "/Meshes", Gen + "/Animations", Gen + "/Prefabs", Gen + "/Settings", Gen + "/NavMesh", Root + "/Resources" })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        static void SetupProjectSettings()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            layers.GetArrayElementAtIndex(LayerPlayerBody).stringValue = "PlayerBody";
            layers.GetArrayElementAtIndex(LayerCCTVOnly).stringValue = "CCTVOnly";
            layers.GetArrayElementAtIndex(LayerPickup).stringValue = "Pickup";
            layers.GetArrayElementAtIndex(LayerPlayer).stringValue = "Player";
            layers.GetArrayElementAtIndex(3).stringValue = "NoCCTV";
            tagManager.ApplyModifiedPropertiesWithoutUndo();

            PlayerSettings.productName = "Последний заказ";
            PlayerSettings.companyName = "Maulet Alikhan";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.stripUnusedMeshComponents = true;
        }

        const string PcAsset = "Assets/Settings/PC_RPAsset.asset";
        const string PcRenderer = "Assets/Settings/PC_Renderer.asset";

        static void SetupRendering()
        {
            foreach (var asset in new[] { PcAsset, "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(asset);
                if (urp == null) continue;
                var so = new SerializedObject(urp);
                SetProp(so, "m_RequireDepthTexture", 1);
                SetProp(so, "m_RequireOpaqueTexture", 0);
                SetProp(so, "m_MSAA", 1);
                SetProp(so, "m_SupportsHDR", 1);
                SetProp(so, "m_RenderScale", 1f);
                SetProp(so, "m_MainLightShadowsSupported", 0);
                SetProp(so, "m_AdditionalLightsRenderingMode", 1);
                SetProp(so, "m_AdditionalLightShadowsSupported", 1);
                SetProp(so, "m_AdditionalLightsShadowmapResolution", 4096);
                SetProp(so, "m_AdditionalLightsShadowResolutionTierLow", 256);
                SetProp(so, "m_AdditionalLightsShadowResolutionTierMedium", 512);
                SetProp(so, "m_AdditionalLightsShadowResolutionTierHigh", 1024);
                SetProp(so, "m_ShadowDistance", 24f);
                SetProp(so, "m_ShadowCascadeCount", 1);
                SetProp(so, "m_SoftShadowsSupported", 1);
                SetProp(so, "m_SoftShadowQuality", 2);
                SetProp(so, "m_ColorGradingMode", 1);
                SetProp(so, "m_ColorGradingLutSize", 32);
                SetProp(so, "m_GPUResidentDrawerMode", 0);
                SetProp(so, "m_UseAdaptivePerformance", 0);
                SetProp(so, "m_SupportsDynamicBatching", 0);
                SetProp(so, "m_UseSRPBatcher", 1);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
            }

            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRenderer);
            if (data == null) return;
            var shader = Shader.Find("LastOrder/RetroPost");
            var retroMat = new Material(shader) { name = "RetroPost" };
            retroMat.SetFloat("_ColorLevels", 26f);
            retroMat.SetFloat("_DitherStrength", 1f);
            retroMat.SetFloat("_Scanlines", 0.05f);
            SaveMaterial(retroMat, "RetroPost");

            foreach (var f in data.rendererFeatures.ToArray())
            {
                if (f == null || f.name != "RetroPost") continue;
                data.rendererFeatures.Remove(f);
                AssetDatabase.RemoveObjectFromAsset(f);
                Object.DestroyImmediate(f, true);
            }
            var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = "RetroPost";
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.Color;
            feature.passMaterial = retroMat;
            feature.passIndex = 0;
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            var dso = new SerializedObject(data);
            var map = dso.FindProperty("m_RendererFeatureMap");
            map.arraySize = data.rendererFeatures.Count;
            for (int i = 0; i < data.rendererFeatures.Count; i++)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.rendererFeatures[i], out string _, out long id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            dso.ApplyModifiedPropertiesWithoutUndo();

            foreach (var f in data.rendererFeatures)
            {
                if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var fso = new SerializedObject(f);
                SetProp(fso, "m_Settings.Intensity", 1.1f);
                SetProp(fso, "m_Settings.Radius", 0.22f);
                SetProp(fso, "m_Settings.DirectLightingStrength", 0.15f);
                SetProp(fso, "m_Settings.Downsample", 1);
                SetProp(fso, "m_Settings.AfterOpaque", 0);
                fso.ApplyModifiedPropertiesWithoutUndo();
                f.SetActive(true);
            }
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        static void SetProp(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning("LAST ORDER: нет свойства " + name); return; }
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: p.boolValue = value > 0.5f; break;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Enum: p.intValue = Mathf.RoundToInt(value); break;
                default: p.floatValue = value; break;
            }
        }

        static void CreateMaterials()
        {
            materials.Clear();
            var warmWhite = new Color(0.95f, 0.92f, 0.88f);
            Surface("FloorCafe", "herringbone_parquet", 2.2f, new Color(0.8f, 0.72f, 0.65f), 0.7f);
            Surface("FloorTile", "worn_tile_floor", 1.6f, new Color(0.85f, 0.85f, 0.82f), 0.8f);
            Surface("FloorBasement", "concrete_floor_worn_001", 3f, new Color(0.62f, 0.6f, 0.58f), 0.6f);
            Surface("Carpet", "dirty_carpet", 1.5f, new Color(0.7f, 0.45f, 0.4f), 0.2f);
            Surface("WallCafe", "plastered_wall_04", 2.5f, new Color(0.75f, 0.62f, 0.52f), 0.4f);
            Surface("WallPanel", "wooden_panels", 1.6f, new Color(0.62f, 0.5f, 0.42f), 0.6f);
            Surface("WallKitchen", "square_tiled_wall", 1.2f, new Color(0.8f, 0.86f, 0.82f), 0.9f);
            Surface("WallCorridor", "peeling_painted_wall", 2.5f, new Color(0.62f, 0.7f, 0.66f), 0.5f);
            Surface("WallBasement", "worn_brick_wall", 2.2f, new Color(0.55f, 0.48f, 0.45f), 0.5f);
            Surface("WallPlasterGrey", "grey_plaster_02", 2.5f, new Color(0.55f, 0.55f, 0.55f), 0.5f);
            Surface("Ceiling", "white_plaster_02", 2.5f, new Color(0.48f, 0.46f, 0.44f), 0.3f);
            Surface("CeilingBasement", "rough_concrete", 2.5f, new Color(0.4f, 0.4f, 0.4f), 0.4f);
            Surface("Wood", "wood_cabinet_worn_long", 1.4f, new Color(0.85f, 0.78f, 0.72f), 0.7f);
            Surface("WoodDark", "dark_wood", 1.4f, warmWhite, 0.7f);
            Surface("WoodWorn", "wood_table_worn", 1.4f, warmWhite, 0.7f);
            Surface("Marble", "marble_01", 1.4f, new Color(0.9f, 0.88f, 0.86f), 1f);
            Surface("Metal", "metal_plate", 1.2f, new Color(0.8f, 0.8f, 0.82f), 1f);
            Surface("MetalDark", "metal_plate", 1.2f, new Color(0.25f, 0.25f, 0.27f), 0.9f);
            Surface("Shutter", "painted_metal_shutter", 1.6f, new Color(0.7f, 0.7f, 0.7f), 0.8f);
            Surface("Rust", "rusty_metal_02", 1.2f, warmWhite, 0.9f);
            Surface("Sack", "hessian_230", 0.5f, new Color(0.85f, 0.75f, 0.6f), 0.4f);
            Surface("Door", "rough_pine_door", 2.2f, new Color(0.75f, 0.62f, 0.52f), 0.6f);

            Lit("Fabric", 0.26f, 0.11f, 0.11f);
            Lit("Cardboard", 0.42f, 0.32f, 0.20f);
            Lit("Poster", 0.45f, 0.12f, 0.08f);
            Lit("Ceramic", 0.88f, 0.87f, 0.84f, 0.7f);
            Lit("Paper", 0.85f, 0.81f, 0.68f);
            Lit("BeansBag", 0.12f, 0.07f, 0.04f, 0.3f);
            Lit("Label", 0.70f, 0.55f, 0.20f);
            Lit("Water", 0.35f, 0.55f, 0.75f, 0.9f);
            Lit("Brass", 0.78f, 0.62f, 0.28f, 0.8f, 1f);
            Lit("Coffee", 0.05f, 0.025f, 0.01f, 0.95f);
            Lit("Ash", 0.32f, 0.31f, 0.3f, 0.05f);
            Lit("Blanket", 0.3f, 0.12f, 0.1f, 0.05f);
            Lit("Skin", 0.72f, 0.57f, 0.47f, 0.3f);
            Lit("Hair", 0.12f, 0.08f, 0.06f, 0.3f);
            Lit("HairGrey", 0.5f, 0.49f, 0.47f, 0.25f);
            Lit("Eyes", 0.03f, 0.03f, 0.03f, 0.8f);
            Lit("GuestCoat", 0.22f, 0.19f, 0.16f);
            Lit("MonsterSkin", 0.34f, 0.33f, 0.31f, 0.55f);
            Lit("MonsterDark", 0.05f, 0.04f, 0.04f, 0.4f);
            Lit("Shadow", 0f, 0f, 0f, 0f);
            Lit("Street", 0.05f, 0.06f, 0.08f, 0.9f);
            Lit("Asphalt", 0.06f, 0.06f, 0.07f, 0.95f);

            var glass = new Material(LitShader) { name = "Glass" };
            glass.SetColor("_BaseColor", new Color(0.35f, 0.45f, 0.55f, 0.18f));
            glass.SetFloat("_Smoothness", 0.98f);
            SetOpaque(glass);
            SetTransparent(glass, 0.16f);
            SaveMaterial(glass, "Glass");

            Unlit("GlowAmber", 1.00f, 0.62f, 0.15f);
            Emissive("LedRed", new Color(1f, 0.08f, 0.05f), 4f);
            Emissive("LedGreen", new Color(0.2f, 1f, 0.35f), 3f);
            Emissive("BulbWarm", new Color(1f, 0.8f, 0.55f), 6f);
            Emissive("BulbCold", new Color(0.7f, 0.85f, 1f), 5f);
            Emissive("BoilerFire", new Color(1f, 0.35f, 0.1f), 5f);
            Emissive("Screen", new Color(0.55f, 0.6f, 0.65f), 1.5f);
            Emissive("ExitSign", new Color(0.2f, 1f, 0.35f), 4f);
            Emissive("NightSky", new Color(0.05f, 0.08f, 0.14f), 1f);
            Emissive("StreetGlow", new Color(1f, 0.6f, 0.3f), 3f);
            Emissive("Neon", new Color(1f, 0.25f, 0.12f), 5f);

            var cctv = new Material(Shader.Find("LastOrder/UI/CCTV")) { name = "CCTV" };
            SaveMaterial(cctv, "CCTV");
        }

        static Mesh coneMesh;

        static void CreateFxAssets()
        {
            var cone = new Material(Shader.Find("LastOrder/LightCone")) { name = "ConeWarm" };
            cone.SetColor("_Color", new Color(1f, 0.82f, 0.6f));
            cone.SetFloat("_Intensity", 0.1f);
            SaveMaterial(cone, "ConeWarm");
            var coneCold = new Material(cone) { name = "ConeCold" };
            coneCold.SetColor("_Color", new Color(0.6f, 0.75f, 1f));
            coneCold.SetFloat("_Intensity", 0.08f);
            SaveMaterial(coneCold, "ConeCold");
            var coneStreet = new Material(cone) { name = "ConeStreet" };
            coneStreet.SetColor("_Color", new Color(1f, 0.65f, 0.35f));
            coneStreet.SetFloat("_Intensity", 0.06f);
            SaveMaterial(coneStreet, "ConeStreet");

            var dust = new Material(Shader.Find("LastOrder/DustParticle")) { name = "Dust" };
            dust.SetTexture("_MainTex", DotTexture());
            dust.SetFloat("_Intensity", 1f);
            SaveMaterial(dust, "Dust");
            var rain = new Material(dust) { name = "Rain" };
            SaveMaterial(rain, "Rain");

            coneMesh = BuildConeMesh(24);
            AssetDatabase.AddObjectToAsset(coneMesh, slabContainer);
        }

        static Texture2D DotTexture()
        {
            const string path = Gen + "/Materials/T_Dot.asset";
            AssetDatabase.DeleteAsset(path);
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Dot", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f)) / 8f;
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static Mesh BuildConeMesh(int segments)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(dir * 0.04f); normals.Add(dir); uvs.Add(new Vector2(i / (float)segments, 0f));
                verts.Add(dir + Vector3.down); normals.Add(dir); uvs.Add(new Vector2(i / (float)segments, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            var mesh = new Mesh { name = "LightCone" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Lit(string name, float r, float g, float b, float smoothness = 0.15f, float metallic = 0f)
        {
            var m = new Material(LitShader) { name = name };
            m.SetColor("_BaseColor", new Color(r, g, b));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            SetOpaque(m);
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

        static void CreateAudioLibrary()
        {
            const string path = Root + "/Resources/AudioLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(path);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, path);
            }
            if (lib.dishes == null) lib.dishes = LoadOrNull<AudioClip>(Root + "/Audio/SFX/dishes_02.ogg");
            const string horror = Root + "/Audio/SFX/Horror/";
            AudioClip H(string file) => LoadOrNull<AudioClip>(horror + file);
            lib.monsterBreath = H("monster_breath.wav") ?? lib.monsterBreath;
            lib.monsterGrowl = H("monster_growl.wav") ?? lib.monsterGrowl;
            lib.monsterAttack = H("monster_attack.wav") ?? lib.monsterAttack;
            lib.monsterScream = H("monster_scream.wav") ?? lib.monsterScream;
            lib.heartbeat = H("heartbeat_deep.wav") ?? lib.heartbeat;
            lib.doorOpen = H("door_creak.wav") ?? lib.doorOpen;
            var steps = Enumerable.Range(1, 4).Select(i => H($"monster_step_{i}.wav")).Where(c => c != null).ToArray();
            if (steps.Length > 0) lib.monsterSteps = steps;
            EditorUtility.SetDirty(lib);
        }

        static VolumeProfile moodProfile, caffeineProfile, overdoseProfile;

        static void CreateVolumeProfiles()
        {
            moodProfile = Profile("VP_Mood", p =>
            {
                var color = p.Add<ColorAdjustments>();
                color.saturation.Override(-8f);
                color.contrast.Override(12f);
                color.colorFilter.Override(new Color(1f, 0.97f, 0.94f));
                color.postExposure.Override(GameSettings.MoodExposure);
                var vignette = p.Add<Vignette>();
                vignette.intensity.Override(0.36f);
                vignette.smoothness.Override(0.5f);
                var grain = p.Add<FilmGrain>();
                grain.type.Override(FilmGrainLookup.Thin1);
                grain.intensity.Override(0.12f);
                var split = p.Add<SplitToning>();
                split.shadows.Override(new Color(0.42f, 0.46f, 0.52f));
                split.highlights.Override(new Color(1f, 0.78f, 0.55f));
                split.balance.Override(-25f);
                var smh = p.Add<ShadowsMidtonesHighlights>();
                smh.shadows.Override(new Vector4(0.98f, 0.99f, 1.02f, 0f));
                p.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
                var bloom = p.Add<Bloom>();
                bloom.threshold.Override(1.0f);
                bloom.intensity.Override(0.55f);
                bloom.scatter.Override(0.65f);
                bloom.highQualityFiltering.Override(true);
                var lift = p.Add<LiftGammaGain>();
                lift.lift.Override(new Vector4(1f, 1f, 1.02f, 0f));
                lift.gain.Override(new Vector4(1.04f, 1f, 0.94f, 0f));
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
                case string[] strs:
                    p.arraySize = strs.Length;
                    for (int i = 0; i < strs.Length; i++) p.GetArrayElementAtIndex(i).stringValue = strs[i];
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

        static void SetLines(Object target, string field, DialogueLine[] lines)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new Exception($"{target.GetType().Name}.{field} не найдено");
            p.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                var element = p.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("speaker").stringValue = lines[i].speaker;
                element.FindPropertyRelative("text").stringValue = lines[i].text;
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
            Slab(parent, name, position, size, material, collider, yaw, false);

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
