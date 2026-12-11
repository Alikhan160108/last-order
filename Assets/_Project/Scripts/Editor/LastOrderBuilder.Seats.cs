using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        public struct SeatShape
        {
            public float seatTop, seatFront, seatBack, seatCenter;
        }

        public struct SitShape
        {
            public float contact, pelvisZ, buttockZ, kneeZ, kneeTop, footZ, footY;
        }

        const string SeatChair = "painted_wooden_chair_01";
        static SeatShape? chairShape;

        static SeatFit FitSeat(GameObject root, string modelPath, bool monster)
        {
            if (chairShape == null) chairShape = MeasureChair(SeatChair);
            var chair = chairShape.Value;
            var model = root.GetComponentInChildren<Animator>().gameObject;
            var saved = model.GetComponentsInChildren<Transform>(true).Select(t => (t, t.localPosition, t.localRotation, t.localScale)).ToList();
            var pos = root.transform.position;
            var rot = root.transform.rotation;
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var s = MeasureSit(root, RigClip(modelPath, "SitDown", monster));
            foreach (var (t, p, r, sc) in saved)
            {
                t.localPosition = p;
                t.localRotation = r;
                t.localScale = sc;
            }
            root.transform.SetPositionAndRotation(pos, rot);
            float halfBack = chair.seatCenter - chair.seatBack;
            float forward = -(halfBack - 0.04f) - s.buttockZ;
            float up = Mathf.Max(chair.seatTop + 0.004f - s.contact, -0.02f - s.footY);
            var fit = root.GetComponent<SeatFit>();
            if (fit == null) fit = root.AddComponent<SeatFit>();
            Set(fit, "forward", forward);
            Set(fit, "up", up);
            Debug.Log($"SEAT FIT {root.name}: forward={forward:F3} up={up:F3} (contact={s.contact:F3} buttock={s.buttockZ:F3})");
            return fit;
        }

        public static SeatShape MeasureChair(string id)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(PropAsset(id));
            go.transform.position = Vector3.zero;
            var colliders = new List<MeshCollider>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                colliders.Add(mf.gameObject.AddComponent<MeshCollider>());
            Physics.SyncTransforms();
            var hits = new List<(float z, float y)>();
            for (float z = -0.35f; z <= 0.35f; z += 0.01f)
            {
                float best = float.NegativeInfinity;
                for (float x = -0.06f; x <= 0.06f; x += 0.03f)
                    foreach (var c in colliders)
                        if (c.Raycast(new Ray(new Vector3(x, 2f, z), Vector3.down), out var hit, 3f))
                            best = Mathf.Max(best, hit.point.y);
                if (!float.IsNegativeInfinity(best)) hits.Add((z, best));
            }
            Object.DestroyImmediate(go);
            var seatRows = hits.Where(h => h.y > 0.3f && h.y < 0.6f).ToList();
            var shape = new SeatShape();
            if (seatRows.Count == 0) return shape;
            shape.seatTop = seatRows.Select(h => h.y).OrderBy(y => y).ElementAt(seatRows.Count / 2);
            var flat = seatRows.Where(h => Mathf.Abs(h.y - shape.seatTop) < 0.03f).ToList();
            shape.seatFront = flat.Max(h => h.z);
            shape.seatBack = flat.Min(h => h.z);
            shape.seatCenter = (shape.seatFront + shape.seatBack) * 0.5f;
            return shape;
        }

        public static SitShape MeasureSit(GameObject root, AnimationClip sit)
        {
            var animator = root.GetComponentInChildren<Animator>();
            var model = animator.gameObject;
            sit.SampleAnimation(model, sit.length);
            var shape = new SitShape { contact = float.MaxValue, kneeZ = float.MinValue, kneeTop = float.MinValue, buttockZ = float.MaxValue, footZ = float.MinValue, footY = float.MaxValue };
            var hips = Bone(model, "Hips").position - root.transform.position;
            shape.pelvisZ = Vector3.Dot(hips, root.transform.forward);
            var inv = root.transform.worldToLocalMatrix;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var m = smr.transform.localToWorldMatrix;
                foreach (var v in baked.vertices)
                {
                    var p = inv.MultiplyPoint3x4(m.MultiplyPoint3x4(v));
                    if (Mathf.Abs(p.x) < 0.18f && p.y < hips.y + 0.05f && p.y > 0.15f && p.z < hips.z + 0.08f && p.z > hips.z - 0.2f)
                    {
                        shape.contact = Mathf.Min(shape.contact, p.y);
                        shape.buttockZ = Mathf.Min(shape.buttockZ, p.z);
                    }
                    if (p.y > 0.2f && p.y < hips.y + 0.25f) shape.kneeZ = Mathf.Max(shape.kneeZ, p.z);
                    if (p.z > hips.z + 0.2f && p.y < hips.y + 0.3f) shape.kneeTop = Mathf.Max(shape.kneeTop, p.y);
                    if (p.y < 0.2f) shape.footZ = Mathf.Max(shape.footZ, p.z);
                    shape.footY = Mathf.Min(shape.footY, p.y);
                }
                Object.DestroyImmediate(baked);
            }
            return shape;
        }

        static AnimationClip SitClip(string model, bool monster) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Gen}/Animations/Clips/{(monster ? "M_" : "H_")}{System.IO.Path.GetFileNameWithoutExtension(model)}_SitDown.anim");

        public static Vector2 MeasureTable(string id)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(PropAsset(id));
            go.transform.position = Vector3.zero;
            var colliders = go.GetComponentsInChildren<MeshFilter>().Select(mf => mf.gameObject.AddComponent<MeshCollider>()).ToList();
            Physics.SyncTransforms();
            float top = 0f, radius = 0f;
            for (float z = 0f; z <= 0.7f; z += 0.01f)
                foreach (var c in colliders)
                    if (c.Raycast(new Ray(new Vector3(0f, 3f, -z), Vector3.down), out var hit, 4f) && hit.point.y > 0.5f)
                    {
                        top = Mathf.Max(top, hit.point.y);
                        radius = z;
                    }
            Object.DestroyImmediate(go);
            return new Vector2(top, radius);
        }

        public static void MeasureSeats()
        {
            var table = MeasureTable("round_wooden_table_02");
            Debug.Log($"SEAT table top={table.x:F3} radius={table.y:F3}");
            var chair = MeasureChair("painted_wooden_chair_01");
            Debug.Log($"SEAT chair top={chair.seatTop:F3} front={chair.seatFront:F3} back={chair.seatBack:F3} center={chair.seatCenter:F3}");
            foreach (var (prefab, model, monster) in new[]
                     {
                         ("Actor_Sasha", SashaModel, false), ("Actor_Arkady", GuestModel, false),
                         ("Actor_Regular", MonsterModel, true), ("RegularGuest", GuestModel, false),
                     })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Gen}/Prefabs/{prefab}.prefab");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var s = MeasureSit(go, SitClip(model, monster));
                Debug.Log($"SEAT {prefab} contact={s.contact:F3} pelvisZ={s.pelvisZ:F3} buttockZ={s.buttockZ:F3} kneeZ={s.kneeZ:F3} kneeTop={s.kneeTop:F3} footZ={s.footZ:F3} footY={s.footY:F3}");
                Object.DestroyImmediate(go);
            }
        }
    }
}
