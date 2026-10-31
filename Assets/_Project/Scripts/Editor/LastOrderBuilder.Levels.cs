using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        const float DoorHeight = 2.2f;
        const float WallThickness = 0.2f;

        static readonly Color WarmLight = new Color(1f, 0.82f, 0.62f);
        static readonly Color ColdLight = new Color(0.45f, 0.6f, 1f);

        static void SetupRenderSettings(Color ambient, float fogDensity)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogColor = new Color(0.015f, 0.02f, 0.025f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        }

        static void SaveScene(string name)
        {
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, $"{ScenesDir}/{name}.unity");
        }

        static GameObject NotWalkableGroup(Transform parent, string name)
        {
            var go = Group(parent, name);
            var modifier = go.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = 1;
            modifier.applyToChildren = true;
            return go;
        }

        static void WallZ(Transform p, float x, float z0, float z1, string mat, float height, params float[] gaps)
        {
            float cursor = z0;
            for (int i = 0; i < gaps.Length; i += 2)
            {
                if (gaps[i] > cursor)
                    Box(p, "Wall", new Vector3(x, height / 2f, (cursor + gaps[i]) / 2f), new Vector3(WallThickness, height, gaps[i] - cursor), mat);
                Box(p, "DoorHeader", new Vector3(x, (DoorHeight + height) / 2f, (gaps[i] + gaps[i + 1]) / 2f),
                    new Vector3(WallThickness, height - DoorHeight, gaps[i + 1] - gaps[i]), mat);
                cursor = gaps[i + 1];
            }
            if (z1 > cursor)
                Box(p, "Wall", new Vector3(x, height / 2f, (cursor + z1) / 2f), new Vector3(WallThickness, height, z1 - cursor), mat);
        }

        static void WallX(Transform p, float z, float x0, float x1, string mat, float height, params float[] gaps)
        {
            float cursor = x0;
            for (int i = 0; i < gaps.Length; i += 2)
            {
                if (gaps[i] > cursor)
                    Box(p, "Wall", new Vector3((cursor + gaps[i]) / 2f, height / 2f, z), new Vector3(gaps[i] - cursor, height, WallThickness), mat);
                Box(p, "DoorHeader", new Vector3((gaps[i] + gaps[i + 1]) / 2f, (DoorHeight + height) / 2f, z),
                    new Vector3(gaps[i + 1] - gaps[i], height - DoorHeight, WallThickness), mat);
                cursor = gaps[i + 1];
            }
            if (x1 > cursor)
                Box(p, "Wall", new Vector3((cursor + x1) / 2f, height / 2f, z), new Vector3(x1 - cursor, height, WallThickness), mat);
        }

        static void Floor(Transform p, string name, float x0, float z0, float x1, float z1, string mat) =>
            Box(p, name, new Vector3((x0 + x1) / 2f, -0.1f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.2f, z1 - z0), mat);

        static void Ceiling(Transform p, float x0, float z0, float x1, float z1, float height) =>
            Box(p, "Ceiling", new Vector3((x0 + x1) / 2f, height + 0.1f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.2f, z1 - z0), "Ceiling");

        static void Table(Transform p, Vector3 pos)
        {
            var t = Group(p, "Table", pos).transform;
            Box(t, "Top", new Vector3(0f, 0.76f, 0f), new Vector3(0.9f, 0.05f, 0.9f), "Wood");
            Box(t, "Leg", new Vector3(0f, 0.37f, 0f), new Vector3(0.08f, 0.74f, 0.08f), "MetalDark");
            Box(t, "Base", new Vector3(0f, 0.02f, 0f), new Vector3(0.5f, 0.04f, 0.5f), "MetalDark");
        }

        static void Chair(Transform p, Vector3 pos, float yaw)
        {
            var t = Group(p, "Chair", pos).transform;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box(t, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.05f, 0.42f), "WoodDark");
            Box(t, "Back", new Vector3(0f, 0.72f, -0.19f), new Vector3(0.42f, 0.5f, 0.04f), "WoodDark");
            Box(t, "Post", new Vector3(0f, 0.22f, 0f), new Vector3(0.05f, 0.44f, 0.05f), "MetalDark");
        }

        static void TableWithChairs(Transform p, Vector3 pos, bool northChair = true)
        {
            Table(p, pos);
            Chair(p, pos + new Vector3(0f, 0f, -0.7f), 0f);
            if (northChair) Chair(p, pos + new Vector3(0f, 0f, 0.7f), 180f);
        }

        static void Shelf(Transform p, Vector3 pos, float yaw, float width, string mat, float[] levels)
        {
            var t = Group(p, "Shelf", pos).transform;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float top = levels[levels.Length - 1] + 0.1f;
            Box(t, "SideL", new Vector3(-width / 2f, top / 2f, 0f), new Vector3(0.05f, top, 0.45f), mat);
            Box(t, "SideR", new Vector3(width / 2f, top / 2f, 0f), new Vector3(0.05f, top, 0.45f), mat);
            foreach (float y in levels)
                Box(t, "Plank", new Vector3(0f, y, 0f), new Vector3(width, 0.04f, 0.45f), mat);
        }

        static void Crate(Transform p, Vector3 pos, float size, float yaw = 0f) =>
            Box(p, "Crate", pos + Vector3.up * size / 2f, Vector3.one * size, "Cardboard", true, yaw);

        static GameObject Sack(Transform p, Vector3 pos, float yaw = 0f) =>
            Box(p, "Sack", pos + Vector3.up * 0.2f, new Vector3(0.55f, 0.4f, 0.4f), "Sack", true, yaw);

        static void Barrel(Transform p, Vector3 pos) =>
            Prim(PrimitiveType.Cylinder, p, "Barrel", pos + Vector3.up * 0.45f, new Vector3(0.6f, 0.45f, 0.6f), M("Rust"));

        static void Cup(Transform p, Vector3 pos) =>
            Prim(PrimitiveType.Cylinder, p, "Cup", pos + Vector3.up * 0.05f, new Vector3(0.08f, 0.05f, 0.08f), M("Ceramic"), false);

        static GameObject Closet(Transform p, string name, Vector3 pos, float yaw)
        {
            var root = Group(p, name, pos);
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = root.transform;
            const float w = 1.0f, h = 2.1f, d = 0.8f, th = 0.05f;
            Box(t, "Back", new Vector3(0f, h / 2f, -d / 2f + th / 2f), new Vector3(w, h, th), "WoodDark");
            Box(t, "Left", new Vector3(-w / 2f + th / 2f, h / 2f, 0f), new Vector3(th, h, d), "WoodDark");
            Box(t, "Right", new Vector3(w / 2f - th / 2f, h / 2f, 0f), new Vector3(th, h, d), "WoodDark");
            Box(t, "Top", new Vector3(0f, h - th / 2f, 0f), new Vector3(w, th, d), "WoodDark");
            Box(t, "DoorLow", new Vector3(0f, 0.635f, d / 2f - th / 2f), new Vector3(w, 1.27f, th), "Wood");
            foreach (float y in new[] { 1.33f, 1.53f, 1.73f, 1.93f })
                Box(t, "Slat", new Vector3(0f, y, d / 2f - th / 2f), new Vector3(w, 0.12f, th), "Wood");
            Box(t, "Slat", new Vector3(0f, 2.06f, d / 2f - th / 2f), new Vector3(w, 0.08f, th), "Wood");

            var inside = Group(t, "InsidePoint", new Vector3(0f, 0.02f, -0.02f));
            var exit = Group(t, "ExitPoint", new Vector3(0f, 0.02f, d / 2f + 0.6f));
            var closet = root.AddComponent<HidingCloset>();
            Set(closet, "insidePoint", inside.transform);
            Set(closet, "exitPoint", exit.transform);
            Set(closet, "doorSource", Audio3D(t, "Audio_Door", 10f));
            return root;
        }

        static GameObject Pickup(Transform p, PickupKind kind, string id, Vector3 pos, bool hidden, string text = null)
        {
            var root = Group(p, $"{kind}_{id}", pos);
            root.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var t = root.transform;
            switch (kind)
            {
                case PickupKind.RecipePage:
                    Box(t, "Paper", new Vector3(0f, 0.004f, 0f), new Vector3(0.22f, 0.006f, 0.3f), "Paper", false);
                    break;
                case PickupKind.Beans:
                    Box(t, "Bag", new Vector3(0f, 0.11f, 0f), new Vector3(0.16f, 0.22f, 0.09f), "BeansBag", false);
                    Box(t, "Label", new Vector3(0f, 0.13f, 0f), new Vector3(0.12f, 0.07f, 0.094f), "Label", false);
                    break;
                case PickupKind.Water:
                    Prim(PrimitiveType.Cylinder, t, "Bottle", new Vector3(0f, 0.12f, 0f), new Vector3(0.08f, 0.12f, 0.08f), M("Water"), false);
                    Prim(PrimitiveType.Cylinder, t, "Cap", new Vector3(0f, 0.25f, 0f), new Vector3(0.04f, 0.015f, 0.04f), M("Ceramic"), false);
                    break;
                case PickupKind.BasementKey:
                    Prim(PrimitiveType.Cylinder, t, "Ring", new Vector3(0f, 0.01f, 0f), new Vector3(0.06f, 0.004f, 0.06f), M("Brass"), false);
                    Box(t, "Shaft", new Vector3(0.07f, 0.01f, 0f), new Vector3(0.1f, 0.01f, 0.018f), "Brass", false);
                    Box(t, "Bit", new Vector3(0.11f, 0.01f, 0.015f), new Vector3(0.02f, 0.01f, 0.03f), "Brass", false);
                    break;
                case PickupKind.ArabicaLabel:
                    Box(t, "Sack", new Vector3(0f, 0.15f, 0f), new Vector3(0.4f, 0.3f, 0.3f), "Sack", false);
                    Box(t, "Tag", new Vector3(0f, 0.17f, 0f), new Vector3(0.2f, 0.14f, 0.31f), "Label", false);
                    break;
            }
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.45f, 0.35f, 0.45f);
            col.center = new Vector3(0f, 0.12f, 0f);
            SetLayerRecursive(root, LayerPickup);

            var highlight = root.AddComponent<Highlightable>();
            Set(highlight, "glowMaterial", M("GlowAmber"));
            Set(highlight, "hiddenWithoutCaffeine", hidden);
            var item = root.AddComponent<PickupItem>();
            Set(item, "kind", kind);
            Set(item, "uniqueId", id);
            if (text != null) Set(item, "pageText", text);
            return root;
        }

        static InfoObject Info(GameObject go, string prompt, string message, bool lockedSound = false)
        {
            var info = go.AddComponent<InfoObject>();
            Set(info, "prompt", prompt);
            Set(info, "message", message);
            Set(info, "lockedDoorSound", lockedSound);
            return info;
        }

        static DialogueTrigger Talk(GameObject go, string prompt, GameStage stage, string flag, DialogueLine[] lines, DialogueLine[] repeat)
        {
            var talk = go.AddComponent<DialogueTrigger>();
            Set(talk, "prompt", prompt);
            Set(talk, "activeStage", stage);
            Set(talk, "flag", flag);
            SetLines(talk, "lines", lines);
            SetLines(talk, "repeatLines", repeat);
            return talk;
        }

        static void ArabicaSack(Transform p, Vector3 pos, float yaw)
        {
            var sack = Sack(p, pos, yaw);
            Box(sack.transform, "Stamp", new Vector3(0f, 0f, 0.52f), new Vector3(0.5f, 0.45f, 0.06f), "Label", false);
        }

        static Light CeilingLamp(Transform p, string name, Vector3 pos, Color color, float intensity, float range, bool flicker, bool shade = true)
        {
            if (shade)
                Prim(PrimitiveType.Cylinder, p, name + "_Shade", pos + Vector3.up * 0.12f, new Vector3(0.4f, 0.06f, 0.4f), M("MetalDark"), false);
            var light = PointLight(p, name, pos, color, intensity, range);
            if (flicker) light.gameObject.AddComponent<LightFlicker>();
            return light;
        }

        static Transform[] Points(Transform parent, string prefix, params Vector3[] positions)
        {
            var result = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++) result[i] = Group(parent, $"{prefix}_{i + 1}", positions[i]).transform;
            return result;
        }

        static Transform Spawn(Transform parent, string name, Vector3 position, float yaw)
        {
            var t = Group(parent, name, position).transform;
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static LevelDirector AddGameplayCore(bool basement, Vector3 monsterPosition, Transform[] patrol, Transform[] spawns)
        {
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = spawns[0].position;
            player.transform.rotation = spawns[0].rotation;

            var monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
            monster.transform.position = monsterPosition;
            var ai = monster.GetComponent<MonsterAI>();
            Set(ai, "patrolPoints", patrol);
            monster.SetActive(false);

            PrefabUtility.InstantiatePrefab(gameplayUIPrefab);
            AddEventSystem(null);

            var fx = Group(null, "PostFX");
            AddVolume(fx.transform, "Mood", moodProfile, 1f, 0);
            var caffeineVolume = AddVolume(fx.transform, "Caffeine", caffeineProfile, 0f, 1);
            var overdoseVolume = AddVolume(fx.transform, "Overdose", overdoseProfile, 0f, 2);

            var directorGo = Group(null, "LevelDirector");
            var director = directorGo.AddComponent<LevelDirector>();
            Set(director, "isBasement", basement);
            Set(director, "player", player.GetComponent<PlayerController>());
            Set(director, "monster", ai);
            Set(director, "spawnPoints", spawns);
            var vision = directorGo.AddComponent<CaffeineVision>();
            Set(vision, "caffeineVolume", caffeineVolume);
            Set(vision, "overdoseVolume", overdoseVolume);
            Set(vision, "sensesAmbientBoost", basement ? new Color(0.34f, 0.32f, 0.3f) : new Color(0.12f, 0.11f, 0.1f));
            var music = Group(directorGo.transform, "Music");
            music.AddComponent<MusicDirector>();
            music.GetComponent<AudioSource>().playOnAwake = false;
            return director;
        }

        static void BuildMainMenuScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupRenderSettings(new Color(0.1f, 0.09f, 0.08f), 0.05f);
            var set = Group(null, "MenuSet").transform;

            Floor(set, "Floor", -4f, -3f, 4f, 3f, "FloorCafe");
            Box(set, "BackWall", new Vector3(0f, 1.5f, 2.6f), new Vector3(8f, 3f, 0.2f), "WallCafe");
            Box(set, "Window", new Vector3(-1.6f, 1.6f, 2.48f), new Vector3(1.8f, 1.2f, 0.04f), "Glass", false);
            Table(set, new Vector3(0.3f, 0f, 0.8f));
            Chair(set, new Vector3(0.3f, 0f, 1.5f), 180f);
            Chair(set, new Vector3(1.2f, 0f, 0.6f), -100f);
            Cup(set, new Vector3(0.15f, 0.785f, 0.7f));
            Prim(PrimitiveType.Cylinder, set, "Saucer", new Vector3(0.15f, 0.79f, 0.7f), new Vector3(0.16f, 0.005f, 0.16f), M("Ceramic"), false);
            Box(set, "BeansBag", new Vector3(0.5f, 0.895f, 0.9f), new Vector3(0.16f, 0.22f, 0.09f), "BeansBag", false, 20f);
            Box(set, "Page", new Vector3(0.35f, 0.79f, 1.0f), new Vector3(0.22f, 0.006f, 0.3f), "Paper", false, -15f);
            CeilingLamp(set, "Lamp", new Vector3(0.3f, 2.1f, 0.8f), WarmLight, 3f, 6f, false);
            PointLight(set, "WindowLight", new Vector3(-1.6f, 1.6f, 2.0f), ColdLight, 1.5f, 5f);

            var camGo = Group(null, "MenuCamera", new Vector3(0.9f, 1.35f, -1.7f));
            camGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.5f, 0.85f, 0.8f) - camGo.transform.position);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 55f;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<RetroPixelation>();
            camGo.tag = "MainCamera";

            AddVolume(Group(null, "PostFX").transform, "Mood", moodProfile, 1f, 0);
            var music = Group(null, "Music");
            var md = music.AddComponent<MusicDirector>();
            music.GetComponent<AudioSource>().playOnAwake = false;
            Set(md, "distortInGame", false);

            AddEventSystem(null);
            BuildMainMenuUI(null);
            SaveScene(Scenes.MainMenu);
        }

        static void BuildCafeScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupRenderSettings(new Color(0.2f, 0.18f, 0.17f), 0.04f);
            Random.InitState(42);
            const float H = 3f;

            var level = Group(null, "Level").transform;
            var structure = Group(level, "Structure").transform;
            var ceiling = NotWalkableGroup(level, "Ceiling").transform;
            var furniture = NotWalkableGroup(level, "Furniture").transform;
            var interact = NotWalkableGroup(level, "Interactables").transform;
            var items = Group(level, "Items").transform;

            Floor(structure, "Floor_Hall", 0f, 0f, 14f, 15f, "FloorCafe");
            Floor(structure, "Floor_Entrance", -6f, 0f, 0f, 7f, "FloorCafe");
            Floor(structure, "Floor_Kitchen", -6f, 7f, 0f, 15f, "FloorTile");
            Floor(structure, "Floor_Back", 14f, 0f, 20f, 15f, "FloorTile");
            Ceiling(ceiling, -6f, 0f, 20f, 15f, H);

            WallX(structure, 0f, -6f, 20f, "WallCafe", H);
            WallX(structure, 15f, -6f, 20f, "WallCafe", H);
            WallZ(structure, -6f, 0f, 15f, "WallCafe", H);
            WallZ(structure, 20f, 0f, 15f, "WallCafe", H);
            WallZ(structure, 0f, 0f, 15f, "WallCafe", H, 2f, 4.4f, 11.5f, 13.3f);
            WallX(structure, 7f, -6f, 0f, "WallKitchen", H, -4.6f, -2.8f);
            WallZ(structure, 14f, 0f, 15f, "WallCafe", H, 3f, 4.8f, 12f, 13.8f);
            WallX(structure, 10f, 14f, 20f, "WallCafe", H, 16f, 17.8f);

            TableWithChairs(furniture, new Vector3(2.5f, 0f, 2.5f));
            TableWithChairs(furniture, new Vector3(6.5f, 0f, 2.5f));
            TableWithChairs(furniture, new Vector3(10.5f, 0f, 2.5f));
            TableWithChairs(furniture, new Vector3(4.5f, 0f, 6.6f));
            TableWithChairs(furniture, new Vector3(9f, 0f, 6.6f));
            var sofa = Group(furniture, "Sofa", new Vector3(13.4f, 0f, 7.5f)).transform;
            sofa.localRotation = Quaternion.Euler(0f, -90f, 0f);
            Box(sofa, "Seat", new Vector3(0f, 0.22f, 0f), new Vector3(2.4f, 0.44f, 0.8f), "Fabric");
            Box(sofa, "Back", new Vector3(0f, 0.6f, -0.32f), new Vector3(2.4f, 0.75f, 0.16f), "Fabric");
            Box(furniture, "CoffeeTable", new Vector3(12.2f, 0.22f, 7.5f), new Vector3(0.6f, 0.44f, 1.2f), "WoodDark");
            foreach (var pos in new[] { new Vector3(0.6f, 0f, 0.6f), new Vector3(13.4f, 0f, 0.6f), new Vector3(13.4f, 0f, 9.4f) })
            {
                Prim(PrimitiveType.Cylinder, furniture, "PlantPot", pos + Vector3.up * 0.25f, new Vector3(0.45f, 0.25f, 0.45f), M("Cardboard"));
                Box(furniture, "Plant", pos + Vector3.up * 0.85f, new Vector3(0.5f, 0.7f, 0.5f), "Plant", false, 45f);
            }
            Box(structure, "Window_1", new Vector3(3.5f, 1.6f, 0.12f), new Vector3(2.6f, 1.4f, 0.04f), "Glass", false);
            Box(structure, "Window_2", new Vector3(9.5f, 1.6f, 0.12f), new Vector3(2.6f, 1.4f, 0.04f), "Glass", false);
            var menuBoard = Box(structure, "MenuBoard", new Vector3(0.13f, 1.6f, 7.5f), new Vector3(0.04f, 0.9f, 1.4f), "WoodDark");
            Info(menuBoard, "Прочитать меню", "МЕНЮ: Эспрессо · Капучино · НОВИНКА: «Чёрная арабика» — бодрит до самого утра!");
            var photo = Box(structure, "Photo2015", new Vector3(0.13f, 1.7f, 9.6f), new Vector3(0.03f, 0.42f, 0.56f), "Label");
            Info(photo, "Рассмотреть фото", Story.Photo);
            var tableCup = Prim(PrimitiveType.Cylinder, interact, "TableFourCup", new Vector3(4.65f, 0.83f, 6.8f), new Vector3(0.09f, 0.05f, 0.09f), M("Ceramic"));
            Info(tableCup, "Посмотреть на чашку", Story.TableFour);

            Box(furniture, "BarCounter", new Vector3(7.75f, 0.525f, 10.4f), new Vector3(9.5f, 1.05f, 0.8f), "Wood");
            Box(furniture, "BarTop", new Vector3(7.75f, 1.075f, 10.4f), new Vector3(9.6f, 0.05f, 0.9f), "Marble");
            Box(furniture, "BackCounter", new Vector3(7f, 0.475f, 14.55f), new Vector3(10f, 0.95f, 0.7f), "Wood");
            Box(furniture, "BackTop", new Vector3(7f, 0.975f, 14.55f), new Vector3(10.1f, 0.05f, 0.75f), "Marble");
            Box(furniture, "CupShelf", new Vector3(7f, 1.9f, 14.75f), new Vector3(10f, 0.04f, 0.3f), "WoodDark");
            for (int i = 0; i < 9; i++) Cup(furniture, new Vector3(3f + i * 0.9f, 1.92f, 14.75f));
            var vitrine = Box(furniture, "Vitrine", new Vector3(9.8f, 1.32f, 10.4f), new Vector3(1.6f, 0.45f, 0.6f), "Glass");
            Info(vitrine, "Рассмотреть витрину", Story.Vitrine);
            for (int i = 0; i < 6; i++)
                Box(furniture, "ArabicaPack", new Vector3(9.2f + i * 0.24f, 1.21f, 10.4f + (i % 2) * 0.12f), new Vector3(0.16f, 0.22f, 0.09f), "BeansBag", false, i * 7f);

            var phone = Group(interact, "Phone", new Vector3(7.4f, 1.1f, 10.3f)).transform;
            Box(phone, "Body", new Vector3(0f, 0.04f, 0f), new Vector3(0.22f, 0.08f, 0.18f), "MetalDark");
            Box(phone, "Handset", new Vector3(0f, 0.1f, 0f), new Vector3(0.26f, 0.05f, 0.07f), "MetalDark", false);
            Box(phone, "Led", new Vector3(0.08f, 0.085f, -0.08f), new Vector3(0.025f, 0.01f, 0.025f), "LedRed", false);
            var phoneComp = phone.gameObject.AddComponent<Phone>();
            Set(phoneComp, "flag", Story.PhoneFlag);
            Set(phoneComp, "ringSource", Audio3D(phone, "Audio_Ring", 25f));
            Set(phoneComp, "ledLight", PointLight(phone, "LedGlow", new Vector3(0f, 0.2f, 0f), new Color(1f, 0.15f, 0.1f), 1.2f, 2f));
            SetLines(phoneComp, "callLines", Story.PhoneCall);
            SetLines(phoneComp, "voicemailLines", Story.Voicemail);

            var register = Group(interact, "CashRegister", new Vector3(5f, 1.1f, 10.4f)).transform;
            Box(register, "Body", new Vector3(0f, 0.11f, 0f), new Vector3(0.45f, 0.22f, 0.38f), "MetalDark");
            Box(register, "Screen", new Vector3(0f, 0.3f, -0.1f), new Vector3(0.3f, 0.16f, 0.03f), "LedGreen", false);
            var drawer = Box(register, "Drawer", new Vector3(0f, 0.04f, 0.3f), new Vector3(0.4f, 0.08f, 0.3f), "Metal", false);
            Set(register.gameObject.AddComponent<CashRegister>(), "drawer", drawer.transform);

            var machine = Group(interact, "CoffeeMachine", new Vector3(7f, 1f, 14.5f)).transform;
            Box(machine, "Body", new Vector3(0f, 0.3f, 0f), new Vector3(0.75f, 0.6f, 0.5f), "Metal");
            Box(machine, "Top", new Vector3(0f, 0.63f, 0.05f), new Vector3(0.75f, 0.06f, 0.4f), "MetalDark");
            Box(machine, "GroupHead", new Vector3(0f, 0.32f, -0.3f), new Vector3(0.14f, 0.1f, 0.14f), "MetalDark", false);
            Box(machine, "Tray", new Vector3(0f, 0.02f, -0.32f), new Vector3(0.55f, 0.03f, 0.2f), "MetalDark", false);
            var machineCup = Prim(PrimitiveType.Cylinder, machine, "ReadyCup", new Vector3(0f, 0.09f, -0.32f), new Vector3(0.09f, 0.05f, 0.09f), M("Ceramic"), false);
            var coffee = machine.gameObject.AddComponent<CoffeeMachine>();
            Set(coffee, "machineSource", Audio3D(machine, "Audio_Machine", 20f));
            Set(coffee, "cupInMachine", machineCup);

            var grinder = Group(interact, "CoffeeGrinder", new Vector3(9.6f, 1f, 14.5f)).transform;
            Box(grinder, "Base", new Vector3(0f, 0.16f, 0f), new Vector3(0.24f, 0.32f, 0.26f), "MetalDark");
            Prim(PrimitiveType.Cylinder, grinder, "Hopper", new Vector3(0f, 0.44f, 0f), new Vector3(0.2f, 0.12f, 0.2f), M("Glass"), false);
            Set(grinder.gameObject.AddComponent<CoffeeGrinder>(), "grinderSource", Audio3D(grinder, "Audio_Grinder", 25f));

            var frontDoor = Box(interact, "FrontDoor", new Vector3(-3f, 1.1f, 0.12f), new Vector3(1.4f, 2.2f, 0.08f), "Door");
            Box(frontDoor.transform, "DoorGlass", new Vector3(0f, 0.2f, 0.6f), new Vector3(0.6f, 0.3f, 0.5f), "Glass", false);
            Info(frontDoor, "Открыть входную дверь", "Заперто. Замок заклинило изнутри.\nВыход один — сварить «Последний заказ».", true);
            Box(structure, "ExitSign", new Vector3(-3f, 2.45f, 0.15f), new Vector3(0.5f, 0.16f, 0.04f), "LedGreen", false);
            Box(furniture, "Bench", new Vector3(-5.6f, 0.225f, 3.5f), new Vector3(0.5f, 0.45f, 2.5f), "WoodDark");
            Prim(PrimitiveType.Cylinder, furniture, "CoatRack", new Vector3(-5.5f, 0.9f, 6.4f), new Vector3(0.06f, 0.9f, 0.06f), M("MetalDark"));
            var switchPanel = Box(interact, "LightSwitch", new Vector3(-0.14f, 1.4f, 5.8f), new Vector3(0.06f, 0.45f, 0.32f), "MetalDark");
            var lever = Box(switchPanel.transform, "Lever", new Vector3(-0.8f, 0f, 0f), new Vector3(0.8f, 0.3f, 0.15f), "Metal", false);
            Set(switchPanel.AddComponent<LightSwitch>(), "lever", lever.transform);

            Box(furniture, "KitchenCounterN", new Vector3(-4f, 0.45f, 14.55f), new Vector3(3.6f, 0.9f, 0.7f), "Metal");
            Box(furniture, "KitchenCounterW", new Vector3(-5.55f, 0.45f, 10.5f), new Vector3(0.7f, 0.9f, 4f), "Metal");
            Box(furniture, "Sink", new Vector3(-4.5f, 0.91f, 14.55f), new Vector3(0.6f, 0.03f, 0.45f), "MetalDark", false);
            Box(furniture, "Fridge", new Vector3(-1f, 1f, 14.4f), new Vector3(0.9f, 2f, 0.8f), "Ceramic");
            Closet(interact, "HidingCloset_Kitchen", new Vector3(-1f, 0f, 7.55f), 0f);

            for (int i = 0; i < 3; i++)
                Box(furniture, "StaffLocker", new Vector3(19.65f, 0.95f, 6.2f + i * 0.62f), new Vector3(0.5f, 1.9f, 0.6f), "Metal");
            Closet(interact, "HidingCloset_Corridor", new Vector3(19.45f, 0f, 2.2f), -90f);
            Box(furniture, "KeyShelf", new Vector3(19.8f, 1.2f, 4.5f), new Vector3(0.3f, 0.04f, 0.6f), "WoodDark");
            var toilet = Box(interact, "ToiletDoor", new Vector3(16.5f, 1.05f, 0.12f), new Vector3(1f, 2.1f, 0.08f), "Door");
            Info(toilet, "Открыть туалет", "Заперто изнутри. Кто-то тихо скребётся о дверь...", true);
            Prim(PrimitiveType.Cylinder, furniture, "MopBucket", new Vector3(14.6f, 0.2f, 0.6f), new Vector3(0.4f, 0.2f, 0.4f), M("Poster"));

            Shelf(furniture, new Vector3(17f, 0f, 14.6f), 0f, 4f, "WoodDark", new[] { 0.4f, 1.0f, 1.6f });
            Sack(furniture, new Vector3(15.6f, 1.02f, 14.6f));
            Sack(furniture, new Vector3(18.2f, 0.42f, 14.6f));
            Crate(furniture, new Vector3(16.8f, 1.62f, 14.6f), 0.4f);
            Sack(furniture, new Vector3(15f, 0f, 11f), 15f);
            Sack(furniture, new Vector3(15.1f, 0f, 11.6f), -10f);
            Sack(furniture, new Vector3(15.05f, 0.4f, 11.3f), 5f);
            ArabicaSack(furniture, new Vector3(15.7f, 0f, 9.4f), -80f);
            ArabicaSack(furniture, new Vector3(15.7f, 0f, 8.8f), -95f);
            ArabicaSack(furniture, new Vector3(15.7f, 0.4f, 9.1f), -88f);
            var basementDoor = Box(interact, "BasementDoor", new Vector3(19.86f, 1.05f, 12.5f), new Vector3(0.1f, 2.1f, 1.1f), "Door");
            var toBasement = basementDoor.AddComponent<SceneExit>();
            Set(toBasement, "targetScene", Scenes.Basement);
            Set(toBasement, "targetSpawn", "Spawn_Stairs");
            Set(toBasement, "activeStage", GameStage.Act1);
            Set(toBasement, "stageAfterExit", GameStage.Act2);
            Set(toBasement, "requiresKey", true);
            Set(toBasement, "requiredPages", GameSession.CafePages);
            Set(toBasement, "prompt", "Спуститься в подвал");

            Pickup(items, PickupKind.RecipePage, "cafe_page1", new Vector3(10.5f, 0.785f, 2.5f), false, Story.RecipePages[0]);
            Pickup(items, PickupKind.RecipePage, "cafe_page2", new Vector3(-5.55f, 0.905f, 9.2f), true, Story.RecipePages[1]);
            Pickup(items, PickupKind.ArabicaLabel, "cafe_label1", new Vector3(15.05f, 0.8f, 11.3f), false, Story.ArabicaLabels[0]);
            Pickup(items, PickupKind.ArabicaLabel, "cafe_label2", new Vector3(11.5f, 0.01f, 11.3f), true, Story.ArabicaLabels[1]);
            Pickup(items, PickupKind.ArabicaLabel, "cafe_label3", new Vector3(15.4f, 0.01f, 0.6f), true, Story.ArabicaLabels[2]);
            Pickup(items, PickupKind.Beans, "cafe_beans4", new Vector3(12.2f, 0.44f, 7.2f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans5", new Vector3(17.5f, 1.62f, 14.55f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans6", new Vector3(-5.55f, 0.905f, 11.8f), false);
            Pickup(items, PickupKind.BasementKey, "cafe_key", new Vector3(19.8f, 1.22f, 4.5f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans1", new Vector3(3f, 1f, 14.5f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans2", new Vector3(16f, 1.02f, 14.55f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans3", new Vector3(-5.6f, 0.45f, 2.2f), false);
            Pickup(items, PickupKind.Water, "cafe_water1", new Vector3(-3.2f, 0.9f, 14.5f), false);
            Pickup(items, PickupKind.Water, "cafe_water2", new Vector3(9f, 0.785f, 6.6f), false);

            var lights = Group(null, "Lights").transform;
            var mainLights = new List<Light>();
            foreach (var pos in new[]
                     {
                         new Vector3(3.5f, 2.75f, 3.5f), new Vector3(10.5f, 2.75f, 3.5f), new Vector3(7f, 2.75f, 7.5f),
                         new Vector3(5f, 2.75f, 12.5f), new Vector3(10f, 2.75f, 12.5f), new Vector3(-3f, 2.75f, 3.5f),
                         new Vector3(-3f, 2.75f, 11f), new Vector3(17f, 2.75f, 5f), new Vector3(17f, 2.75f, 12.5f)
                     })
                mainLights.Add(CeilingLamp(lights, "MainLight", pos, WarmLight, 9f, 9f, false));
            var emergency = new List<Light>();
            var emergencyPositions = new[]
            {
                new Vector3(7f, 2.6f, 5f), new Vector3(-3f, 2.6f, 3.5f), new Vector3(-3f, 2.6f, 11f),
                new Vector3(7f, 2.6f, 12.6f), new Vector3(17f, 2.6f, 5f), new Vector3(17f, 2.6f, 12.5f)
            };
            for (int i = 0; i < emergencyPositions.Length; i++)
                emergency.Add(CeilingLamp(lights, "EmergencyLight", emergencyPositions[i], ColdLight, 3.5f, 9f, i % 2 == 0, false));
            PointLight(lights, "ExitSignGlow", new Vector3(-3f, 2.3f, 0.5f), new Color(0.2f, 1f, 0.35f), 1.2f, 4f);

            var cams = Group(null, "SecurityCameras").transform;
            SecurityCam(cams, 1, new Vector3(-5.7f, 2.75f, 0.3f), new Vector3(-2.5f, 0.5f, 4.5f));
            SecurityCam(cams, 2, new Vector3(0.3f, 2.75f, 0.3f), new Vector3(8f, 0.5f, 6f));
            SecurityCam(cams, 3, new Vector3(13.7f, 2.75f, 14.7f), new Vector3(6f, 0.5f, 11.5f));
            SecurityCam(cams, 4, new Vector3(-0.3f, 2.75f, 14.7f), new Vector3(-3.5f, 0.5f, 9.5f));
            SecurityCam(cams, 5, new Vector3(19.7f, 2.75f, 0.3f), new Vector3(16f, 0.5f, 6.5f));
            SecurityCam(cams, 6, new Vector3(14.3f, 2.75f, 14.7f), new Vector3(18.5f, 0.5f, 11.5f));

            var route = Group(null, "MonsterRoute").transform;
            var patrol = Points(route, "Patrol",
                new Vector3(7f, 0f, 5f), new Vector3(-3f, 0f, 3.5f), new Vector3(-3f, 0f, 11f),
                new Vector3(8f, 0f, 12.6f), new Vector3(17f, 0f, 12.5f), new Vector3(17f, 0f, 5f));
            var act1Start = Group(route, "MonsterStart_Act1", new Vector3(4.5f, 0f, 5.3f)).transform;
            var finaleStart = Group(route, "MonsterStart_Finale", new Vector3(-3f, 0f, 3.5f)).transform;

            var spawnRoot = Group(null, "SpawnPoints").transform;
            var spawns = new[]
            {
                Spawn(spawnRoot, "Spawn_Start", new Vector3(6.5f, 0f, 12.6f), 180f),
                Spawn(spawnRoot, "Spawn_FromBasement", new Vector3(18.9f, 0f, 12.5f), -90f)
            };

            var guest = (GameObject)PrefabUtility.InstantiatePrefab(guestPrefab);
            guest.transform.position = new Vector3(4.5f, 0.1f, 6.25f);
            var guestCol = guest.AddComponent<BoxCollider>();
            guestCol.isTrigger = true;
            guestCol.center = new Vector3(0f, 0.8f, 0f);
            guestCol.size = new Vector3(0.8f, 1.6f, 0.8f);
            guest.layer = LayerPickup;
            Talk(guest, "Поговорить с гостем", GameStage.Prologue, Story.TalkFlag, Story.RegularPrologue, Story.RegularRepeat);

            BakeNavMesh(level, "Cafe");
            var director = AddGameplayCore(false, act1Start.position, patrol, spawns);
            Set(director, "regularGuest", guest);
            Set(director, "monsterStartAct1", act1Start);
            Set(director, "monsterStartFinale", finaleStart);
            Set(director, "mainLights", mainLights.ToArray());
            Set(director, "emergencyLights", emergency.ToArray());
            SaveScene(Scenes.Cafe);
        }

        static void BuildBasementScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupRenderSettings(new Color(0.02f, 0.02f, 0.028f), 0.07f);
            Random.InitState(7);
            const float H = 2.8f;

            var level = Group(null, "Level").transform;
            var structure = Group(level, "Structure").transform;
            var ceiling = NotWalkableGroup(level, "Ceiling").transform;
            var furniture = NotWalkableGroup(level, "Furniture").transform;
            var interact = NotWalkableGroup(level, "Interactables").transform;
            var items = Group(level, "Items").transform;

            Floor(structure, "Floor", 0f, 0f, 24f, 10f, "FloorBasement");
            Ceiling(ceiling, 0f, 0f, 24f, 10f, H);
            WallX(structure, 0f, 0f, 24f, "WallBasement", H);
            WallX(structure, 10f, 0f, 24f, "WallBasement", H);
            WallZ(structure, 0f, 0f, 10f, "WallBasement", H);
            WallZ(structure, 24f, 0f, 10f, "WallBasement", H);
            WallZ(structure, 8f, 0f, 10f, "WallBasement", H, 3f, 4.8f);
            WallZ(structure, 16f, 0f, 10f, "WallBasement", H, 5.5f, 7.3f);

            for (int i = 0; i < 6; i++)
            {
                float h = (i + 1) * 0.3f;
                Box(furniture, "Step", new Vector3(2.3f - i * 0.4f, h / 2f, 5f), new Vector3(0.4f, h, 1.6f), "FloorBasement");
            }
            var stairs = Group(interact, "StairsUp", new Vector3(1.3f, 1.2f, 5f));
            var stairsTrigger = stairs.AddComponent<BoxCollider>();
            stairsTrigger.isTrigger = true;
            stairsTrigger.size = new Vector3(2.6f, 2.4f, 1.6f);
            stairs.layer = LayerPickup;
            var up = stairs.AddComponent<SceneExit>();
            Set(up, "targetScene", Scenes.Cafe);
            Set(up, "targetSpawn", "Spawn_FromBasement");
            Set(up, "activeStage", GameStage.Act2);
            Set(up, "stageAfterExit", GameStage.Finale);
            Set(up, "requiresKey", false);
            Set(up, "requiredPages", GameSession.TotalPages);
            Set(up, "prompt", "Подняться в зал");
            Shelf(furniture, new Vector3(5f, 0f, 9.65f), 0f, 4f, "Rust", new[] { 0.4f, 1.0f, 1.6f });
            Shelf(furniture, new Vector3(5f, 0f, 0.35f), 0f, 4f, "Rust", new[] { 0.4f, 1.0f, 1.6f });
            Crate(furniture, new Vector3(3.6f, 1.02f, 9.65f), 0.4f, 10f);
            Crate(furniture, new Vector3(6.2f, 0.42f, 9.65f), 0.4f);
            Crate(furniture, new Vector3(5.2f, 1.62f, 0.35f), 0.35f, -20f);
            Sack(furniture, new Vector3(6.8f, 0f, 2.2f), 30f);

            Box(furniture, "RoasterStand", new Vector3(12f, 0.4f, 8.3f), new Vector3(1.8f, 0.8f, 1.1f), "MetalDark");
            var drum = Prim(PrimitiveType.Cylinder, furniture, "RoasterDrum", new Vector3(12f, 1.25f, 8.3f), new Vector3(1f, 0.8f, 1f), M("Metal"), true, new Vector3(0f, 0f, 90f));
            Info(drum, "Осмотреть барабан обжарки", Story.Roaster);
            Prim(PrimitiveType.Cylinder, furniture, "Chimney", new Vector3(12.4f, 2.2f, 8.6f), new Vector3(0.25f, 0.6f, 0.25f), M("MetalDark"), false);
            Box(furniture, "WorkTable", new Vector3(12f, 0.45f, 1f), new Vector3(2f, 0.9f, 0.8f), "Wood");
            for (int i = 0; i < 4; i++) Sack(furniture, new Vector3(9.2f + (i % 2) * 0.6f, (i / 2) * 0.4f, 9.3f), i * 23f);
            Closet(interact, "HidingCloset_Roastery", new Vector3(9.2f, 0f, 0.55f), 0f);
            var poster = Box(structure, "Poster", new Vector3(15.88f, 1.6f, 2.5f), new Vector3(0.03f, 0.8f, 0.6f), "Poster");
            Info(poster, "Прочитать накладную", Story.Invoice);
            var locker = Box(interact, "StaffLocker_A", new Vector3(7.65f, 0.95f, 1.5f), new Vector3(0.5f, 1.9f, 0.6f), "Metal");
            Info(locker, "Открыть шкафчик", Story.StaffLocker);

            Prim(PrimitiveType.Cylinder, furniture, "Boiler", new Vector3(21.5f, 1.2f, 8f), new Vector3(1.6f, 1.2f, 1.6f), M("Rust"));
            Box(furniture, "BoilerFire", new Vector3(21.5f, 0.5f, 7.18f), new Vector3(0.6f, 0.35f, 0.05f), "BoilerFire", false);
            var furnace = Group(interact, "Furnace", new Vector3(21.5f, 0.5f, 7.05f));
            var furnaceCol = furnace.AddComponent<BoxCollider>();
            furnaceCol.isTrigger = true;
            furnaceCol.size = new Vector3(1f, 0.8f, 0.4f);
            furnace.layer = LayerPickup;
            var pile = Group(interact, "ArabicaSackPile").transform;
            for (int i = 0; i < 8; i++)
                ArabicaSack(pile, new Vector3(19.3f + (i % 3) * 0.6f, (i / 3) * 0.4f, 8.7f + (i % 2) * 0.5f), i * 17f);
            var burner = furnace.AddComponent<ArabicaFurnace>();
            Set(burner, "requiredLabel", Story.FireLabel);
            Set(burner, "sackPile", pile.gameObject);
            Set(burner, "fireLight", PointLight(furnace.transform, "FurnaceFire", new Vector3(0f, 0.1f, -0.3f), new Color(1f, 0.4f, 0.1f), 1.5f, 5f));
            Set(burner, "fireSource", Audio3D(furnace.transform, "Audio_Fire", 25f));
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cylinder, furniture, "Pipe", new Vector3(20f, 2.35f - i * 0.25f, 9.8f), new Vector3(0.14f, 4f, 0.14f), M("Rust"), false, new Vector3(0f, 0f, 90f));
            Barrel(furniture, new Vector3(23.3f, 0f, 1f));
            Barrel(furniture, new Vector3(22.5f, 0f, 0.7f));
            Barrel(furniture, new Vector3(23.3f, 0f, 2.4f));

            Pickup(items, PickupKind.RecipePage, "base_page3", new Vector3(12f, 0.905f, 1f), false, Story.RecipePages[2]);
            Pickup(items, PickupKind.RecipePage, "base_page4", new Vector3(5f, 1.02f, 9.6f), true, Story.RecipePages[3]);
            Pickup(items, PickupKind.RecipePage, "base_page5", new Vector3(22.75f, 0.01f, 1.75f), true, Story.RecipePages[4]);
            Pickup(items, PickupKind.ArabicaLabel, "base_label4", new Vector3(12.9f, 0.81f, 8.3f), false, Story.ArabicaLabels[3]);
            Pickup(items, PickupKind.ArabicaLabel, "base_label5", new Vector3(15.5f, 0.01f, 1.2f), true, Story.ArabicaLabels[4]);
            Pickup(items, PickupKind.ArabicaLabel, Story.FireLabel, new Vector3(20.3f, 0.01f, 6.3f), true, Story.ArabicaLabels[5]);
            Pickup(items, PickupKind.Beans, "base_beans4", new Vector3(4.4f, 1.02f, 9.65f), false);
            Pickup(items, PickupKind.Beans, "base_beans5", new Vector3(12.7f, 0.905f, 1f), false);
            Pickup(items, PickupKind.Beans, "base_beans6", new Vector3(23.3f, 0.9f, 1f), false);
            Pickup(items, PickupKind.Beans, "base_beans1", new Vector3(10.4f, 0.01f, 8.5f), false);
            Pickup(items, PickupKind.Beans, "base_beans2", new Vector3(4f, 0.42f, 0.35f), false);
            Pickup(items, PickupKind.Beans, "base_beans3", new Vector3(17f, 0.01f, 9.3f), false);
            Pickup(items, PickupKind.Water, "base_water1", new Vector3(6.5f, 0.42f, 0.35f), false);
            Pickup(items, PickupKind.Water, "base_water2", new Vector3(17.5f, 0.01f, 1f), false);

            var lights = Group(null, "Lights").transform;
            var bulb = new Color(0.75f, 0.8f, 0.9f);
            foreach (var (pos, intensity) in new[] { (new Vector3(4.5f, 2.5f, 5f), 3.2f), (new Vector3(12f, 2.5f, 4.5f), 2.6f), (new Vector3(19f, 2.5f, 3f), 2.2f) })
            {
                Prim(PrimitiveType.Sphere, lights, "Bulb", pos + Vector3.up * 0.05f, Vector3.one * 0.08f, M("BulbCold"), false);
                CeilingLamp(lights, "BasementBulb", pos, bulb, intensity, 7f, true, false);
            }
            CeilingLamp(lights, "BoilerGlow", new Vector3(21.5f, 0.6f, 6.7f), new Color(1f, 0.35f, 0.12f), 3.5f, 6f, true, false);

            var cams = Group(null, "SecurityCameras").transform;
            SecurityCam(cams, 7, new Vector3(7.7f, 2.55f, 9.7f), new Vector3(2.5f, 0.3f, 4f));
            SecurityCam(cams, 8, new Vector3(8.3f, 2.55f, 0.3f), new Vector3(13f, 0.3f, 6f));
            SecurityCam(cams, 9, new Vector3(23.7f, 2.55f, 0.3f), new Vector3(18.5f, 0.3f, 6.5f));

            var route = Group(null, "MonsterRoute").transform;
            var patrol = Points(route, "Patrol",
                new Vector3(5f, 0f, 7.5f), new Vector3(12f, 0f, 4.5f), new Vector3(19f, 0f, 2.5f),
                new Vector3(20f, 0f, 5.8f), new Vector3(13f, 0f, 6.5f), new Vector3(5f, 0f, 2.5f));

            var spawnRoot = Group(null, "SpawnPoints").transform;
            var spawns = new[] { Spawn(spawnRoot, "Spawn_Stairs", new Vector3(3.2f, 0f, 5f), 90f) };

            BakeNavMesh(level, "Basement");
            AddGameplayCore(true, new Vector3(20f, 0f, 3f), patrol, spawns);
            SaveScene(Scenes.Basement);
        }
    }
}
