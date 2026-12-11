using UnityEngine;
using UnityEngine.Rendering;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        static readonly Vector3[] ShardSpots =
        {
            new Vector3(0.55f, 0f, 3.2f), new Vector3(13.45f, 0f, 3.9f), new Vector3(0.55f, 0f, 12.4f),
            new Vector3(-3.7f, 0f, 7.55f), new Vector3(16.9f, 0f, 9.45f), new Vector3(13.1f, 0f, 12.4f),
        };

        static readonly Vector3[] ShardSizes =
        {
            new Vector3(1.0f, 0.8f, 2.4f), new Vector3(1.0f, 0.8f, 1.8f), new Vector3(1.0f, 0.8f, 1.8f),
            new Vector3(1.8f, 0.8f, 1.0f), new Vector3(1.8f, 0.8f, 1.0f), new Vector3(1.6f, 0.8f, 1.8f),
        };

        static void BuildNightTwo(Transform level, Transform interact, Transform decor, Transform scares, Transform audio, GameObject fridge)
        {
            var holder = Group(null, "NightTwo");
            var content = Group(holder.transform, "Content");
            var stage = holder.AddComponent<StageGroup>();
            Set(stage, "minStage", GameStage.Night2);
            Set(stage, "maxStage", GameStage.Finale);
            Set(stage, "target", content);
            var t = content.transform;

            Pickup(t, PickupKind.Fuse, "n2_fuse_table", new Vector3(4.3f, 0.752f, 6.45f), false);
            Pickup(t, PickupKind.Fuse, "n2_fuse_lockers", new Vector3(19.1f, 0.01f, 6.6f), false);
            Pickup(t, PickupKind.Fuse, "n2_fuse_sacks", new Vector3(15.55f, 0.01f, 10.2f), false);
            Pickup(t, PickupKind.Ingredient, NightTwo.Salt, new Vector3(17.6f, 1.0f, 14.55f), false, "Соль");
            Pickup(t, PickupKind.Ingredient, NightTwo.Sugar, new Vector3(-5.5f, 0.9f, 12.25f), false, "Сахар");

            var milk = fridge.AddComponent<IngredientSource>();
            Set(milk, "flag", NightTwo.Milk);
            Set(milk, "itemName", "Молоко");
            Set(milk, "prompt", "Открыть холодильник — взять молоко");
            Set(milk, "source", Audio3D(fridge.transform, "Audio_Fridge", 10f));

            var stoveRoot = Group(interact, "Stove", new Vector3(-2.9f, 0.9f, 14.5f));
            var st = stoveRoot.transform;
            Box(st, "Body", new Vector3(0f, 0.04f, 0f), new Vector3(0.62f, 0.08f, 0.5f), "MetalDark");
            foreach (var dx in new[] { -0.15f, 0.15f })
                Prim(PrimitiveType.Cylinder, st, "Plate", new Vector3(dx, 0.085f, 0f), new Vector3(0.2f, 0.006f, 0.2f), M("Rust"), false);
            Box(st, "Knob", new Vector3(0.22f, 0.04f, -0.26f), new Vector3(0.04f, 0.04f, 0.02f), "Brass", false);
            var pan = Group(st, "Pan", new Vector3(-0.15f, 0.1f, 0f));
            Prim(PrimitiveType.Cylinder, pan.transform, "Body", new Vector3(0f, 0.03f, 0f), new Vector3(0.22f, 0.03f, 0.22f), M("Metal"), false);
            Prim(PrimitiveType.Cylinder, pan.transform, "Syrup", new Vector3(0f, 0.055f, 0f), new Vector3(0.19f, 0.004f, 0.19f), M("Coffee"), false);
            Box(pan.transform, "Handle", new Vector3(0f, 0.05f, -0.2f), new Vector3(0.03f, 0.02f, 0.2f), "WoodDark", false);
            var burner = PointLight(st, "Burner", new Vector3(-0.15f, 0.25f, 0f), new Color(1f, 0.42f, 0.12f), 2f, 2.5f);
            var stove = stoveRoot.AddComponent<Stove>();
            Set(stove, "source", Audio3D(st, "Audio_Stove", 12f));
            Set(stove, "burner", burner);
            Set(stove, "pan", pan);

            var phoneRoot = Group(interact, "WallPhone", new Vector3(14.12f, 1.35f, 7.6f));
            var ph = phoneRoot.transform;
            Box(ph, "Body", new Vector3(0.04f, 0f, 0f), new Vector3(0.08f, 0.32f, 0.2f), "MetalDark");
            Box(ph, "Handset", new Vector3(0.1f, 0.02f, 0f), new Vector3(0.05f, 0.26f, 0.07f), "MetalDark", false);
            Box(ph, "Led", new Vector3(0.085f, 0.13f, 0.07f), new Vector3(0.01f, 0.02f, 0.02f), "LedRed", false);
            var wallPhone = phoneRoot.AddComponent<Phone>();
            Set(wallPhone, "flag", NightTwo.CallFlag);
            Set(wallPhone, "ringStage", GameStage.Night2);
            Set(wallPhone, "ringDelay", 35f);
            Set(wallPhone, "ringMessage", "В коридоре звонит настенный телефон.\nОн тоже слышит звонок...");
            Set(wallPhone, "ringSource", Audio3D(ph, "Audio_Ring", 25f));
            Set(wallPhone, "ledLight", PointLight(ph, "LedGlow", new Vector3(0.2f, 0.1f, 0f), new Color(1f, 0.15f, 0.1f), 1.2f, 2f));
            SetLines(wallPhone, "callLines", Story.SupplierCall);
            SetLines(wallPhone, "voicemailLines", Story.SupplierVoicemail);

            Note(t, "note_vera_letter", new Vector3(6.2f, 1.102f, 10.3f), new Vector3(0.21f, 0.004f, 0.29f), -8f, "Прочитать письмо", GameStage.Night2);
            Note(t, "note_lida", new Vector3(-2.6f, 0.004f, 0.55f), new Vector3(0.18f, 0.004f, 0.24f), 25f, "Поднять письмо", GameStage.Night2);
            Note(t, "note_delivery", new Vector3(-1.85f, 1.5f, 14.885f), new Vector3(0.22f, 0.3f, 0.005f), 0f, "Прочитать квитанцию", GameStage.Night2);

            foreach (var table in new[] { new Vector2(2.5f, 2.5f), new Vector2(6.5f, 2.5f), new Vector2(10.5f, 2.5f), new Vector2(9f, 6.6f) })
                foreach (var off in new[] { new Vector2(-0.22f, -0.18f), new Vector2(0.2f, -0.2f), new Vector2(-0.18f, 0.2f), new Vector2(0.22f, 0.16f) })
                    SetCup(t, new Vector3(table.x + off.x, 0.752f, table.y + off.y));
            var infoCup = Prim(PrimitiveType.Cylinder, t, "SetTablesCup", new Vector3(6.5f, 0.797f, 2.5f), new Vector3(0.09f, 0.045f, 0.09f), M("Ceramic"));
            Prim(PrimitiveType.Cylinder, infoCup.transform, "Coffee", new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.05f, 0.8f), M("Coffee"), false);
            Info(infoCup, "Осмотреть чашки", Story.SetTables);

            var traps = Group(t, "Shards").transform;
            for (int i = 0; i < ShardSpots.Length; i++)
                Shards(traps, i, ShardSpots[i], ShardSizes[i]);

            var van = Van(t);
            van.transform.position = new Vector3(13f, -0.2f, -5.4f);
            van.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            foreach (var l in van.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var r in van.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

            var whisper = Scare(scares, "scare_whisper_kitchen_n2", ScareKind.Whisper, new Vector3(-3f, 1f, 12f), new Vector3(2f, 2f, 1.5f), GameStage.Night2, GameStage.Night2);
            Set(whisper, "text", "КАК ОБЫЧНО");
            var seated = ShadowFigure(t, "Apparition_TableFour", new Vector3(4.5f, 0f, 7.15f), 180f);
            var app = Scare(scares, "scare_apparition_table_n2", ScareKind.Apparition, new Vector3(7f, 1f, 4.2f), new Vector3(2f, 2f, 2f), GameStage.Night2, GameStage.Night2, seated.transform);
            Set(app, "duration", 2.5f);
        }

        static void SetCup(Transform p, Vector3 pos)
        {
            var c = Prim(PrimitiveType.Cylinder, p, "SetCup", pos + Vector3.up * 0.045f, new Vector3(0.08f, 0.045f, 0.08f), M("Ceramic"), false);
            c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var coffee = Prim(PrimitiveType.Cylinder, c.transform, "Coffee", new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.05f, 0.8f), M("Coffee"), false);
            coffee.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Shards(Transform p, int index, Vector3 center, Vector3 size)
        {
            var root = Group(p, $"Shards_{index + 1}", center);
            root.layer = LayerIgnoreRaycast;
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            col.center = new Vector3(0f, size.y / 2f, 0f);
            root.AddComponent<NoiseTrap>();
            var rng = new System.Random(100 + index);
            int count = 12 + (int)(size.x * size.z * 4f);
            for (int i = 0; i < count; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * size.x * 0.9f;
                float z = ((float)rng.NextDouble() - 0.5f) * size.z * 0.9f;
                float s = 0.025f + (float)rng.NextDouble() * 0.05f;
                var shard = Box(root.transform, "Shard", new Vector3(x, 0.006f, z), new Vector3(s, 0.006f, s * (0.5f + (float)rng.NextDouble())), "Ceramic", false, (float)rng.NextDouble() * 360f);
                shard.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                shard.layer = LayerIgnoreRaycast;
            }
            var handle = Box(root.transform, "Handle", new Vector3(size.x * 0.2f, 0.012f, -size.z * 0.15f), new Vector3(0.05f, 0.012f, 0.02f), "Ceramic", false, 30f);
            handle.layer = LayerIgnoreRaycast;
        }
    }
}
