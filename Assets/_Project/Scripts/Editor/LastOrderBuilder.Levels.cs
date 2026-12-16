using System.Collections.Generic;
using System.Linq;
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
        const int LayerIgnoreRaycast = 2;
        const int LayerNoCctv = 3;

        static readonly Color WarmLight = new Color(1f, 0.78f, 0.52f);
        static readonly Color ColdLight = new Color(0.45f, 0.6f, 1f);
        static readonly Color TubeLight = new Color(0.82f, 0.95f, 1f);
        static readonly Color StreetLight = new Color(1f, 0.62f, 0.32f);

        struct Look
        {
            public string lower, upper;
            public float split;
        }

        struct Hole
        {
            public float a, b, bottom, top;
        }

        static Look Plain(string m) => new Look { upper = m };
        static Look Wainscot(string lower, string upper, float split = 1.05f) => new Look { lower = lower, upper = upper, split = split };
        static Hole Door(float a, float b) => new Hole { a = a, b = b, bottom = 0f, top = DoorHeight };
        static Hole Window(float a, float b, float bottom = 0.9f, float top = 2.3f) => new Hole { a = a, b = b, bottom = bottom, top = top };

        static readonly Look HallLook = Wainscot("WallPanel", "WallCafe");
        static readonly Look KitchenLook = Plain("WallKitchen");
        static readonly Look CorridorLook = Wainscot("Shutter", "WallCorridor", 1.2f);
        static readonly Look StorageLook = Plain("WallPlasterGrey");
        static readonly Look BrickLook = Plain("WallBasement");
        static readonly Look RoasteryLook = Wainscot("WallBasement", "WallPlasterGrey", 1.3f);

        static void SetupRenderSettings(Color ambient, float fogDensity)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogColor = new Color(0.02f, 0.018f, 0.016f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.3f;
        }

        static void SaveScene(string name)
        {
            StaticOcclusionCulling.smallestOccluder = 1.5f;
            StaticOcclusionCulling.smallestHole = 0.2f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            StaticOcclusionCulling.Compute();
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

        static void WallX(Transform p, float z, float x0, float x1, float h, Look neg, Look pos, params Hole[] holes) =>
            BuildWall(p, true, z, x0, x1, h, neg, pos, holes);

        static void WallZ(Transform p, float x, float z0, float z1, float h, Look neg, Look pos, params Hole[] holes) =>
            BuildWall(p, false, x, z0, z1, h, neg, pos, holes);

        static void BuildWall(Transform p, bool alongX, float fixedC, float from, float to, float h, Look neg, Look pos, Hole[] holes)
        {
            var pieces = new List<(float a, float b, float y0, float y1)>();
            float cursor = from;
            foreach (var hole in holes.OrderBy(o => o.a))
            {
                if (hole.a > cursor) pieces.Add((cursor, hole.a, 0f, h));
                if (hole.bottom > 0f) pieces.Add((hole.a, hole.b, 0f, hole.bottom));
                if (hole.top < h) pieces.Add((hole.a, hole.b, hole.top, h));
                cursor = hole.b;
            }
            if (to > cursor) pieces.Add((cursor, to, 0f, h));

            foreach (var (side, look) in new[] { (-1f, neg), (1f, pos) })
            {
                float offset = fixedC + side * WallThickness / 4f;
                foreach (var (a, b, y0, y1) in pieces)
                {
                    if (look.lower != null && look.split > y0 && look.split < y1)
                    {
                        WallPiece(p, alongX, offset, a, b, y0, look.split, look.lower);
                        WallPiece(p, alongX, offset, a, b, look.split, y1, look.upper);
                        float trimC = fixedC + side * (WallThickness / 2f + 0.015f);
                        var trimPos = alongX ? new Vector3((a + b) / 2f, look.split, trimC) : new Vector3(trimC, look.split, (a + b) / 2f);
                        var trimSize = alongX ? new Vector3(b - a, 0.06f, 0.03f) : new Vector3(0.03f, 0.06f, b - a);
                        Slab(p, "Trim", trimPos, trimSize, "WoodDark", false);
                    }
                    else
                    {
                        string mat = look.lower != null && y1 <= look.split ? look.lower : look.upper;
                        WallPiece(p, alongX, offset, a, b, y0, y1, mat);
                    }
                }
            }
        }

        static void WallPiece(Transform p, bool alongX, float c, float a, float b, float y0, float y1, string mat)
        {
            if (b - a < 0.01f || y1 - y0 < 0.01f) return;
            var pos = alongX ? new Vector3((a + b) / 2f, (y0 + y1) / 2f, c) : new Vector3(c, (y0 + y1) / 2f, (a + b) / 2f);
            var size = alongX ? new Vector3(b - a, y1 - y0, WallThickness / 2f) : new Vector3(WallThickness / 2f, y1 - y0, b - a);
            Slab(p, "Wall", pos, size, mat);
        }

        static void Floor(Transform p, string name, float x0, float z0, float x1, float z1, string mat) =>
            Slab(p, name, new Vector3((x0 + x1) / 2f, -0.1f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.2f, z1 - z0), mat);

        static void Ceiling(Transform p, float x0, float z0, float x1, float z1, float height, string mat = "Ceiling") =>
            Slab(p, "Ceiling", new Vector3((x0 + x1) / 2f, height + 0.1f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.2f, z1 - z0), mat);

        static GameObject Visual(string id, Transform parent, Vector3 localPos, float yaw = 0f, float scale = 1f) =>
            Prop(id, parent, localPos, yaw, scale, Col.None, false);

        static void WindowFrame(Transform p, float x0, float x1, float z, float bottom, float top)
        {
            float w = x1 - x0, cx = (x0 + x1) / 2f;
            Slab(p, "Sill", new Vector3(cx, bottom - 0.03f, z + 0.05f), new Vector3(w + 0.2f, 0.06f, 0.36f), "WoodDark");
            Slab(p, "Lintel", new Vector3(cx, top + 0.04f, z), new Vector3(w + 0.1f, 0.08f, 0.26f), "WoodDark", false);
            Slab(p, "JambL", new Vector3(x0 + 0.04f, (bottom + top) / 2f, z), new Vector3(0.08f, top - bottom, 0.26f), "WoodDark", false);
            Slab(p, "JambR", new Vector3(x1 - 0.04f, (bottom + top) / 2f, z), new Vector3(0.08f, top - bottom, 0.26f), "WoodDark", false);
            Slab(p, "Mullion", new Vector3(cx, (bottom + top) / 2f, z), new Vector3(0.06f, top - bottom, 0.12f), "WoodDark", false);
            Slab(p, "Transom", new Vector3(cx, bottom + (top - bottom) * 0.72f, z), new Vector3(w, 0.05f, 0.12f), "WoodDark", false);
            var glass = Box(p, "Glass", new Vector3(cx, (bottom + top) / 2f, z), new Vector3(w, top - bottom, 0.01f), "Glass", false);
            glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Light Lamp(Transform p, string name, string model, Vector3 top, float drop, Color color, float intensity, float range,
            float angle, bool shadows, string cone = "ConeWarm", float coneLength = 1.8f, bool flicker = false,
            float modelScale = 1f, float modelOffsetY = 0f)
        {
            var g = Group(p, name, top);
            var glow = new List<Renderer>();
            if (model != null)
            {
                var m = Visual(model, g.transform, new Vector3(0f, modelOffsetY, 0f), 0f, modelScale);
                foreach (var r in m.GetComponentsInChildren<Renderer>()) { glow.Add(r); r.shadowCastingMode = ShadowCastingMode.Off; }
            }
            var bulbPos = Vector3.down * drop;
            bool cold = color.b > color.r;
            var bulb = Prim(PrimitiveType.Sphere, g.transform, "Bulb", bulbPos, Vector3.one * 0.07f, M(cold ? "BulbCold" : "BulbWarm"), false);
            bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            glow.Add(bulb.GetComponent<Renderer>());

            var lg = Group(g.transform, "Light", bulbPos + Vector3.down * 0.06f);
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var light = lg.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.4f;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Hard : LightShadows.None;
            light.shadowStrength = 0.9f;
            light.shadowNearPlane = 0.1f;
            if (shadows) ShadowTier(light, 2);
            if (flicker) lg.AddComponent<LightFlicker>();

            Renderer coneRenderer = null;
            if (cone != null)
            {
                var c = Group(g.transform, "Cone", bulbPos);
                float radius = coneLength * 0.62f;
                c.transform.localScale = new Vector3(radius, coneLength, radius);
                c.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                coneRenderer = c.AddComponent<MeshRenderer>();
                coneRenderer.sharedMaterial = M(cone);
                coneRenderer.shadowCastingMode = ShadowCastingMode.Off;
                coneRenderer.receiveShadows = false;
                c.layer = LayerNoCctv;
            }

            var fixture = g.AddComponent<LampFixture>();
            Set(fixture, "lamp", light);
            Set(fixture, "glow", glow.Cast<Object>().ToArray());
            Set(fixture, "glowColor", color * 1.5f);
            Set(fixture, "cone", coneRenderer);
            return light;
        }

        static void ShadowTier(Light light, int tier)
        {
            var so = new SerializedObject(light.GetUniversalAdditionalLightData());
            var p = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (p == null) return;
            p.intValue = tier;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Light WallLamp(Transform p, string name, Vector3 pos, Color color, float intensity, float range, bool flicker)
        {
            var g = Group(p, name, pos);
            var bulb = Box(g.transform, "Box", Vector3.zero, new Vector3(0.32f, 0.09f, 0.12f), color.b > color.r ? "BulbCold" : "BulbWarm", false);
            bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var light = PointLight(g.transform, "Light", Vector3.down * 0.15f, color, intensity, range);
            if (flicker) light.gameObject.AddComponent<LightFlicker>();
            var fixture = g.AddComponent<LampFixture>();
            Set(fixture, "lamp", light);
            Set(fixture, "glow", new Object[] { bulb.GetComponent<Renderer>() });
            Set(fixture, "glowColor", color * 2f);
            return light;
        }

        static ParticleSystem Dust(Transform p, Vector3 center, Vector3 size, int max)
        {
            var go = Group(p, "Dust", center);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 14f;
            main.startSpeed = 0.02f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.maxParticles = max;
            main.startColor = new Color(1f, 0.9f, 0.75f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = max / 14f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.04f;
            noise.frequency = 0.25f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = M("Dust");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem Rain(Transform p, Vector3 topCenter, float width, float depth, float height)
        {
            var go = Group(p, "Rain", topCenter);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startSpeed = 10f;
            main.startLifetime = height / 10f;
            main.startSize = 0.012f;
            main.maxParticles = 1200;
            main.startColor = new Color(0.55f, 0.65f, 0.8f, 0.4f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 1100f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width, depth, 0.1f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f;
            r.lengthScale = 1f;
            r.sharedMaterial = M("Rain");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static void Loop(Transform p, string name, Vector3 pos, AmbientKind kind, float volume, float spatial = 1f, float maxDistance = 12f, float pitch = 1f)
        {
            var go = Group(p, name, pos);
            var loop = go.AddComponent<AmbientLoop>();
            Set(loop, "kind", kind);
            Set(loop, "volume", volume);
            Set(loop, "spatial", spatial);
            Set(loop, "minDistance", 1f);
            Set(loop, "maxDistance", maxDistance);
            Set(loop, "pitch", pitch);
        }

        static void Reverb(Transform p, Vector3 pos, AudioReverbPreset preset, float min, float max)
        {
            var go = Group(p, "Reverb_" + preset, pos);
            var zone = go.AddComponent<AudioReverbZone>();
            zone.reverbPreset = preset;
            zone.minDistance = min;
            zone.maxDistance = max;
        }

        static ScareEvent Scare(Transform p, string id, ScareKind kind, Vector3 center, Vector3 size, GameStage min, GameStage max, Transform target = null)
        {
            var go = Group(p, id, center);
            go.layer = LayerIgnoreRaycast;
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            var scare = go.AddComponent<ScareEvent>();
            Set(scare, "kind", kind);
            Set(scare, "id", id);
            Set(scare, "minStage", min);
            Set(scare, "maxStage", max);
            if (target != null) Set(scare, "target", target);
            return scare;
        }

        static LoreNote Note(Transform p, string id, Vector3 pos, Vector3 size, float yaw = 0f, string prompt = "Прочитать", GameStage minStage = GameStage.Prologue)
        {
            var (_, title, text) = Story.Note(id);
            return Lore(p, id, title, text, pos, size, yaw, prompt, minStage, "Paper");
        }

        static LoreNote Lore(Transform p, string id, string title, string text, Vector3 pos, Vector3 size, float yaw, string prompt,
            GameStage minStage = GameStage.Prologue, string material = null)
        {
            GameObject go;
            if (material != null) go = Box(p, "Note_" + id, pos, size, material, true, yaw);
            else
            {
                go = Group(p, "Lore_" + id, pos);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                var col = go.AddComponent<BoxCollider>();
                col.size = size;
                col.center = new Vector3(0f, size.y / 2f, 0f);
            }
            var note = go.AddComponent<LoreNote>();
            Set(note, "id", id);
            Set(note, "prompt", prompt);
            Set(note, "title", title);
            Set(note, "text", text);
            Set(note, "minStage", minStage);
            return note;
        }

        static GameObject Shelf(Transform p, Vector3 pos, float yaw, float width, string mat, float[] levels)
        {
            var root = Group(p, "Shelf", pos);
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = root.transform;
            float top = levels[levels.Length - 1] + 0.1f;
            Slab(t, "SideL", new Vector3(-width / 2f, top / 2f, 0f), new Vector3(0.05f, top, 0.45f), mat);
            Slab(t, "SideR", new Vector3(width / 2f, top / 2f, 0f), new Vector3(0.05f, top, 0.45f), mat);
            foreach (float y in levels)
                Slab(t, "Plank", new Vector3(0f, y - 0.02f, 0f), new Vector3(width, 0.04f, 0.45f), mat);
            return root;
        }

        static void Crate(Transform p, Vector3 pos, float size, float yaw = 0f) =>
            Prop("cardboard_box_01", p, pos, yaw, size / 0.42f);

        static GameObject Sack(Transform p, Vector3 pos, float yaw = 0f)
        {
            var root = Group(p, "Sack", pos + Vector3.up * 0.2f);
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Slab(root.transform, "Body", Vector3.zero, new Vector3(0.55f, 0.36f, 0.4f), "Sack");
            Slab(root.transform, "Top", new Vector3(0f, 0.17f, 0f), new Vector3(0.48f, 0.06f, 0.32f), "Sack", false);
            Slab(root.transform, "Tie", new Vector3(0.27f, 0.12f, 0f), new Vector3(0.1f, 0.08f, 0.12f), "Sack", false);
            return root;
        }

        static GameObject Closet(Transform p, string name, Vector3 pos, float yaw)
        {
            var root = Group(p, name, pos);
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = root.transform;
            const float w = 1.0f, h = 2.1f, d = 0.8f, th = 0.05f;
            Box(t, "Back", new Vector3(0f, h / 2f, -d / 2f + th / 2f), new Vector3(w, h, th), "WoodDark");
            Box(t, "Left", new Vector3(-w / 2f + th / 2f, h / 2f, 0f), new Vector3(th, h, d), "WoodDark");
            Box(t, "Right", new Vector3(w / 2f - th / 2f, h / 2f, 0f), new Vector3(th, h, d), "WoodDark");
            Box(t, "Top", new Vector3(0f, h - th / 2f, 0f), new Vector3(w + 0.06f, th, d + 0.04f), "WoodDark");
            Box(t, "DoorLow", new Vector3(0f, 0.635f, d / 2f - th / 2f), new Vector3(w, 1.27f, th), "Wood");
            foreach (float y in new[] { 1.33f, 1.53f, 1.73f, 1.93f })
                Box(t, "Slat", new Vector3(0f, y, d / 2f - th / 2f), new Vector3(w, 0.12f, th), "Wood");
            Box(t, "Slat", new Vector3(0f, 2.06f, d / 2f - th / 2f), new Vector3(w, 0.08f, th), "Wood");
            Box(t, "Handle", new Vector3(0.38f, 1.05f, d / 2f + 0.01f), new Vector3(0.03f, 0.14f, 0.03f), "Brass", false);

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
                    Box(t, "Paper", new Vector3(0f, 0.003f, 0f), new Vector3(0.21f, 0.004f, 0.29f), "Paper", false);
                    Box(t, "Stain", new Vector3(0.04f, 0.006f, 0.06f), new Vector3(0.07f, 0.001f, 0.07f), "Coffee", false);
                    break;
                case PickupKind.Beans:
                    Box(t, "Bag", new Vector3(0f, 0.11f, 0f), new Vector3(0.16f, 0.22f, 0.09f), "BeansBag", false);
                    Box(t, "Label", new Vector3(0f, 0.13f, 0f), new Vector3(0.12f, 0.07f, 0.094f), "Label", false);
                    Box(t, "Fold", new Vector3(0f, 0.23f, 0f), new Vector3(0.16f, 0.03f, 0.05f), "BeansBag", false);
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
                case PickupKind.Flashlight:
                    Prop("vintage_flashlight", t, Vector3.zero, 0f, 1f, Col.None, false);
                    break;
                case PickupKind.Fuse:
                    Prim(PrimitiveType.Cylinder, t, "Body", new Vector3(0f, 0.025f, 0f), new Vector3(0.05f, 0.05f, 0.05f), M("Ceramic"), false, new Vector3(0f, 0f, 90f));
                    Prim(PrimitiveType.Cylinder, t, "CapL", new Vector3(-0.055f, 0.025f, 0f), new Vector3(0.055f, 0.012f, 0.055f), M("Brass"), false, new Vector3(0f, 0f, 90f));
                    Prim(PrimitiveType.Cylinder, t, "CapR", new Vector3(0.055f, 0.025f, 0f), new Vector3(0.055f, 0.012f, 0.055f), M("Brass"), false, new Vector3(0f, 0f, 90f));
                    break;
                case PickupKind.Ingredient:
                    if (id == NightTwo.Salt)
                    {
                        Box(t, "Pack", new Vector3(0f, 0.08f, 0f), new Vector3(0.1f, 0.16f, 0.06f), "Paper", false);
                        Box(t, "Band", new Vector3(0f, 0.09f, 0f), new Vector3(0.102f, 0.05f, 0.062f), "LedRed", false);
                    }
                    else
                    {
                        Box(t, "Bag", new Vector3(0f, 0.1f, 0f), new Vector3(0.16f, 0.2f, 0.1f), "Paper", false);
                        Box(t, "Fold", new Vector3(0f, 0.21f, 0f), new Vector3(0.16f, 0.03f, 0.05f), "Paper", false);
                        Box(t, "Label", new Vector3(0f, 0.11f, 0f), new Vector3(0.12f, 0.06f, 0.102f), "Label", false);
                    }
                    break;
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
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

        static CodeSafe WallSafe(Transform p, Vector3 pos)
        {
            var root = Group(p, "CodeSafe", pos);
            var t = root.transform;
            Box(t, "Stand", new Vector3(0f, 0.47f, 0f), new Vector3(0.42f, 0.94f, 0.62f), "MetalDark");
            Box(t, "Back", new Vector3(0.19f, 1.2f, 0f), new Vector3(0.02f, 0.5f, 0.56f), "MetalDark", false);
            Box(t, "Top", new Vector3(0f, 1.44f, 0f), new Vector3(0.4f, 0.02f, 0.56f), "MetalDark", false);
            Box(t, "Bottom", new Vector3(0f, 0.96f, 0f), new Vector3(0.4f, 0.02f, 0.56f), "MetalDark", false);
            Box(t, "SideL", new Vector3(0f, 1.2f, -0.27f), new Vector3(0.4f, 0.5f, 0.02f), "MetalDark", false);
            Box(t, "SideR", new Vector3(0f, 1.2f, 0.27f), new Vector3(0.4f, 0.5f, 0.02f), "MetalDark", false);
            var pivot = Group(t, "DoorPivot", new Vector3(-0.2f, 1.2f, -0.28f));
            Box(pivot.transform, "Door", new Vector3(-0.015f, 0f, 0.28f), new Vector3(0.03f, 0.48f, 0.56f), "Metal", false);
            Box(pivot.transform, "Keypad", new Vector3(-0.035f, 0.04f, 0.4f), new Vector3(0.012f, 0.15f, 0.11f), "MetalDark", false);
            Box(pivot.transform, "Led", new Vector3(-0.042f, 0.14f, 0.4f), new Vector3(0.01f, 0.02f, 0.02f), "LedRed", false);
            Box(pivot.transform, "Handle", new Vector3(-0.05f, -0.07f, 0.4f), new Vector3(0.03f, 0.03f, 0.12f), "Brass", false);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(-0.02f, 1.2f, 0f);
            col.size = new Vector3(0.44f, 0.52f, 0.6f);
            var key = Pickup(t, PickupKind.BasementKey, "cafe_key", new Vector3(0.02f, 0.975f, 0f), false);
            key.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var keyCol = key.GetComponent<BoxCollider>();
            keyCol.size = new Vector3(0.3f, 0.2f, 0.3f);
            keyCol.center = new Vector3(0f, 0.08f, 0f);
            key.SetActive(false);
            var safe = root.AddComponent<CodeSafe>();
            Set(safe, "door", pivot.transform);
            Set(safe, "content", key);
            Set(safe, "source", Audio3D(t, "Audio_Safe", 10f));
            return safe;
        }

        static InfoObject Info(GameObject go, string prompt, string message, bool lockedSound = false)
        {
            var info = go.AddComponent<InfoObject>();
            Set(info, "prompt", prompt);
            Set(info, "message", message);
            Set(info, "lockedDoorSound", lockedSound);
            return info;
        }

        static GameObject InfoProp(Transform p, string id, Vector3 pos, float yaw, string prompt, string message, float scale = 1f)
        {
            var go = Prop(id, p, pos, yaw, scale, Col.Box, false);
            Info(go, prompt, message);
            return go;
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
            Box(sack.transform, "Stamp", new Vector3(0f, 0f, 0.205f), new Vector3(0.3f, 0.22f, 0.01f), "Label", false);
            Box(sack.transform, "Mark", new Vector3(0f, 0f, 0.212f), new Vector3(0.1f, 0.1f, 0.004f), "MonsterDark", false);
        }

        static void Cup(Transform p, Vector3 pos)
        {
            var c = Prim(PrimitiveType.Cylinder, p, "Cup", pos + Vector3.up * 0.045f, new Vector3(0.08f, 0.045f, 0.08f), M("Ceramic"), false);
            c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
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

        static GameObject ShadowFigure(Transform parent, string name, Vector3 pos, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(shadowPrefab, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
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

            var ui = (GameObject)PrefabUtility.InstantiatePrefab(gameplayUIPrefab);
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
            Set(director, "interlude", ui.GetComponentInChildren<IntroScreen>(true));
            var vision = directorGo.AddComponent<CaffeineVision>();
            Set(vision, "caffeineVolume", caffeineVolume);
            Set(vision, "overdoseVolume", overdoseVolume);
            Set(vision, "sensesAmbientBoost", basement ? new Color(0.3f, 0.28f, 0.27f) : new Color(0.12f, 0.11f, 0.1f));
            var hallucinations = directorGo.AddComponent<Hallucinations>();
            Set(hallucinations, "shadow", ShadowFigure(directorGo.transform, "Hallucination", Vector3.zero, 0f));
            var music = Group(directorGo.transform, "Music");
            music.AddComponent<MusicDirector>();
            music.GetComponent<AudioSource>().playOnAwake = false;
            return director;
        }

        static void Street(Transform p, float x0, float x1)
        {
            var street = Group(p, "Street").transform;
            float cx = (x0 + x1) / 2f, w = x1 - x0;
            Slab(street, "Sidewalk", new Vector3(cx, -0.12f, -1.6f), new Vector3(w, 0.2f, 3f), "FloorBasement", false);
            Slab(street, "Road", new Vector3(cx, -0.3f, -6f), new Vector3(w, 0.2f, 6f), "Asphalt", false);
            Slab(street, "Facade", new Vector3(cx, 4f, -9.2f), new Vector3(w, 9f, 0.4f), "WallBasement", false);
            var rnd = new System.Random(5);
            for (float x = x0 + 1.5f; x < x1 - 1f; x += 3.2f)
                for (int floor = 0; floor < 2; floor++)
                {
                    bool lit = rnd.NextDouble() < 0.25;
                    Slab(street, "FacadeWindow", new Vector3(x, 1.8f + floor * 3f, -8.98f), new Vector3(1.2f, 1.4f, 0.05f), lit ? "StreetGlow" : "Street", false);
                }
            foreach (float x in new[] { x0 + 4f, cx + 2f, x1 - 4f })
            {
                Slab(street, "Pole", new Vector3(x, 2.4f, -2.6f), new Vector3(0.12f, 5f, 0.12f), "MetalDark", false);
                Slab(street, "Arm", new Vector3(x, 4.85f, -2.2f), new Vector3(0.1f, 0.1f, 0.9f), "MetalDark", false);
                Slab(street, "Head", new Vector3(x, 4.75f, -1.8f), new Vector3(0.35f, 0.08f, 0.25f), "StreetGlow", false);
            }
        }

        static Light StreetSpot(Transform p, Vector3 pos, Vector3 aim)
        {
            var go = Group(p, "StreetLight", pos);
            go.transform.rotation = Quaternion.LookRotation(aim - pos);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = StreetLight;
            light.intensity = 7f;
            light.range = 12f;
            light.spotAngle = 70f;
            light.innerSpotAngle = 30f;
            light.shadows = LightShadows.Hard;
            light.shadowStrength = 0.95f;
            ShadowTier(light, 1);
            return light;
        }

        static void BuildMainMenuScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupRenderSettings(new Color(0.06f, 0.055f, 0.06f), 0.045f);
            var set = Group(null, "MenuSet").transform;
            const float H = 3f;

            Floor(set, "Floor", -4f, -3f, 4f, 3f, "FloorCafe");
            Ceiling(set, -4f, -3f, 4f, 3f, H);
            WallX(set, 2.6f, -4f, 4f, H, HallLook, HallLook, Window(-2.6f, -0.4f));
            WallZ(set, -3f, -3f, 2.6f, H, HallLook, HallLook);
            WindowFrame(set, -2.6f, -0.4f, 2.6f, 0.9f, 2.3f);
            var outside = Group(set, "Outside").transform;
            outside.localPosition = new Vector3(0f, 0f, 2.6f);
            outside.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Street(outside, -6f, 6f);
            Rain(set, new Vector3(-1.5f, 4f, 4.5f), 6f, 3f, 5f);
            StreetSpot(set, new Vector3(-1.5f, 3.6f, 5f), new Vector3(0.3f, 0.6f, 0.9f));

            Prop("round_wooden_table_02", set, new Vector3(0.3f, 0f, 0.8f));
            Prop("painted_wooden_chair_01", set, new Vector3(0.3f, 0f, 1.5f), 0f);
            Prop("painted_wooden_chair_01", set, new Vector3(1.15f, 0f, 0.55f), 100f);
            Prop("potted_plant_02", set, new Vector3(-2.5f, 0f, 2.1f));
            Prop("hanging_picture_frame_01", set, new Vector3(-2.89f, 1.7f, 0.8f), -90f, 1f, Col.None);
            Prop("standing_chalkboard_01", set, new Vector3(2.6f, 0f, 1.8f), -20f);
            Cup(set, new Vector3(0.15f, 0.75f, 0.65f));
            Prim(PrimitiveType.Cylinder, set, "Saucer", new Vector3(0.15f, 0.752f, 0.65f), new Vector3(0.16f, 0.004f, 0.16f), M("Ceramic"), false);
            Prim(PrimitiveType.Cylinder, set, "Coffee", new Vector3(0.15f, 0.835f, 0.65f), new Vector3(0.07f, 0.002f, 0.07f), M("Coffee"), false);
            Box(set, "BeansBag", new Vector3(0.5f, 0.86f, 0.9f), new Vector3(0.16f, 0.22f, 0.09f), "BeansBag", false, 20f);
            Box(set, "Page", new Vector3(0.35f, 0.753f, 1.0f), new Vector3(0.21f, 0.004f, 0.29f), "Paper", false, -15f);
            Prop("croissant", set, new Vector3(0.55f, 0.75f, 0.6f), 30f, 1f, Col.None);

            var guest = (GameObject)PrefabUtility.InstantiatePrefab(guestPrefab);
            guest.transform.position = new Vector3(0.3f, 0f, 1.45f);
            guest.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            guest.transform.position += SeatFit.For(guest.transform, guest.transform.rotation, 0.05f);
            Object.DestroyImmediate(guest.GetComponent<GuestActor>());

            Lamp(set, "Lamp", "hanging_industrial_lamp", new Vector3(0.3f, H, 0.8f), 0.95f, WarmLight, 9f, 6f, 120f, true, "ConeWarm", 1.4f, true, 0.75f);
            Loop(set, "Rain", new Vector3(-1.5f, 1.6f, 2.4f), AmbientKind.Rain, 0.4f, 0.6f, 14f);
            Loop(set, "RoomTone", Vector3.zero, AmbientKind.RoomTone, 0.1f, 0f);
            Dust(set, new Vector3(0f, 1.5f, 0.5f), new Vector3(5f, 2.5f, 4f), 120);

            var camGo = Group(null, "MenuCamera", new Vector3(0.9f, 1.35f, -1.7f));
            camGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.4f, 0.95f, 0.9f) - camGo.transform.position);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 55f;
            cam.farClipPlane = 30f;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            SetupQualityCamera(data);
            camGo.AddComponent<RetroPixelation>();
            camGo.AddComponent<MenuCameraDrift>();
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

        static void TableSet(Transform p, Vector3 pos, bool north = true, bool south = true)
        {
            Prop("round_wooden_table_02", p, pos);
            if (south) Prop("painted_wooden_chair_01", p, pos + new Vector3(0f, 0f, -0.62f), 180f + Random.Range(-12f, 12f));
            if (north) Prop("painted_wooden_chair_01", p, pos + new Vector3(0f, 0f, 0.62f), Random.Range(-12f, 12f));
        }

        static void BuildCafeScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupRenderSettings(new Color(0.25f, 0.22f, 0.2f), 0.022f);
            Random.InitState(42);
            const float H = 3f;

            var level = Group(null, "Level").transform;
            var structure = Group(level, "Structure").transform;
            var ceiling = NotWalkableGroup(level, "Ceiling").transform;
            var furniture = NotWalkableGroup(level, "Furniture").transform;
            var interact = NotWalkableGroup(level, "Interactables").transform;
            var items = Group(level, "Items").transform;
            var decor = Group(null, "Decor").transform;
            var audio = Group(null, "Audio").transform;
            var scares = Group(null, "Scares").transform;

            Floor(structure, "Floor_Hall", 0f, 0f, 14f, 15f, "FloorCafe");
            Floor(structure, "Floor_Entrance", -6f, 0f, 0f, 7f, "FloorCafe");
            Floor(structure, "Floor_Kitchen", -6f, 7f, 0f, 15f, "FloorTile");
            Floor(structure, "Floor_Back", 14f, 0f, 20f, 15f, "FloorTile");
            Slab(decor, "Rug", new Vector3(-3f, 0.004f, 3.4f), new Vector3(2.2f, 0.008f, 3.2f), "Carpet", false);
            Slab(decor, "RugBar", new Vector3(7.5f, 0.004f, 12.5f), new Vector3(7f, 0.008f, 1.6f), "Carpet", false);
            Ceiling(ceiling, -6f, 0f, 20f, 15f, H);

            WallX(structure, 0f, -6f, 0f, H, HallLook, HallLook, Door(-3.7f, -2.3f));
            WallX(structure, 0f, 0f, 14f, H, HallLook, HallLook, Window(2.2f, 4.8f), Window(8.2f, 10.8f));
            WallX(structure, 0f, 14f, 20f, H, CorridorLook, CorridorLook);
            WallX(structure, 15f, -6f, 0f, H, KitchenLook, KitchenLook);
            WallX(structure, 15f, 0f, 14f, H, HallLook, HallLook);
            WallX(structure, 15f, 14f, 20f, H, StorageLook, StorageLook);
            WallZ(structure, -6f, 0f, 7f, H, HallLook, HallLook);
            WallZ(structure, -6f, 7f, 15f, H, KitchenLook, KitchenLook);
            WallZ(structure, 20f, 0f, 10f, H, CorridorLook, CorridorLook);
            WallZ(structure, 20f, 10f, 15f, H, StorageLook, StorageLook);
            WallZ(structure, 0f, 0f, 7f, H, HallLook, HallLook, Door(2f, 4.4f));
            WallZ(structure, 0f, 7f, 15f, H, KitchenLook, HallLook, Door(11.5f, 13.3f));
            WallX(structure, 7f, -6f, 0f, H, HallLook, KitchenLook, Door(-4.6f, -2.8f));
            WallZ(structure, 14f, 0f, 10f, H, HallLook, CorridorLook, Door(3f, 4.8f));
            WallZ(structure, 14f, 10f, 15f, H, HallLook, StorageLook, Door(12f, 13.8f));
            WallX(structure, 10f, 14f, 20f, H, CorridorLook, StorageLook, Door(16f, 17.8f));
            WindowFrame(structure, 2.2f, 4.8f, 0f, 0.9f, 2.3f);
            WindowFrame(structure, 8.2f, 10.8f, 0f, 0.9f, 2.3f);
            Street(decor, -8f, 22f);
            Rain(decor, new Vector3(7f, 4.5f, -2.5f), 30f, 4f, 5f);

            TableSet(furniture, new Vector3(2.5f, 0f, 2.5f));
            TableSet(furniture, new Vector3(6.5f, 0f, 2.5f));
            TableSet(furniture, new Vector3(10.5f, 0f, 2.5f));
            TableSet(furniture, new Vector3(4.5f, 0f, 6.6f), true, false);
            Prop("painted_wooden_chair_01", furniture, new Vector3(4.5f, 0f, 5.85f), 180f);
            TableSet(furniture, new Vector3(9f, 0f, 6.6f));
            Prop("sofa_02", furniture, new Vector3(13.45f, 0f, 7.5f), 90f);
            Prop("coffee_table_round_01", furniture, new Vector3(12.2f, 0f, 7.5f), 0f, 0.7f);
            foreach (var pos in new[] { new Vector3(0.6f, 0f, 0.6f), new Vector3(13.4f, 0f, 0.6f), new Vector3(13.4f, 0f, 9.4f) })
                Prop("potted_plant_02", furniture, pos, Random.Range(0f, 360f));
            Prop("potted_plant_04", decor, new Vector3(3.3f, 0.86f, 0.15f), 0f, 1f, Col.None);
            Prop("potted_plant_04", decor, new Vector3(9.7f, 0.86f, 0.15f), 0f, 1f, Col.None);
            foreach (float x in new[] { 3.6f, 6.3f, 11.6f })
                Prop("bar_chair_round_01", furniture, new Vector3(x, 0f, 9.55f), Random.Range(0f, 360f));
            Prop("WetFloorSign_01", furniture, new Vector3(1.2f, 0f, 12.6f), 30f);

            var chalk = InfoProp(interact, "standing_chalkboard_01", new Vector3(0.75f, 0f, 7.6f), -90f, "Прочитать меню",
                "МЕНЮ «УГОЛЁК»\nЭспрессо · Капучино · Раф · Какао\nНОВИНКА: «Чёрная арабика» — бодрит до самого утра!\n\nМелом внизу, детским почерком: «Папа, приходи домой».");
            var photo = InfoProp(interact, "hanging_picture_frame_01", new Vector3(0.12f, 1.7f, 9.6f), -90f, "Рассмотреть фото", Story.Photo);
            InfoProp(interact, "hanging_picture_frame_02", new Vector3(13.88f, 1.75f, 7.5f), 90f, "Рассмотреть фото", Story.PhotoOpening);
            InfoProp(interact, "wall_clock", new Vector3(7f, 2.45f, 14.88f), 0f, "Посмотреть на часы", "23:40. Секундная стрелка дрожит на месте.\nЧасы идут, но время — нет.");
            InfoProp(interact, "vintage_grandfather_clock_01", new Vector3(-5.6f, 0f, 6.3f), -90f, "Осмотреть часы", Story.GrandfatherClock);

            var tableCup = Prim(PrimitiveType.Cylinder, interact, "TableFourCup", new Vector3(4.65f, 0.795f, 6.8f), new Vector3(0.09f, 0.045f, 0.09f), M("Ceramic"));
            Prim(PrimitiveType.Cylinder, tableCup.transform, "Coffee", new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.05f, 0.8f), M("Coffee"), false);
            Info(tableCup, "Посмотреть на чашку", Story.TableFour);

            Slab(furniture, "BarCounter", new Vector3(7.75f, 0.525f, 10.4f), new Vector3(9.5f, 1.05f, 0.8f), "Wood");
            Slab(furniture, "BarTop", new Vector3(7.75f, 1.075f, 10.4f), new Vector3(9.7f, 0.05f, 0.95f), "Marble");
            Slab(furniture, "BarKick", new Vector3(7.75f, 0.08f, 9.98f), new Vector3(9.5f, 0.16f, 0.06f), "MetalDark", false);
            Slab(furniture, "BackCounter", new Vector3(7f, 0.475f, 14.55f), new Vector3(10f, 0.95f, 0.7f), "Wood");
            Slab(furniture, "BackTop", new Vector3(7f, 0.975f, 14.55f), new Vector3(10.1f, 0.05f, 0.75f), "Marble");
            Slab(furniture, "CupShelf", new Vector3(7f, 1.88f, 14.75f), new Vector3(10f, 0.04f, 0.3f), "WoodDark");
            Slab(furniture, "CupShelf2", new Vector3(7f, 2.3f, 14.75f), new Vector3(10f, 0.04f, 0.3f), "WoodDark");
            for (int i = 0; i < 9; i++) Cup(decor, new Vector3(2.6f + i * 0.5f, 1.9f, 14.75f));
            Prop("tea_set_01", decor, new Vector3(9.6f, 1.9f, 14.72f), 0f, 0.8f, Col.None);
            Prop("wine_bottles_01", decor, new Vector3(2.6f, 2.32f, 14.75f), 0f, 1f, Col.None);
            Prop("russian_food_cans_01", decor, new Vector3(5f, 2.32f, 14.75f), 0f, 1f, Col.None);
            Prop("vintage_electric_kettle", decor, new Vector3(11.2f, 1f, 14.5f), 0f, 1f, Col.None);
            Prop("vintage_microwave", furniture, new Vector3(4.3f, 1f, 14.55f), 180f, 0.5f);
            Prop("jug_01", decor, new Vector3(3.6f, 1.1f, 10.4f), 40f, 1f, Col.None);
            Prop("wooden_cutting_board", decor, new Vector3(11.6f, 1.1f, 10.4f), 10f, 1f, Col.None);

            var vitrine = Box(furniture, "Vitrine", new Vector3(9.8f, 1.32f, 10.4f), new Vector3(1.6f, 0.45f, 0.6f), "Glass");
            vitrine.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Info(vitrine, "Рассмотреть витрину", Story.Vitrine);
            Prop("carrot_cake", decor, new Vector3(9.25f, 1.1f, 10.4f), 0f, 1f, Col.None);
            Prop("strawberry_chocolate_cake", decor, new Vector3(9.75f, 1.1f, 10.45f), 0f, 1f, Col.None);
            Prop("croissant", decor, new Vector3(10.15f, 1.1f, 10.3f), 25f, 1f, Col.None);
            for (int i = 0; i < 3; i++)
                Box(decor, "ArabicaPack", new Vector3(10.25f + i * 0.17f, 1.21f, 10.5f), new Vector3(0.14f, 0.2f, 0.08f), "BeansBag", false, i * 7f);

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
            Visual("CashRegister_01", register, new Vector3(-0.05f, 0f, -0.1f), 180f, 0.6f);
            var regCol = register.gameObject.AddComponent<BoxCollider>();
            regCol.center = new Vector3(0f, 0.25f, 0f);
            regCol.size = new Vector3(0.5f, 0.5f, 0.5f);
            var drawer = Box(register, "Drawer", new Vector3(0f, 0.04f, 0.28f), new Vector3(0.4f, 0.08f, 0.3f), "Metal", false);
            Set(register.gameObject.AddComponent<CashRegister>(), "drawer", drawer.transform);
            Lore(interact, "note_vera", Story.Note("note_vera").title, Story.Note("note_vera").text,
                new Vector3(5.65f, 1.102f, 10.25f), new Vector3(0.2f, 0.004f, 0.15f), 12f, "Прочитать записку", GameStage.Prologue, "Paper");

            var machine = Group(interact, "CoffeeMachine", new Vector3(7f, 1f, 14.5f)).transform;
            Box(machine, "Body", new Vector3(0f, 0.3f, 0f), new Vector3(0.8f, 0.6f, 0.5f), "Metal");
            Box(machine, "Top", new Vector3(0f, 0.63f, 0.05f), new Vector3(0.8f, 0.06f, 0.4f), "MetalDark");
            Box(machine, "Panel", new Vector3(0f, 0.46f, -0.255f), new Vector3(0.7f, 0.2f, 0.01f), "MetalDark", false);
            Box(machine, "Gauge", new Vector3(0.2f, 0.47f, -0.262f), new Vector3(0.09f, 0.09f, 0.01f), "Brass", false);
            Box(machine, "GroupHead", new Vector3(-0.12f, 0.32f, -0.3f), new Vector3(0.14f, 0.1f, 0.14f), "Brass", false);
            Box(machine, "Wand", new Vector3(0.28f, 0.25f, -0.3f), new Vector3(0.02f, 0.22f, 0.02f), "Metal", false);
            Box(machine, "Tray", new Vector3(0f, 0.02f, -0.32f), new Vector3(0.6f, 0.03f, 0.2f), "MetalDark", false);
            Box(machine, "Led", new Vector3(-0.28f, 0.47f, -0.262f), new Vector3(0.03f, 0.03f, 0.01f), "LedGreen", false);
            var machineCup = Prim(PrimitiveType.Cylinder, machine, "ReadyCup", new Vector3(-0.12f, 0.08f, -0.32f), new Vector3(0.09f, 0.045f, 0.09f), M("Ceramic"), false);
            var coffee = machine.gameObject.AddComponent<CoffeeMachine>();
            Set(coffee, "machineSource", Audio3D(machine, "Audio_Machine", 20f));
            Set(coffee, "cupInMachine", machineCup);

            var grinder = Group(interact, "CoffeeGrinder", new Vector3(9.6f, 1f, 14.5f)).transform;
            Box(grinder, "Base", new Vector3(0f, 0.16f, 0f), new Vector3(0.24f, 0.32f, 0.26f), "MetalDark");
            Prim(PrimitiveType.Cylinder, grinder, "Hopper", new Vector3(0f, 0.44f, 0f), new Vector3(0.2f, 0.12f, 0.2f), M("Glass"), false);
            Prim(PrimitiveType.Cylinder, grinder, "Beans", new Vector3(0f, 0.4f, 0f), new Vector3(0.17f, 0.07f, 0.17f), M("BeansBag"), false);
            Set(grinder.gameObject.AddComponent<CoffeeGrinder>(), "grinderSource", Audio3D(grinder, "Audio_Grinder", 25f));

            var frontDoor = Box(interact, "FrontDoor", new Vector3(-3f, 1.1f, 0.02f), new Vector3(1.4f, 2.2f, 0.08f), "Door");
            Box(frontDoor.transform, "DoorGlass", new Vector3(0f, 0.45f, -0.045f), new Vector3(0.7f, 0.6f, 0.01f), "Glass", false);
            Box(frontDoor.transform, "Handle", new Vector3(0.55f, 0f, 0.06f), new Vector3(0.04f, 0.3f, 0.04f), "Brass", false);
            Box(frontDoor.transform, "Sign", new Vector3(0f, 0.45f, 0.05f), new Vector3(0.4f, 0.16f, 0.01f), "Paper", false);
            Info(frontDoor, "Открыть входную дверь", "Заперто. Замок заклинило изнутри.\nНа табличке перевёрнуто: «ОТКРЫТО».\nВыход один — сварить «Последний заказ».", true);
            Box(decor, "ExitSign", new Vector3(-3f, 2.45f, 0.13f), new Vector3(0.5f, 0.16f, 0.04f), "ExitSign", false);
            Slab(furniture, "Bench", new Vector3(-5.6f, 0.225f, 3.5f), new Vector3(0.5f, 0.45f, 2.5f), "WoodDark");
            Prop("korean_fire_extinguisher_01", furniture, new Vector3(-0.3f, 0f, 0.4f), 0f);
            Prop("trashbag", furniture, new Vector3(-5.5f, 0f, 0.5f), 20f);

            var switchGroup = Group(interact, "LightSwitch", new Vector3(-0.16f, 1.4f, 5.8f));
            Visual("power_box_01", switchGroup.transform, Vector3.zero, 90f);
            var swCol = switchGroup.AddComponent<BoxCollider>();
            swCol.size = new Vector3(0.12f, 0.5f, 0.36f);
            var lever = Box(switchGroup.transform, "Lever", new Vector3(-0.09f, -0.12f, 0.1f), new Vector3(0.06f, 0.16f, 0.04f), "Poster", false);
            Set(switchGroup.AddComponent<LightSwitch>(), "lever", lever.transform);

            Slab(furniture, "KitchenCounterN", new Vector3(-4f, 0.45f, 14.55f), new Vector3(3.6f, 0.9f, 0.7f), "Metal");
            Slab(furniture, "KitchenCounterW", new Vector3(-5.55f, 0.45f, 10.5f), new Vector3(0.7f, 0.9f, 4f), "Metal");
            Box(decor, "Sink", new Vector3(-4.5f, 0.905f, 14.55f), new Vector3(0.6f, 0.02f, 0.45f), "MetalDark", false);
            var fridge = Slab(furniture, "Fridge", new Vector3(-1f, 1f, 14.4f), new Vector3(0.9f, 2f, 0.8f), "Metal");
            Box(fridge.transform, "Handle", new Vector3(0.35f, 0.1f, -0.42f), new Vector3(0.04f, 0.5f, 0.04f), "MetalDark", false);
            Prop("vintage_microwave", furniture, new Vector3(-5.55f, 0.9f, 12.9f), -90f, 0.5f);
            Prop("wooden_cutting_board", decor, new Vector3(-5.5f, 0.9f, 10.2f), 90f, 1f, Col.None);
            Prop("steel_frame_shelves_02", furniture, new Vector3(-0.35f, 0f, 9.6f), 90f);
            Prop("plastic_broom", furniture, new Vector3(-0.35f, 0f, 8.6f), 90f);
            Prop("trashbag", furniture, new Vector3(-0.5f, 0f, 10.7f), 70f);
            Prop("cardboard_box_01", furniture, new Vector3(-2.6f, 0f, 14.6f), 10f);
            Closet(interact, "HidingCloset_Kitchen", new Vector3(-1f, 0f, 7.55f), 0f);
            Note(interact, "note_news2015", new Vector3(-1f, 1.45f, 13.99f), new Vector3(0.22f, 0.3f, 0.005f), 0f, "Прочитать вырезку");

            for (int i = 0; i < 3; i++)
            {
                var locker = Slab(furniture, "StaffLocker", new Vector3(19.65f, 0.95f, 6.2f + i * 0.62f), new Vector3(0.5f, 1.9f, 0.6f), "Shutter");
                Box(locker.transform, "Vent", new Vector3(-0.255f, 0.6f, 0f), new Vector3(0.01f, 0.2f, 0.4f), "MetalDark", false);
            }
            Info(Slab(interact, "StaffLocker_Arkady", new Vector3(19.65f, 0.95f, 8.06f), new Vector3(0.5f, 1.9f, 0.6f), "Rust", true, 0f, false),
                "Открыть шкафчик", Story.StaffLocker);
            Note(interact, "note_schedule", new Vector3(19.89f, 1.5f, 5.3f), new Vector3(0.005f, 0.3f, 0.22f), 0f, "Прочитать график");
            Closet(interact, "HidingCloset_Corridor", new Vector3(19.45f, 0f, 2.2f), -90f);
            WallSafe(interact, new Vector3(19.78f, 0f, 4.5f));
            var toilet = Box(interact, "ToiletDoor", new Vector3(16.5f, 1.05f, 0.14f), new Vector3(1f, 2.1f, 0.08f), "Door");
            Info(toilet, "Открыть туалет", "Заперто изнутри. Кто-то тихо скребётся о дверь...\nПотом — шёпот: «как обычно».", true);
            Prop("WetFloorSign_01", furniture, new Vector3(14.6f, 0f, 0.6f), -40f);
            Prop("plastic_broom", furniture, new Vector3(15.2f, 0f, 0.35f), 180f);
            Prop("fire_alarm", decor, new Vector3(14.12f, 1.6f, 1.5f), -90f, 1f, Col.None);

            Shelf(furniture, new Vector3(17f, 0f, 14.6f), 0f, 4f, "Rust", new[] { 0.4f, 1.0f, 1.6f });
            Sack(furniture, new Vector3(15.6f, 1.0f, 14.6f));
            Sack(furniture, new Vector3(18.2f, 0.4f, 14.6f));
            Crate(furniture, new Vector3(16.8f, 1.6f, 14.6f), 0.4f);
            Sack(furniture, new Vector3(15f, 0f, 11f), 15f);
            Sack(furniture, new Vector3(15.1f, 0f, 11.6f), -10f);
            Sack(furniture, new Vector3(15.05f, 0.4f, 11.3f), 5f);
            ArabicaSack(furniture, new Vector3(15.7f, 0f, 9.4f), -80f);
            ArabicaSack(furniture, new Vector3(15.7f, 0f, 8.8f), -95f);
            ArabicaSack(furniture, new Vector3(15.7f, 0.4f, 9.1f), -88f);
            Prop("wooden_crate_02", furniture, new Vector3(18.8f, 0f, 11.0f), 90f);
            Prop("cardboard_box_01", furniture, new Vector3(18.6f, 0.46f, 11.0f), 15f);
            Note(interact, "note_storage", new Vector3(14.12f, 1.6f, 11.8f), new Vector3(0.005f, 0.3f, 0.22f), 0f, "Прочитать объявление");
            Note(interact, "note_complaints", new Vector3(12.05f, 0.345f, 7.75f), new Vector3(0.18f, 0.03f, 0.25f), 20f, "Полистать книгу жалоб");
            var basementDoor = Box(interact, "BasementDoor", new Vector3(19.86f, 1.05f, 12.5f), new Vector3(0.1f, 2.1f, 1.1f), "Door");
            Box(basementDoor.transform, "Handle", new Vector3(-0.07f, 0f, -0.4f), new Vector3(0.04f, 0.04f, 0.14f), "Brass", false);
            var toBasement = basementDoor.AddComponent<SceneExit>();
            Set(toBasement, "targetScene", Scenes.Basement);
            Set(toBasement, "targetSpawn", "Spawn_Stairs");
            Set(toBasement, "activeStage", GameStage.Act1);
            Set(toBasement, "stageAfterExit", GameStage.Act2);
            Set(toBasement, "requiresKey", true);
            Set(toBasement, "requiredPages", GameSession.CafePages);
            Set(toBasement, "prompt", "Спуститься в подвал");

            Pickup(items, PickupKind.Flashlight, Flashlight.PickupId, new Vector3(6.8f, 1.1f, 10.6f), false);
            Pickup(items, PickupKind.RecipePage, "cafe_page1", new Vector3(10.5f, 0.752f, 2.5f), false, Story.RecipePages[0]);
            Pickup(items, PickupKind.RecipePage, "cafe_page2", new Vector3(-5.55f, 0.902f, 9.2f), true, Story.RecipePages[1]);
            Pickup(items, PickupKind.ArabicaLabel, "cafe_label1", new Vector3(15.05f, 0.8f, 11.3f), false, Story.ArabicaLabels[0]);
            Pickup(items, PickupKind.ArabicaLabel, "cafe_label2", new Vector3(11.5f, 0.01f, 11.3f), true, Story.ArabicaLabels[1]);
            Pickup(items, PickupKind.ArabicaLabel, "cafe_label3", new Vector3(15.4f, 0.01f, 0.6f), true, Story.ArabicaLabels[2]);
            Pickup(items, PickupKind.Beans, "cafe_beans4", new Vector3(12.3f, 0.345f, 7.2f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans5", new Vector3(17.5f, 1.6f, 14.55f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans6", new Vector3(-5.55f, 0.9f, 11.8f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans1", new Vector3(3f, 1f, 14.5f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans2", new Vector3(16f, 1.0f, 14.55f), false);
            Pickup(items, PickupKind.Beans, "cafe_beans3", new Vector3(-5.6f, 0.45f, 2.2f), false);
            Pickup(items, PickupKind.Water, "cafe_water1", new Vector3(-3.2f, 0.9f, 14.5f), false);
            Pickup(items, PickupKind.Water, "cafe_water2", new Vector3(9f, 0.752f, 6.6f), false);

            var lights = Group(null, "Lights").transform;
            var mainLights = new List<Light>();
            var tableLamps = new Dictionary<Vector2, Transform>();
            foreach (var t in new[] { new Vector2(2.5f, 2.5f), new Vector2(6.5f, 2.5f), new Vector2(10.5f, 2.5f), new Vector2(4.5f, 6.6f), new Vector2(9f, 6.6f) })
            {
                var l = Lamp(lights, "TableLamp", "hanging_industrial_lamp", new Vector3(t.x, H, t.y), 0.95f, WarmLight, 11f, 7f, 120f, true, "ConeWarm", 1.25f, false, 0.75f);
                mainLights.Add(l);
                tableLamps[t] = l.transform.parent;
            }
            mainLights.Add(Lamp(lights, "BarLamp", "modern_ceiling_lamp_01", new Vector3(5.5f, H, 12.4f), 0.95f, WarmLight, 10f, 7f, 120f, true, "ConeWarm", 1.9f, false, 1f, -1.17f));
            mainLights.Add(Lamp(lights, "BarLamp", "modern_ceiling_lamp_01", new Vector3(9.5f, H, 12.4f), 0.95f, WarmLight, 10f, 7f, 120f, true, "ConeWarm", 1.9f, false, 1f, -1.17f));
            mainLights.Add(Lamp(lights, "EntranceLamp", "modern_ceiling_lamp_01", new Vector3(-3f, H, 3.5f), 0.95f, WarmLight, 9f, 7f, 120f, true, "ConeWarm", 1.9f, false, 1f, -1.17f));
            mainLights.Add(Lamp(lights, "KitchenTube", "mounted_fluorescent_lights", new Vector3(-3f, H, 9.6f), 0.06f, TubeLight, 7f, 7f, 150f, false, null));
            mainLights.Add(Lamp(lights, "KitchenTube", "mounted_fluorescent_lights", new Vector3(-3f, H, 12.9f), 0.06f, TubeLight, 7f, 7f, 150f, false, null, 1f, true));
            mainLights.Add(Lamp(lights, "CorridorTube", "mounted_fluorescent_lights", new Vector3(17f, H, 5f), 0.06f, TubeLight, 6f, 7f, 150f, false, null, 1f, true));
            mainLights.Add(Lamp(lights, "StorageBulb", "pull_chain_light_socket", new Vector3(17f, H, 12.5f), 0.24f, WarmLight, 7f, 6f, 130f, true, "ConeWarm", 2.2f));
            mainLights.Add(PointLight(lights, "HallFill", new Vector3(4f, 2.5f, 5f), WarmLight, 3.5f, 11f));
            mainLights.Add(PointLight(lights, "HallFill2", new Vector3(10.5f, 2.5f, 5f), WarmLight, 3.5f, 11f));
            mainLights.Add(PointLight(lights, "BarFill", new Vector3(7.5f, 2.4f, 12.5f), WarmLight, 2.5f, 8f));
            mainLights.Add(PointLight(lights, "KitchenFill", new Vector3(-3f, 2.4f, 11f), TubeLight, 1.5f, 7f));
            mainLights.Add(PointLight(lights, "BackFill", new Vector3(17f, 2.4f, 8f), WarmLight, 1.5f, 8f));

            var emergency = new List<Light>();
            var emergencyPositions = new[]
            {
                new Vector3(7f, 2.85f, 5f), new Vector3(-3f, 2.85f, 3.5f), new Vector3(-3f, 2.85f, 11f),
                new Vector3(7f, 2.85f, 12.6f), new Vector3(17f, 2.85f, 5f), new Vector3(17f, 2.85f, 12.5f)
            };
            Transform entranceEmergency = null;
            for (int i = 0; i < emergencyPositions.Length; i++)
            {
                var l = WallLamp(lights, "EmergencyLight", emergencyPositions[i], ColdLight, 4f, 7.5f, i % 2 == 0);
                emergency.Add(l);
                if (i == 1) entranceEmergency = l.transform.parent;
            }
            PointLight(lights, "ExitSignGlow", new Vector3(-3f, 2.3f, 0.5f), new Color(0.2f, 1f, 0.35f), 1.2f, 4f);
            var streetLights = new[]
            {
                StreetSpot(lights, new Vector3(3.5f, 4.2f, -2.4f), new Vector3(3.5f, 0f, 3.5f)),
                StreetSpot(lights, new Vector3(9.5f, 4.2f, -2.4f), new Vector3(9.5f, 0f, 3.5f)),
            };

            var cams = Group(null, "SecurityCameras").transform;
            SecurityCam(cams, 1, new Vector3(-5.7f, 2.75f, 0.3f), new Vector3(-2.5f, 0.5f, 4.5f));
            SecurityCam(cams, 2, new Vector3(0.3f, 2.75f, 0.3f), new Vector3(8f, 0.5f, 6f));
            SecurityCam(cams, 3, new Vector3(13.7f, 2.75f, 14.7f), new Vector3(6f, 0.5f, 11.5f));
            SecurityCam(cams, 4, new Vector3(-0.3f, 2.75f, 14.7f), new Vector3(-3.5f, 0.5f, 9.5f));
            SecurityCam(cams, 5, new Vector3(19.7f, 2.75f, 0.3f), new Vector3(16f, 0.5f, 6.5f));
            SecurityCam(cams, 6, new Vector3(14.3f, 2.75f, 14.7f), new Vector3(18.5f, 0.5f, 11.5f));

            Dust(decor, new Vector3(7f, 1.6f, 7f), new Vector3(13f, 2.6f, 14f), 260);
            Dust(decor, new Vector3(-3f, 1.6f, 11f), new Vector3(5.5f, 2.6f, 7.5f), 80);
            Loop(audio, "RoomTone", Vector3.zero, AmbientKind.RoomTone, 0.12f, 0f);
            Loop(audio, "RainWindow1", new Vector3(3.5f, 1.6f, 0.3f), AmbientKind.Rain, 0.35f, 1f, 14f);
            Loop(audio, "RainWindow2", new Vector3(9.5f, 1.6f, 0.3f), AmbientKind.Rain, 0.35f, 1f, 14f, 0.95f);
            Loop(audio, "RainDoor", new Vector3(-3f, 1.5f, 0.3f), AmbientKind.Rain, 0.25f, 1f, 10f, 1.05f);
            Loop(audio, "Fridge", new Vector3(-1f, 1f, 14.2f), AmbientKind.FridgeHum, 0.25f, 1f, 7f);
            Loop(audio, "TubeKitchen", new Vector3(-3f, 2.8f, 11f), AmbientKind.FluorescentHum, 0.12f, 1f, 7f);
            Loop(audio, "TubeCorridor", new Vector3(17f, 2.8f, 5f), AmbientKind.FluorescentHum, 0.12f, 1f, 7f, 1.04f);
            Reverb(audio, new Vector3(7f, 1.5f, 7f), AudioReverbPreset.Room, 6f, 12f);
            Reverb(audio, new Vector3(-3f, 1.5f, 11f), AudioReverbPreset.Bathroom, 3f, 6f);
            Reverb(audio, new Vector3(17f, 1.5f, 7f), AudioReverbPreset.Hallway, 3f, 8f);

            var cup = Prim(PrimitiveType.Cylinder, items, "FallingCup", new Vector3(8.6f, 1.145f, 10.05f), new Vector3(0.08f, 0.045f, 0.08f), M("Ceramic"));
            cup.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            cup.layer = LayerIgnoreRaycast;
            cup.AddComponent<Rigidbody>().isKinematic = true;
            var knock = Scare(scares, "scare_cup", ScareKind.KnockObject, new Vector3(8f, 1f, 8f), new Vector3(4f, 2f, 2.5f), GameStage.Act1, GameStage.Finale, cup.transform);
            Set(knock, "delay", 0.3f);
            Set(knock, "speed", 2f);
            Set(knock, "noiseRadius", 5f);

            var flick = Scare(scares, "scare_corridor_flicker", ScareKind.FlickerLights, new Vector3(15f, 1f, 3.9f), new Vector3(1.5f, 2f, 1.8f), GameStage.Act1, GameStage.Finale);
            Set(flick, "radius", 8f);
            Set(flick, "duration", 2.5f);
            var shadowCorridor = ShadowFigure(scares, "Apparition_Corridor", new Vector3(19.2f, 0f, 1.2f), -60f);
            var app = Scare(scares, "scare_apparition_corridor", ScareKind.Apparition, new Vector3(13.2f, 1f, 3.9f), new Vector3(1f, 2f, 1.8f), GameStage.Act1, GameStage.Act1, shadowCorridor.transform);
            Set(app, "duration", 3f);
            var thunder = Scare(scares, "scare_thunder", ScareKind.Thunder, new Vector3(7f, 1f, 1.5f), new Vector3(12f, 2f, 1.5f), GameStage.Act1, GameStage.Finale);
            Set(thunder, "radius", 10f);
            Set(thunder, "duration", 1.2f);

            var car = Group(scares, "CarHeadlights", new Vector3(-8f, 0.8f, -4f));
            foreach (float dx in new[] { -0.6f, 0.6f })
            {
                var hl = Group(car.transform, "Headlight", new Vector3(dx, 0f, 0f)).AddComponent<Light>();
                hl.type = LightType.Spot;
                hl.color = new Color(1f, 0.95f, 0.8f);
                hl.intensity = 9f;
                hl.range = 18f;
                hl.spotAngle = 55f;
                hl.shadows = dx < 0f ? LightShadows.Hard : LightShadows.None;
            }
            car.SetActive(false);
            var carPath = Points(scares, "CarPath", new Vector3(-8f, 0.8f, -4f), new Vector3(22f, 0.8f, -4f));
            var headlights = Scare(scares, "scare_headlights", ScareKind.Headlights, new Vector3(7f, 1f, 4.6f), new Vector3(12f, 2f, 1f), GameStage.Act1, GameStage.Finale, car.transform);
            Set(headlights, "path", carPath);
            Set(headlights, "speed", 9f);

            var rat = Group(scares, "Rat", new Vector3(-5.5f, 0f, 9f));
            Visual("street_rat", rat.transform, Vector3.zero, 180f, 1.6f);
            rat.SetActive(false);
            var ratPath = Points(scares, "RatPath", new Vector3(-5.2f, 0f, 9f), new Vector3(-2.5f, 0f, 9.6f), new Vector3(-0.4f, 0f, 10.8f));
            var ratRun = Scare(scares, "scare_rat_kitchen", ScareKind.RatRun, new Vector3(-3.7f, 1f, 7.6f), new Vector3(2f, 2f, 1f), GameStage.Act1, GameStage.Finale, rat.transform);
            Set(ratRun, "path", ratPath);
            Set(ratRun, "speed", 3.5f);

            var whisper = Scare(scares, "scare_whisper_storage", ScareKind.Whisper, new Vector3(17f, 1f, 11f), new Vector3(2f, 2f, 1.5f), GameStage.Act1, GameStage.Finale);
            Set(whisper, "text", "ОН СЛЫШИТ");
            Scare(scares, "scare_slam_toilet", ScareKind.Slam, new Vector3(16.5f, 1f, 2f), new Vector3(2f, 2f, 2f), GameStage.Night2, GameStage.Finale, toilet.transform);
            Scare(scares, "scare_burst_entrance", ScareKind.BulbBurst, new Vector3(-1.2f, 1f, 3.2f), new Vector3(1f, 2f, 2.4f), GameStage.Night2, GameStage.Finale, entranceEmergency);

            BuildNightTwo(level, interact, decor, scares, audio, fridge);

            var route = Group(null, "MonsterRoute").transform;
            var patrol = Points(route, "Patrol",
                new Vector3(7f, 0f, 5f), new Vector3(-3f, 0f, 3.5f), new Vector3(-3f, 0f, 11f),
                new Vector3(8f, 0f, 12.6f), new Vector3(17f, 0f, 12.5f), new Vector3(17f, 0f, 5f));
            var act1Start = Group(route, "MonsterStart_Act1", new Vector3(4.5f, 0f, 5.3f)).transform;
            var finaleStart = Group(route, "MonsterStart_Finale", new Vector3(-3f, 0f, 3.5f)).transform;
            var night2Start = Group(route, "MonsterStart_Night2", new Vector3(17f, 0f, 5f)).transform;

            var spawnRoot = Group(null, "SpawnPoints").transform;
            var spawns = new[]
            {
                Spawn(spawnRoot, "Spawn_Start", new Vector3(6.5f, 0f, 12.6f), 180f),
                Spawn(spawnRoot, "Spawn_FromBasement", new Vector3(18.9f, 0f, 12.5f), -90f),
                Spawn(spawnRoot, "Spawn_Night2", new Vector3(-3f, 0f, 1.3f), 0f)
            };

            var guest = (GameObject)PrefabUtility.InstantiatePrefab(guestPrefab);
            guest.transform.position = new Vector3(4.5f, 0f, 5.95f);
            var guestCol = guest.AddComponent<BoxCollider>();
            guestCol.isTrigger = true;
            guestCol.center = new Vector3(0f, 0.8f, 0.1f);
            guestCol.size = new Vector3(0.8f, 1.6f, 0.9f);
            guest.layer = LayerPickup;
            Talk(guest, "Поговорить с гостем", GameStage.Prologue, Story.TalkFlag, Story.RegularPrologue, Story.RegularRepeat);

            BakeNavMesh(level, "Cafe");
            var director = AddGameplayCore(false, act1Start.position, patrol, spawns);
            Set(director, "regularGuest", guest);
            Set(director, "guestActor", guest.GetComponent<GuestActor>());
            Set(director, "monsterStartAct1", act1Start);
            Set(director, "monsterStartFinale", finaleStart);
            Set(director, "monsterStartNight2", night2Start);
            Set(director, "mainLights", mainLights.ToArray());
            Set(director, "emergencyLights", emergency.ToArray());
            BuildEndingCinematic(mainLights, emergency, streetLights, frontDoor.transform);
            SaveScene(Scenes.Cafe);
        }

        static Transform Mark(Transform marks, string name, Vector3 pos, float yaw)
        {
            var t = Group(marks, name, pos).transform;
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static Transform CamMark(Transform marks, string name, Vector3 pos, Vector3 lookAt)
        {
            var t = Group(marks, name, pos).transform;
            t.rotation = Quaternion.LookRotation(lookAt - pos);
            return t;
        }

        static Animator Actor(Transform parent, GameObject prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            return go.GetComponentInChildren<Animator>(true);
        }

        static ParticleSystem AshBurst(Transform parent)
        {
            var go = Group(parent, "AshBurst");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 2f;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.05f);
            main.maxParticles = 900;
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 500), new ParticleSystem.Burst(0.4f, 250) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0f), new GradientColorKey(new Color(0.9f, 0.3f, 0.08f), 0.35f), new GradientColorKey(new Color(0.35f, 0.32f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = M("Dust");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static GameObject Van(Transform parent)
        {
            var van = Group(parent, "Van");
            var t = van.transform;
            Slab(t, "Body", new Vector3(0f, 1.25f, -0.4f), new Vector3(1.9f, 1.9f, 3.6f), "Metal", false, 0f, false);
            Slab(t, "Cabin", new Vector3(0f, 1.0f, 1.9f), new Vector3(1.9f, 1.4f, 1.1f), "Metal", false, 0f, false);
            Slab(t, "Windshield", new Vector3(0f, 1.35f, 2.46f), new Vector3(1.7f, 0.55f, 0.02f), "Glass", false, 0f, false);
            Slab(t, "SideWindow", new Vector3(0.96f, 1.35f, 1.95f), new Vector3(0.02f, 0.5f, 0.8f), "Glass", false, 0f, false);
            Slab(t, "Bumper", new Vector3(0f, 0.42f, 2.48f), new Vector3(1.95f, 0.22f, 0.12f), "Metal", false, 0f, false);
            Slab(t, "Stripe", new Vector3(0.96f, 1.1f, -0.4f), new Vector3(0.02f, 0.12f, 3.4f), "Rust", false, 0f, false);
            foreach (var w in new[] { new Vector3(-0.9f, 0.38f, 1.6f), new Vector3(0.9f, 0.38f, 1.6f), new Vector3(-0.9f, 0.38f, -1.5f), new Vector3(0.9f, 0.38f, -1.5f) })
                Prim(PrimitiveType.Cylinder, t, "Wheel", w, new Vector3(0.72f, 0.12f, 0.72f), M("Shadow"), false, new Vector3(0f, 0f, 90f));
            foreach (float dx in new[] { -0.7f, 0.7f })
            {
                Slab(t, "Headlamp", new Vector3(dx, 0.7f, 2.47f), new Vector3(0.3f, 0.16f, 0.03f), "BulbWarm", false, 0f, false);
                var hl = Group(t, "Headlight", new Vector3(dx, 0.7f, 2.6f)).AddComponent<Light>();
                hl.type = LightType.Spot;
                hl.color = new Color(1f, 0.93f, 0.78f);
                hl.intensity = 8f;
                hl.range = 16f;
                hl.spotAngle = 60f;
                hl.shadows = LightShadows.None;
                hl.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            }
            Slab(t, "TailLamp", new Vector3(0f, 0.9f, -2.22f), new Vector3(1.6f, 0.08f, 0.03f), "LedRed", false, 0f, false);
            PointLight(t, "TopLight", new Vector3(-1.8f, 3.4f, 0.5f), new Color(1f, 0.8f, 0.6f), 14f, 8f);
            return van;
        }

        static void BuildEndingCinematic(List<Light> warm, List<Light> cold, Light[] street, Transform frontDoor)
        {
            var root = Group(null, "EndingCinematic").transform;
            var marks = Group(root, "Marks").transform;

            Mark(marks, "SeatSouth", new Vector3(4.5f, 0f, 5.95f), 0f);
            Mark(marks, "SeatNorth", new Vector3(4.5f, 0f, 7.12f), 180f);
            Mark(marks, "StandBeside", new Vector3(5.45f, 0f, 5.55f), -70f);
            Mark(marks, "StandSouth", new Vector3(4.5f, 0f, 5.3f), 180f);
            Mark(marks, "BarFront", new Vector3(6.6f, 0f, 9.0f), 200f);
            Mark(marks, "NorthApproach", new Vector3(5.3f, 0f, 7.6f), 180f);
            Mark(marks, "Door0", new Vector3(4.5f, 0f, 5.1f), 0f);
            Mark(marks, "Door1", new Vector3(1.2f, 0f, 3.6f), 0f);
            Mark(marks, "Door2", new Vector3(-0.8f, 0f, 3.3f), 0f);
            Mark(marks, "Door3", new Vector3(-2.8f, 0f, 1.6f), 0f);
            Mark(marks, "Door4", new Vector3(-2.8f, 0f, 0.3f), 0f);
            Mark(marks, "Outside", new Vector3(-2.8f, 0f, -1.6f), 0f);
            Mark(marks, "Door1b", new Vector3(1.3f, 0f, 2.8f), 0f);
            Mark(marks, "Door2b", new Vector3(-0.8f, 0f, 2.6f), 0f);
            Mark(marks, "Door3b", new Vector3(-3.4f, 0f, 1.4f), 0f);
            Mark(marks, "Door4b", new Vector3(-3.3f, 0f, 0.3f), 0f);
            Mark(marks, "Outside2", new Vector3(-3.5f, 0f, -1.3f), 0f);
            Mark(marks, "VanStart", new Vector3(-16f, -0.2f, -5.4f), 90f);
            Mark(marks, "VanStop", new Vector3(2.6f, -0.2f, -5.4f), 90f);

            CamMark(marks, "WideA", new Vector3(7.7f, 1.75f, 8.5f), new Vector3(4.6f, 0.9f, 6.1f));
            CamMark(marks, "WideB", new Vector3(6.6f, 1.45f, 7.9f), new Vector3(4.6f, 1.0f, 6.0f));
            CamMark(marks, "CloseSouth", new Vector3(4.85f, 1.5f, 8.15f), new Vector3(4.5f, 1.25f, 6.0f));
            CamMark(marks, "HallTrack", new Vector3(6.8f, 1.8f, 1.1f), new Vector3(3.5f, 1.1f, 4.4f));
            CamMark(marks, "EntranceTrack", new Vector3(-4.7f, 1.8f, 5.5f), new Vector3(-2.2f, 1.1f, 2.6f));
            CamMark(marks, "SideNorth", new Vector3(2.5f, 1.3f, 6.8f), new Vector3(4.5f, 0.95f, 6.6f));
            CamMark(marks, "OverShoulder", new Vector3(8.3f, 2.0f, 3.9f), new Vector3(5.0f, 1.1f, 7.3f));
            CamMark(marks, "BaristaClose", new Vector3(7.1f, 1.7f, 5.1f), new Vector3(5.0f, 1.2f, 7.4f));
            CamMark(marks, "FaceNorth", new Vector3(4.5f, 1.28f, 5.75f), new Vector3(4.5f, 1.1f, 7.1f));
            CamMark(marks, "FaceNorthClose", new Vector3(4.5f, 1.2f, 6.3f), new Vector3(4.5f, 1.12f, 7.1f));
            CamMark(marks, "Window", new Vector3(3.6f, 1.6f, 1.7f), new Vector3(3.0f, 1.0f, -5.2f));
            CamMark(marks, "WindowClose", new Vector3(3.5f, 1.45f, 0.6f), new Vector3(2.8f, 1.2f, -5.4f));

            var camGo = Group(root, "CinemaCamera", new Vector3(8.4f, 1.75f, 3.5f));
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = ~((1 << LayerPlayerBody) | (1 << LayerCCTVOnly));
            cam.depth = 5f;
            SetupQualityCamera(cam.GetUniversalAdditionalCameraData());
            var listener = camGo.AddComponent<AudioListener>();

            var sasha = Actor(root, actorSashaPrefab);
            var arkady = Actor(root, actorArkadyPrefab);
            var regular = Actor(root, actorRegularPrefab);
            var barista = ShadowFigure(root, "NewBarista", new Vector3(5.45f, 0f, 7.7f), 200f);
            var rim = PointLight(barista.transform, "RimLight", new Vector3(0f, 2.1f, -0.9f), new Color(1f, 0.18f, 0.12f), 6f, 4f);
            rim.transform.localPosition = new Vector3(0.5f, 2.2f, 0.9f);
            PointLight(barista.transform, "Glow", new Vector3(0f, 1.5f, 0.7f), new Color(0.9f, 0.25f, 0.2f), 1.2f, 2f);
            var ash = AshBurst(root);
            var van = Van(root);
            van.transform.position = new Vector3(-16f, -0.2f, -5.4f);
            van.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            var dawnGo = Group(root, "DawnLight", new Vector3(5f, 6f, -7f));
            dawnGo.transform.rotation = Quaternion.LookRotation(new Vector3(5f, 0f, 6f) - dawnGo.transform.position);
            var dawn = dawnGo.AddComponent<Light>();
            dawn.type = LightType.Spot;
            dawn.color = new Color(1f, 0.74f, 0.6f);
            dawn.range = 30f;
            dawn.spotAngle = 95f;
            dawn.innerSpotAngle = 50f;
            dawn.shadows = LightShadows.Soft;
            ShadowTier(dawn, 2);

            var comp = root.gameObject.AddComponent<EndingCinematic>();
            Set(comp, "cam", cam);
            Set(comp, "listener", listener);
            Set(comp, "sasha", sasha);
            Set(comp, "arkady", arkady);
            Set(comp, "regular", regular);
            Set(comp, "newBarista", barista);
            Set(comp, "frontDoor", frontDoor);
            Set(comp, "van", van);
            Set(comp, "ashBurst", ash);
            Set(comp, "marks", marks);
            Set(comp, "warmLights", warm.ToArray());
            Set(comp, "coldLights", cold.ToArray());
            Set(comp, "streetLights", street);
            Set(comp, "dawnLight", dawn);
        }

        static void BuildBasementScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupRenderSettings(new Color(0.02f, 0.02f, 0.028f), 0.05f);
            Random.InitState(7);
            const float H = 2.8f;

            var level = Group(null, "Level").transform;
            var structure = Group(level, "Structure").transform;
            var ceiling = NotWalkableGroup(level, "Ceiling").transform;
            var furniture = NotWalkableGroup(level, "Furniture").transform;
            var interact = NotWalkableGroup(level, "Interactables").transform;
            var items = Group(level, "Items").transform;
            var decor = Group(null, "Decor").transform;
            var audio = Group(null, "Audio").transform;
            var scares = Group(null, "Scares").transform;

            Floor(structure, "Floor", 0f, 0f, 24f, 10f, "FloorBasement");
            Ceiling(ceiling, 0f, 0f, 24f, 10f, H, "CeilingBasement");
            WallX(structure, 0f, 0f, 8f, H, BrickLook, BrickLook);
            WallX(structure, 0f, 8f, 16f, H, RoasteryLook, RoasteryLook);
            WallX(structure, 0f, 16f, 24f, H, BrickLook, BrickLook);
            WallX(structure, 10f, 0f, 8f, H, BrickLook, BrickLook);
            WallX(structure, 10f, 8f, 16f, H, RoasteryLook, RoasteryLook);
            WallX(structure, 10f, 16f, 24f, H, BrickLook, BrickLook);
            WallZ(structure, 0f, 0f, 10f, H, BrickLook, BrickLook);
            WallZ(structure, 24f, 0f, 10f, H, BrickLook, BrickLook);
            WallZ(structure, 8f, 0f, 10f, H, BrickLook, RoasteryLook, Door(3f, 4.8f));
            WallZ(structure, 16f, 0f, 10f, H, RoasteryLook, BrickLook, Door(5.5f, 7.3f));

            for (int i = 0; i < 6; i++)
            {
                float h = (i + 1) * 0.3f;
                Slab(furniture, "Step", new Vector3(2.3f - i * 0.4f, h / 2f, 5f), new Vector3(0.4f, h, 1.6f), "WoodWorn");
            }
            Slab(furniture, "Rail", new Vector3(1.3f, 1.9f, 4.15f), new Vector3(2.6f, 0.05f, 0.05f), "Rust", false);
            var stairs = Group(interact, "StairsUp", new Vector3(1.3f, 1.2f, 5f));
            var stairsTrigger = stairs.AddComponent<BoxCollider>();
            stairsTrigger.isTrigger = true;
            stairsTrigger.size = new Vector3(2.6f, 2.4f, 1.6f);
            stairs.layer = LayerPickup;
            var up = stairs.AddComponent<SceneExit>();
            Set(up, "targetScene", Scenes.Cafe);
            Set(up, "targetSpawn", "Spawn_Night2");
            Set(up, "activeStage", GameStage.Act2);
            Set(up, "stageAfterExit", GameStage.Night2);
            Set(up, "requiresKey", false);
            Set(up, "requiredPages", GameSession.TotalPages);
            Set(up, "prompt", "Подняться в зал");

            Shelf(furniture, new Vector3(5f, 0f, 9.65f), 0f, 4f, "Rust", new[] { 0.4f, 1.0f, 1.6f });
            Shelf(furniture, new Vector3(5f, 0f, 0.35f), 0f, 4f, "Rust", new[] { 0.4f, 1.0f, 1.6f });
            Crate(furniture, new Vector3(3.6f, 1.0f, 9.65f), 0.4f, 10f);
            Crate(furniture, new Vector3(6.2f, 0.4f, 9.65f), 0.4f);
            Crate(furniture, new Vector3(5.2f, 1.6f, 0.35f), 0.35f, -20f);
            Prop("russian_food_cans_01", decor, new Vector3(6.3f, 1.6f, 9.65f), 0f, 1f, Col.None);
            Prop("worn_metal_rack", furniture, new Vector3(1.0f, 0f, 9.6f), 0f);
            Prop("old_tyre", furniture, new Vector3(0.2f, 0.3f, 8.0f), 90f);
            Prop("propane_tank", furniture, new Vector3(7.5f, 0f, 9.5f));
            Prop("wooden_ladder", furniture, new Vector3(0.6f, 0f, 1.0f), 15f);
            Prop("cement_bag", furniture, new Vector3(2.4f, 0f, 1.2f), 80f);
            Prop("cement_bag", furniture, new Vector3(2.45f, 0.18f, 1.25f), 70f);
            Sack(furniture, new Vector3(6.8f, 0f, 2.2f), 30f);
            Prop("mousetrap", decor, new Vector3(7.6f, 0f, 7.5f), 30f, 1f, Col.None);
            Prop("mousetrap", decor, new Vector3(0.4f, 0f, 3.1f), -10f, 1f, Col.None);

            var wheel = Group(interact, "Wheelchair", new Vector3(6.6f, 0f, 6.6f));
            wheel.transform.rotation = Quaternion.Euler(0f, -110f, 0f);
            Visual("wheelchair_01", wheel.transform, Vector3.zero);
            Box(wheel.transform, "Blanket", new Vector3(0f, 0.52f, -0.05f), new Vector3(0.42f, 0.04f, 0.4f), "Blanket", false, 8f);
            Prim(PrimitiveType.Sphere, wheel.transform, "Ash", new Vector3(0.02f, 0.55f, -0.02f), new Vector3(0.22f, 0.05f, 0.2f), M("Ash"), false);
            Lore(wheel.transform, "lore_wheelchair", "Коляска «П. И.»", Story.Wheelchair, Vector3.zero, new Vector3(0.8f, 1.1f, 1f), 0f, "Осмотреть коляску").transform.localPosition = Vector3.zero;

            Slab(furniture, "RoasterStand", new Vector3(12f, 0.4f, 8.3f), new Vector3(1.8f, 0.8f, 1.1f), "MetalDark");
            var drum = Prim(PrimitiveType.Cylinder, furniture, "RoasterDrum", new Vector3(12f, 1.25f, 8.3f), new Vector3(1f, 0.8f, 1f), M("Metal"), true, new Vector3(0f, 0f, 90f));
            Info(drum, "Осмотреть барабан обжарки", Story.Roaster);
            Prim(PrimitiveType.Cylinder, furniture, "RoasterHopper", new Vector3(11.6f, 1.85f, 8.3f), new Vector3(0.35f, 0.2f, 0.35f), M("Brass"), false);
            Prim(PrimitiveType.Cylinder, furniture, "Chimney", new Vector3(12.4f, 2.2f, 8.6f), new Vector3(0.25f, 0.6f, 0.25f), M("Rust"), false);
            Box(furniture, "RoasterGlow", new Vector3(12f, 0.6f, 7.74f), new Vector3(0.5f, 0.2f, 0.02f), "BoilerFire", false);

            Prop("metal_office_desk", furniture, new Vector3(12f, 0f, 1.0f), 180f);
            var tv = Group(interact, "Television", new Vector3(11.3f, 0.79f, 0.85f));
            tv.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Visual("Television_01", tv.transform, Vector3.zero);
            var tvScreen = Box(tv.transform, "Screen", new Vector3(0f, 0.24f, -0.25f), new Vector3(0.4f, 0.3f, 0.01f), "Screen", false);
            var tvCol = tv.AddComponent<BoxCollider>();
            tvCol.center = new Vector3(0f, 0.23f, 0f);
            tvCol.size = new Vector3(0.6f, 0.46f, 0.47f);
            var tvLight = PointLight(tv.transform, "ScreenLight", new Vector3(0f, 0.3f, -0.6f), new Color(0.6f, 0.7f, 0.9f), 1.6f, 4f);
            var tvComp = tv.AddComponent<Television>();
            Set(tvComp, "screen", tvScreen.GetComponent<Renderer>());
            Set(tvComp, "screenLight", tvLight);
            Set(tvComp, "source", Audio3D(tv.transform, "Audio_TV", 12f));
            SetLines(tvComp, "tape", Story.Tape);
            Note(interact, "note_diary", new Vector3(12.55f, 0.795f, 1.3f), new Vector3(0.2f, 0.03f, 0.27f), 165f, "Прочитать дневник");
            Note(interact, "note_supplier", new Vector3(13.05f, 0.792f, 0.9f), new Vector3(0.21f, 0.004f, 0.29f), -20f, "Прочитать письмо");

            for (int i = 0; i < 4; i++) Sack(furniture, new Vector3(9.2f + (i % 2) * 0.6f, (i / 2) * 0.4f, 9.3f), i * 23f);
            Closet(interact, "HidingCloset_Roastery", new Vector3(9.2f, 0f, 0.55f), 0f);
            var poster = Box(structure, "Poster", new Vector3(15.88f, 1.7f, 2.5f), new Vector3(0.03f, 0.6f, 0.45f), "Paper");
            Info(poster, "Прочитать накладную", Story.Invoice);
            Prop("old_bed_frame", furniture, new Vector3(15.2f, 0f, 1.6f), 0f);
            Box(decor, "Mattress", new Vector3(15.2f, 0.45f, 1.6f), new Vector3(0.8f, 0.12f, 1.85f), "Blanket", false);
            var suitcase = Group(interact, "Suitcase", new Vector3(14.0f, 0f, 9.6f));
            Visual("vintage_suitcase", suitcase.transform, Vector3.zero);
            Lore(suitcase.transform, "lore_suitcase", "Чемодан Аркадия", Story.Suitcase, Vector3.zero, new Vector3(1.6f, 0.6f, 0.3f), 0f, "Открыть чемодан").transform.localPosition = Vector3.zero;
            Prop("barrel_stove", furniture, new Vector3(15.4f, 0f, 9.4f));
            Prop("drawer_cabinet", furniture, new Vector3(8.75f, 0f, 7.2f), -90f);

            var locker = Slab(interact, "StaffLocker_A", new Vector3(7.65f, 0.95f, 1.5f), new Vector3(0.5f, 1.9f, 0.6f), "Rust", true, 0f, false);
            Info(locker, "Открыть шкафчик", Story.StaffLocker);
            Note(interact, "note_news2004", new Vector3(7.89f, 1.5f, 7.9f), new Vector3(0.005f, 0.3f, 0.22f), 0f, "Прочитать вырезку");

            var boiler = Prim(PrimitiveType.Cylinder, furniture, "Boiler", new Vector3(21.5f, 1.2f, 8f), new Vector3(1.6f, 1.2f, 1.6f), M("Rust"));
            Prim(PrimitiveType.Cylinder, boiler.transform, "Band", new Vector3(0f, 0.5f, 0f), new Vector3(1.03f, 0.03f, 1.03f), M("MetalDark"), false);
            Prim(PrimitiveType.Cylinder, boiler.transform, "Band", new Vector3(0f, -0.5f, 0f), new Vector3(1.03f, 0.03f, 1.03f), M("MetalDark"), false);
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
                Prim(PrimitiveType.Cylinder, decor, "Pipe", new Vector3(12f, 2.6f - i * 0.12f, 9.75f - i * 0.15f), new Vector3(0.1f, 12f, 0.1f), M("Rust"), false, new Vector3(0f, 0f, 90f));
            Prop("modular_industrial_pipes_01", decor, new Vector3(23.85f, 1.4f, 4.2f), 90f, 1f, Col.None);
            Prop("Barrel_01", furniture, new Vector3(23.3f, 0f, 1f));
            Prop("barrel_03", furniture, new Vector3(22.4f, 0f, 0.6f));
            Prop("Barrel_01", furniture, new Vector3(23.3f, 0f, 2.4f), 70f);
            Prop("portable_generator", furniture, new Vector3(18.5f, 0f, 0.6f), 10f);
            Prop("metal_tool_chest", furniture, new Vector3(16.6f, 0f, 9.6f), 0f);
            Prop("old_gas_mask", decor, new Vector3(16.13f, 2.1f, 3.5f), -90f, 1f, Col.None);
            Prop("fire_alarm", decor, new Vector3(16.13f, 1.5f, 8.5f), -90f, 1f, Col.None);
            Prop("metal_trash_can", furniture, new Vector3(20.5f, 0f, 0.35f), 0f, 0.8f);

            Pickup(items, PickupKind.RecipePage, "base_page3", new Vector3(12.1f, 0.792f, 1.15f), false, Story.RecipePages[2]);
            Pickup(items, PickupKind.RecipePage, "base_page4", new Vector3(5f, 1.0f, 9.6f), true, Story.RecipePages[3]);
            Pickup(items, PickupKind.RecipePage, "base_page5", new Vector3(22.75f, 0.01f, 1.75f), true, Story.RecipePages[4]);
            Pickup(items, PickupKind.ArabicaLabel, "base_label4", new Vector3(12.9f, 0.81f, 8.3f), false, Story.ArabicaLabels[3]);
            Pickup(items, PickupKind.ArabicaLabel, "base_label5", new Vector3(15.5f, 0.01f, 3.4f), true, Story.ArabicaLabels[4]);
            Pickup(items, PickupKind.ArabicaLabel, Story.FireLabel, new Vector3(20.3f, 0.01f, 6.3f), true, Story.ArabicaLabels[5]);
            Pickup(items, PickupKind.Beans, "base_beans4", new Vector3(4.4f, 1.0f, 9.65f), false);
            Pickup(items, PickupKind.Beans, "base_beans5", new Vector3(12.7f, 0.792f, 0.75f), false);
            Pickup(items, PickupKind.Beans, "base_beans6", new Vector3(23.3f, 0.875f, 1f), false);
            Pickup(items, PickupKind.Beans, "base_beans1", new Vector3(10.4f, 0.01f, 8.5f), false);
            Pickup(items, PickupKind.Beans, "base_beans2", new Vector3(4f, 0.4f, 0.35f), false);
            Pickup(items, PickupKind.Beans, "base_beans3", new Vector3(17f, 0.01f, 9.0f), false);
            Pickup(items, PickupKind.Water, "base_water1", new Vector3(6.5f, 0.4f, 0.35f), false);
            Pickup(items, PickupKind.Water, "base_water2", new Vector3(17.5f, 0.01f, 1f), false);

            var lights = Group(null, "Lights").transform;
            var bulb = new Color(0.8f, 0.82f, 0.9f);
            var storageLamp = Lamp(lights, "CageLamp_Storage", "caged_hanging_light", new Vector3(4.5f, H, 5f), 0.4f, bulb, 8f, 7f, 130f, true, "ConeCold", 2.1f, true, 0.5f);
            Lamp(lights, "CageLamp_Roastery", "caged_hanging_light", new Vector3(12f, H, 4.5f), 0.4f, bulb, 7f, 7f, 130f, true, "ConeCold", 2.1f, true, 0.5f);
            Lamp(lights, "CageLamp_Boiler", "caged_hanging_light", new Vector3(19f, H, 3f), 0.4f, bulb, 6f, 7f, 130f, true, "ConeCold", 2.1f, true, 0.5f);
            Lamp(lights, "StairBulb", "pull_chain_light_socket", new Vector3(1.6f, H, 7.5f), 0.24f, WarmLight, 3f, 5f, 130f, false, "ConeWarm", 1.6f, true);
            var wallLamp = Group(lights, "WallLamp", new Vector3(23.88f, 1.9f, 6.2f));
            Visual("industrial_wall_lamp", wallLamp.transform, Vector3.zero, 90f);
            var wl = PointLight(wallLamp.transform, "Light", new Vector3(-0.25f, -0.1f, 0f), WarmLight, 1.4f, 5f);
            wl.gameObject.AddComponent<LightFlicker>();
            var bg = PointLight(lights, "BoilerGlow", new Vector3(21.5f, 0.6f, 6.7f), new Color(1f, 0.35f, 0.12f), 3.5f, 6f);
            bg.gameObject.AddComponent<LightFlicker>();
            PointLight(lights, "RoasterGlow", new Vector3(12f, 0.6f, 7.4f), new Color(1f, 0.4f, 0.15f), 0.8f, 2.5f);

            var cams = Group(null, "SecurityCameras").transform;
            SecurityCam(cams, 7, new Vector3(7.7f, 2.55f, 9.7f), new Vector3(2.5f, 0.3f, 4f));
            SecurityCam(cams, 8, new Vector3(8.3f, 2.55f, 0.3f), new Vector3(13f, 0.3f, 6f));
            SecurityCam(cams, 9, new Vector3(23.7f, 2.55f, 0.3f), new Vector3(18.5f, 0.3f, 6.5f));

            Dust(decor, new Vector3(12f, 1.4f, 5f), new Vector3(23f, 2.6f, 9.5f), 300);
            Loop(audio, "Drone", Vector3.zero, AmbientKind.BasementDrone, 0.22f, 0f);
            Loop(audio, "Boiler", new Vector3(21.5f, 1f, 8f), AmbientKind.BoilerRumble, 0.5f, 1f, 14f);
            Loop(audio, "Drip", new Vector3(3f, 2f, 9f), AmbientKind.RoomTone, 0.15f, 1f, 8f, 0.7f);
            Reverb(audio, new Vector3(12f, 1.4f, 5f), AudioReverbPreset.StoneCorridor, 8f, 16f);

            Scare(scares, "scare_tv_on", ScareKind.TvOn, new Vector3(8.6f, 1f, 3.9f), new Vector3(1f, 2f, 1.8f), GameStage.Act2, GameStage.Act2, tv.transform);
            var burst = Scare(scares, "scare_bulb_storage", ScareKind.BulbBurst, new Vector3(5.5f, 1f, 2f), new Vector3(2f, 2f, 1.5f), GameStage.Act2, GameStage.Act2, storageLamp.transform.parent);
            Set(burst, "delay", 1.2f);
            var whisper = Scare(scares, "scare_whisper_boiler", ScareKind.Whisper, new Vector3(17f, 1f, 6.4f), new Vector3(1f, 2f, 1.8f), GameStage.Act2, GameStage.Act2);
            Set(whisper, "text", "СОЖГИ");
            var rat = Group(scares, "Rat", new Vector3(7f, 0f, 8.5f));
            Visual("street_rat", rat.transform, Vector3.zero, 180f, 1.6f);
            rat.SetActive(false);
            var ratPath = Points(scares, "RatPath", new Vector3(7f, 0f, 8.5f), new Vector3(5.5f, 0f, 6.2f), new Vector3(3.6f, 0f, 3f), new Vector3(1f, 0f, 2f));
            var ratRun = Scare(scares, "scare_rat_basement", ScareKind.RatRun, new Vector3(3.6f, 1f, 5f), new Vector3(1f, 2f, 1.6f), GameStage.Act2, GameStage.Act2, rat.transform);
            Set(ratRun, "path", ratPath);
            Set(ratRun, "speed", 3f);
            var shadowBoiler = ShadowFigure(scares, "Apparition_Boiler", new Vector3(22.8f, 0f, 5.2f), -120f);
            var app = Scare(scares, "scare_apparition_boiler", ScareKind.Apparition, new Vector3(18.5f, 1f, 6.4f), new Vector3(1f, 2f, 1.8f), GameStage.Act2, GameStage.Act2, shadowBoiler.transform);
            Set(app, "duration", 3f);
            var flick = Scare(scares, "scare_roastery_flicker", ScareKind.FlickerLights, new Vector3(12f, 1f, 5f), new Vector3(2f, 2f, 2f), GameStage.Act2, GameStage.Act2);
            Set(flick, "radius", 8f);
            Set(flick, "duration", 2f);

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
