using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        enum Persona { Sasha, Arkady, Monster }

        const int MSkin = 0, MLips = 1, MHair = 2, MBrow = 3, MShirt = 4, MTrousers = 5, MShoes = 6, MApron = 7, MCoat = 8,
            MNails = 9, MMouth = 10, MTeeth = 11, MBelt = 12, MTie = 13, MSole = 14, MSocket = 15;

        static readonly string[] RigBones =
        {
            "Hips", "Abdomen", "Torso", "Neck", "Head",
            "Shoulder.L", "UpperArm.L", "LowerArm.L", "Fist.L",
            "Shoulder.R", "UpperArm.R", "LowerArm.R", "Fist.R",
            "UpperLeg.L", "LowerLeg.L", "Foot.L", "UpperLeg.R", "LowerLeg.R", "Foot.R"
        };

        const int BHips = 0, BAbd = 1, BTorso = 2, BNeck = 3, BHead = 4;
        static int BSh(int s) => 5 + 4 * s;
        static int BUa(int s) => 6 + 4 * s;
        static int BLa(int s) => 7 + 4 * s;
        static int BFi(int s) => 8 + 4 * s;
        static int BUl(int s) => 13 + 3 * s;
        static int BLl(int s) => 14 + 3 * s;
        static int BFt(int s) => 15 + 3 * s;
        static float Sx(int s) => s == 0 ? -1f : 1f;

        class RigProfile
        {
            public readonly Dictionary<string, Vector3> local = new Dictionary<string, Vector3>();
            public readonly Dictionary<string, Vector3> foot = new Dictionary<string, Vector3>();
        }

        class HumanAsset
        {
            public Mesh mesh;
            public float sole, top, ankle;
            public readonly List<(Vector3 pos, float radius)> eyes = new List<(Vector3, float)>();
        }

        static readonly Dictionary<string, RigProfile> rigProfiles = new Dictionary<string, RigProfile>();
        static readonly Dictionary<string, AnimationClip> rigClips = new Dictionary<string, AnimationClip>();
        static readonly Dictionary<Persona, HumanAsset> humanAssets = new Dictionary<Persona, HumanAsset>();
        static Mesh eyeMesh;

        static void ResetHumanCaches()
        {
            rigProfiles.Clear();
            rigClips.Clear();
            humanAssets.Clear();
            lidMeshes.Clear();
            eyeMesh = null;
            Directory.CreateDirectory(Gen + "/Animations/Clips");
            CreateHumanMaterials();
        }

        static RigProfile ApplyProfile(GameObject model, bool monster)
        {
            Transform T(string n) => Bone(model, n);
            var old = RigBones.Concat(new[] { "Bone" }).ToDictionary(n => n, n => T(n).position);
            void Put(string n, Vector3 p) => T(n).position = p;
            Vector3 Dir(string from, string to) => (old[to] - old[from]).normalized;

            if (!monster)
            {
                Put("Abdomen", new Vector3(0.001f, 1.04f, -0.045f));
                Put("Torso", new Vector3(0.001f, 1.22f, -0.035f));
                Put("Neck", new Vector3(0.001f, 1.48f, -0.02f));
                Put("Head", new Vector3(0.001f, 1.587f, -0.008f));
            }
            else
            {
                Put("Neck", new Vector3(0.001f, 1.93f, 0.015f));
                Put("Head", new Vector3(0.001f, 2.06f, 0.04f));
            }
            for (int s = 0; s < 2; s++)
            {
                float sx = Sx(s);
                string side = s == 0 ? ".L" : ".R";
                if (!monster)
                {
                    Put("Shoulder" + side, new Vector3(sx * 0.03f, 1.43f, 0f));
                    Put("UpperArm" + side, new Vector3(sx * 0.18f, 1.445f, -0.02f));
                }
                else
                {
                    Put("Shoulder" + side, new Vector3(sx * 0.06f, 1.7f, -0.01f));
                    Put("UpperArm" + side, new Vector3(sx * 0.25f, 1.75f, -0.02f));
                }
                Put("LowerArm" + side, T("UpperArm" + side).position + Dir("UpperArm" + side, "LowerArm" + side) * (monster ? 0.5f : 0.29f));
                Put("Fist" + side, T("LowerArm" + side).position + Dir("LowerArm" + side, "Fist" + side) * (monster ? 0.43f : 0.255f));
                var ul = old["UpperLeg" + side];
                Put("UpperLeg" + side, new Vector3(sx * (monster ? 0.14f : 0.1f), ul.y, ul.z));
            }

            var profile = new RigProfile();
            foreach (var n in new[] { "Abdomen", "Torso", "Neck", "Head", "Shoulder.L", "UpperArm.L", "LowerArm.L", "Fist.L",
                         "Shoulder.R", "UpperArm.R", "LowerArm.R", "Fist.R", "UpperLeg.L", "UpperLeg.R" })
                profile.local[n] = T(n).localPosition;
            foreach (var side in new[] { ".L", ".R" })
                profile.foot["Foot" + side] = T("Bone").InverseTransformVector(T("UpperLeg" + side).position - old["UpperLeg" + side]);
            return profile;
        }

        static RigProfile Profile(string model, bool monster)
        {
            string key = model + (monster ? "#m" : "#h");
            if (rigProfiles.TryGetValue(key, out var cached)) return cached;
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
            var profile = ApplyProfile(go, monster);
            Object.DestroyImmediate(go);
            rigProfiles[key] = profile;
            return profile;
        }

        static AnimationClip RigClip(string model, string name, bool monster)
        {
            string key = (monster ? "M_" : "H_") + Path.GetFileNameWithoutExtension(model) + "_" + name;
            if (rigClips.TryGetValue(key, out var cached)) return cached;
            var src = ModelClip(model, name);
            var profile = Profile(model, monster);
            var dst = new AnimationClip { name = key, frameRate = src.frameRate };
            var bindings = new List<EditorCurveBinding>();
            var curves = new List<AnimationCurve>();
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var curve = AnimationUtility.GetEditorCurve(src, b);
                string bone = b.path.Substring(b.path.LastIndexOf('/') + 1);
                if (b.propertyName.StartsWith("m_LocalPosition."))
                {
                    int axis = b.propertyName[b.propertyName.Length - 1] - 'x';
                    if (profile.local.TryGetValue(bone, out var v))
                        curve = AnimationCurve.Constant(0f, Mathf.Max(src.length, 0.01f), v[axis]);
                    else if (profile.foot.TryGetValue(bone, out var dv))
                    {
                        var keys = curve.keys;
                        for (int i = 0; i < keys.Length; i++) keys[i].value += dv[axis];
                        curve.keys = keys;
                    }
                }
                bindings.Add(b);
                curves.Add(curve);
            }
            AnimationUtility.SetEditorCurves(dst, bindings.ToArray(), curves.ToArray());
            AnimationUtility.SetAnimationClipSettings(dst, AnimationUtility.GetAnimationClipSettings(src));
            string path = $"{Gen}/Animations/Clips/{key}.anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(dst, path);
            rigClips[key] = dst;
            return dst;
        }

        static void PoseBind(GameObject model)
        {
            for (int s = 0; s < 2; s++)
            {
                float sx = Sx(s);
                string side = s == 0 ? ".L" : ".R";
                var ul = Bone(model, "UpperLeg" + side);
                var ll = Bone(model, "LowerLeg" + side);
                var ft = Bone(model, "Foot" + side);
                float shin = Vector3.Distance(ll.position, ft.position);
                ul.rotation = Quaternion.FromToRotation(ul.up, new Vector3(sx * 0.03f, -1f, 0f).normalized) * ul.rotation;
                ll.rotation = Quaternion.FromToRotation(ll.up, new Vector3(sx * 0.01f, -1f, 0.02f).normalized) * ll.rotation;
                ft.position = ll.position + ll.up * shin;
            }
        }

        static GameObject BuildHuman(Persona look, string modelPath, Transform parent, float height, bool monster, Material overrideMaterial = null, string[] voices = null)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            model.name = "Model";
            model.transform.position = Vector3.zero;
            model.transform.rotation = Quaternion.identity;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.transform.childCount == 0 && smr.transform != model.transform) Object.DestroyImmediate(smr.gameObject);
                else Object.DestroyImmediate(smr);
            }
            ApplyProfile(model, monster);
            var saved = model.GetComponentsInChildren<Transform>(true).Select(t => (t, t.localPosition, t.localRotation, t.localScale)).ToList();
            PoseBind(model);

            var bones = RigBones.Select(n => Bone(model, n)).ToArray();
            if (!humanAssets.TryGetValue(look, out var asset))
            {
                asset = LoadBlenderHuman(look) ?? GenerateHuman(look, bones.Select(b => b.position).ToArray(), monster);
                asset.mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * model.transform.localToWorldMatrix).ToArray();
                string path = $"{Gen}/Meshes/Human_{look}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(asset.mesh, path);
                humanAssets[look] = asset;
            }

            var bodyGo = new GameObject("HumanBody");
            bodyGo.transform.SetParent(model.transform, false);
            var renderer = bodyGo.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = asset.mesh;
            renderer.bones = bones;
            renderer.rootBone = bones[BHips];
            renderer.sharedMaterial = overrideMaterial != null ? overrideMaterial : M(monster ? "HumanMonster" : "Human");
            renderer.updateWhenOffscreen = true;
            renderer.skinnedMotionVectors = false;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.quality = SkinQuality.Bone4;

            if (overrideMaterial == null)
            {
                var head = bones[BHead];
                var eyes = new List<Object>();
                var lids = new List<Object>();
                bool shapeBlink = asset.mesh.GetBlendShapeIndex("BlinkL") >= 0;
                int i = 0;
                foreach (var (pos, radius) in asset.eyes)
                {
                    string side = i++ == 0 ? ".L" : ".R";
                    var eye = new GameObject("Eye" + side);
                    eye.transform.position = pos;
                    eye.transform.rotation = Quaternion.identity;
                    eye.transform.localScale = Vector3.one * radius;
                    eye.AddComponent<MeshFilter>().sharedMesh = EyeMesh();
                    var mr = eye.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = M("Eye_" + look);
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.lightProbeUsage = LightProbeUsage.Off;
                    eye.transform.SetParent(head, true);
                    eyes.Add(eye.transform);
                    if (monster || shapeBlink) continue;

                    var lid = new GameObject("Lid" + side);
                    lid.transform.position = pos;
                    lid.transform.rotation = Quaternion.identity;
                    lid.transform.localScale = Vector3.one * radius * 1.06f;
                    lid.AddComponent<MeshFilter>().sharedMesh = LidMesh(look, asset, pos, radius);
                    var lr = lid.AddComponent<MeshRenderer>();
                    lr.sharedMaterial = M("Human");
                    lr.shadowCastingMode = ShadowCastingMode.Off;
                    lr.lightProbeUsage = LightProbeUsage.Off;
                    lid.transform.SetParent(head, true);
                    lids.Add(lid.transform);
                }
                var face = model.AddComponent<FaceRig>();
                Set(face, "head", head);
                Set(face, "eyes", eyes.ToArray());
                Set(face, "lids", lids.ToArray());
                Set(face, "blind", monster);
                if (asset.mesh.blendShapeCount > 0) Set(face, "face", renderer);
                Set(face, "voices", voices ?? new string[0]);
            }

            foreach (var (t, p, r, sc) in saved)
            {
                if (t == null) continue;
                t.localPosition = p;
                t.localRotation = r;
                t.localScale = sc;
            }

            RigClip(modelPath, "Idle", monster).SampleAnimation(model, 0f);
            float plantedAnkle = Mathf.Min(Bone(model, "Foot.L").position.y, Bone(model, "Foot.R").position.y);
            foreach (var (t, p, r, sc) in saved)
            {
                if (t == null) continue;
                t.localPosition = p;
                t.localRotation = r;
                t.localScale = sc;
            }
            float scale = height / (asset.top - asset.sole);
            model.transform.SetParent(parent, false);
            model.transform.localPosition = new Vector3(0f, (asset.ankle - asset.sole - plantedAnkle) * scale, 0f);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * scale;
            return model;
        }

        static void CreateHumanMaterials()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/Character.shader");
            var human = new Material(shader) { name = "Human" };
            human.SetFloat("_Smoothness", 1f);
            human.SetFloat("_Scatter", 0.9f);
            human.SetFloat("_Detail", 0.55f);
            SaveMaterial(human, "Human");
            var monster = new Material(shader) { name = "HumanMonster" };
            monster.SetFloat("_Smoothness", 0.85f);
            monster.SetFloat("_Scatter", 0.55f);
            monster.SetColor("_ScatterColor", new Color(0.55f, 0.5f, 0.25f));
            monster.SetFloat("_Detail", 1.6f);
            SaveMaterial(monster, "HumanMonster");

            EyeMaterial("Eye_Sasha", new Color(0.32f, 0.2f, 0.11f), false);
            EyeMaterial("Eye_Arkady", new Color(0.36f, 0.45f, 0.5f), false);
            EyeMaterial("Eye_Monster", new Color(1f, 0.12f, 0.03f), true);
        }

        static void EyeMaterial(string name, Color iris, bool monster)
        {
            const int W = 256, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = (y + 0.5f) / H, u = (x + 0.5f) / W;
                float fiber = Sculpt.Noise(new Vector3(u * 90f, v * 14f, 0.5f));
                Color sclera = monster ? new Color(0.04f, 0.03f, 0.03f) : new Color(0.86f, 0.83f, 0.79f);
                float vein = Mathf.Clamp01(1f - Mathf.Abs(Sculpt.Noise(new Vector3(u * 40f, v * 30f, 2f)) - 0.5f) * 30f) * Mathf.InverseLerp(0.25f, 0.55f, v);
                sclera = Color.Lerp(sclera, monster ? new Color(0.35f, 0.08f, 0.05f) : new Color(0.75f, 0.42f, 0.4f), vein * (monster ? 0.8f : 0.35f));
                Color c;
                if (monster)
                {
                    float glow = Mathf.Clamp01(Mathf.InverseLerp(0.17f, 0.08f, v)) * (0.7f + fiber * 0.6f);
                    c = Color.Lerp(sclera, iris, glow);
                    if (v < 0.03f) c = new Color(0.02f, 0f, 0f);
                }
                else if (v < 0.052f) c = new Color(0.015f, 0.012f, 0.01f);
                else if (v < 0.163f)
                {
                    float t = Mathf.InverseLerp(0.052f, 0.163f, v);
                    c = Color.Lerp(iris * 1.25f, iris * 0.6f, t) * (0.75f + fiber * 0.5f);
                    c = Color.Lerp(c, new Color(0.05f, 0.04f, 0.03f), Mathf.InverseLerp(0.14f, 0.163f, v) * 0.8f);
                }
                else c = Color.Lerp(new Color(0.2f, 0.17f, 0.15f), sclera, Mathf.InverseLerp(0.163f, 0.19f, v));
                c.a = 1f;
                px[x + y * W] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            string texPath = $"{Gen}/Materials/T_{name}.png";
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            var m = new Material(LitShader) { name = name };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.92f);
            if (monster)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1.6f, 0.12f, 0.04f));
                m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            SetOpaque(m);
            SaveMaterial(m, name);
        }

        static Mesh EyeMesh()
        {
            if (eyeMesh != null) return eyeMesh;
            const int Lat = 20, Lon = 28;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= Lat; i++)
            for (int j = 0; j <= Lon; j++)
            {
                float th = Mathf.PI * i / Lat, ph = 2f * Mathf.PI * j / Lon;
                verts.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)));
                uvs.Add(new Vector2((float)j / Lon, (float)i / Lat));
            }
            for (int i = 0; i < Lat; i++)
            for (int j = 0; j < Lon; j++)
            {
                int a = i * (Lon + 1) + j, b = a + Lon + 1;
                tris.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
            eyeMesh = new Mesh { name = "EyeSphere" };
            eyeMesh.SetVertices(verts);
            eyeMesh.SetUVs(0, uvs);
            eyeMesh.SetTriangles(tris, 0);
            var t0 = verts[tris[3]];
            var faceN = Vector3.Cross(verts[tris[4]] - verts[tris[3]], verts[tris[5]] - verts[tris[3]]);
            if (Vector3.Dot(faceN, t0) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                eyeMesh.SetTriangles(tris, 0);
            }
            eyeMesh.SetNormals(verts);
            eyeMesh.RecalculateBounds();
            string path = $"{Gen}/Meshes/EyeSphere.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(eyeMesh, path);
            return eyeMesh;
        }

        static readonly Dictionary<Persona, Mesh> lidMeshes = new Dictionary<Persona, Mesh>();

        static Color NearestColor(Mesh mesh, Vector3 point)
        {
            var verts = mesh.vertices;
            var colors = mesh.colors;
            if (colors.Length != verts.Length) return Palette(Persona.Sasha, MSkin);
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                float d = (verts[i] - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return colors[best];
        }

        static Mesh LidMesh(Persona look, HumanAsset asset, Vector3 eye, float radius)
        {
            if (lidMeshes.TryGetValue(look, out var cached) && cached != null) return cached;
            var skin = NearestColor(asset.mesh, eye + new Vector3(0f, radius * 1.05f, radius * 0.75f));
            var lash = Color.Lerp(skin, Palette(look, MBrow), 0.85f);
            const int Rows = 14, Cols = 22;
            const float Low = -34f, High = 90f, Span = 100f;
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var bind = new List<Vector4>();
            var info = new List<Vector2>();
            var tris = new List<int>();
            for (int r = 0; r <= Rows; r++)
            for (int c = 0; c <= Cols; c++)
            {
                float e = Mathf.Lerp(Low, High, (float)r / Rows) * Mathf.Deg2Rad;
                float a = Mathf.Lerp(-Span, Span, (float)c / Cols) * Mathf.Deg2Rad;
                var v = new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
                verts.Add(v);
                var col = r == 0 ? lash : Color.Lerp(skin, skin * 0.92f, Mathf.Clamp01(1f - r / 3f));
                col.a = r == 0 ? 0.2f : skin.a;
                cols.Add(col);
                var w = eye + v * radius * 1.06f;
                bind.Add(new Vector4(w.x, w.y, w.z, 0f));
                info.Add(new Vector2(r == 0 ? 0.55f : 0.9f, 0f));
            }
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                int a = r * (Cols + 1) + c, b = a + Cols + 1;
                tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var faceN = Vector3.Cross(verts[tris[1]] - verts[tris[0]], verts[tris[2]] - verts[tris[0]]);
            if (Vector3.Dot(faceN, verts[tris[0]]) < 0f)
                for (int t = 0; t < tris.Count; t += 3) { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }
            var mesh = new Mesh { name = "Lid_" + look };
            mesh.SetVertices(verts);
            mesh.SetNormals(verts);
            mesh.SetColors(cols);
            mesh.SetUVs(0, bind);
            mesh.SetUVs(1, info);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            string path = $"{Gen}/Meshes/Lid_{look}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            lidMeshes[look] = mesh;
            return mesh;
        }

        static HumanAsset GenerateHuman(Persona look, Vector3[] P, bool monster)
        {
            var body = new Sculpt();
            var head = new Sculpt();
            var hands = new[] { new Sculpt(), new Sculpt() };
            var asset = new HumanAsset();
            if (monster) MonsterBody(body, P);
            else HumanBody(body, P, look);
            DesignHead(head, P, look, asset);
            for (int s = 0; s < 2; s++) DesignHand(hands[s], P, s, look);

            var sm = new SculptMesh();
            var partOf = new List<int>();
            void Run(Sculpt sc, float cell, int part)
            {
                sc.Prepare();
                int before = sm.positions.Count;
                int triBefore = sm.triangles.Count;
                sc.Polygonize(SculptBounds(sc), cell, sm);
                for (int i = before; i < sm.positions.Count; i++) partOf.Add(part);
                if (part == 0) return;
                var kept = new List<int>();
                for (int i = triBefore; i < sm.triangles.Count; i += 3)
                {
                    bool hidden = true;
                    for (int k = 0; k < 3 && hidden; k++)
                        if (body.Eval(sm.positions[sm.triangles[i + k]]) > -0.003f) hidden = false;
                    if (!hidden) kept.AddRange(new[] { sm.triangles[i], sm.triangles[i + 1], sm.triangles[i + 2] });
                }
                sm.triangles.RemoveRange(triBefore, sm.triangles.Count - triBefore);
                sm.triangles.AddRange(kept);
            }
            Run(body, monster ? 0.009f : 0.0085f, 0);
            Run(head, 0.0031f, 1);
            Run(hands[0], 0.0031f, 2);
            Run(hands[1], 0.0031f, 2);

            var used = new int[sm.positions.Count];
            for (int i = 0; i < used.Length; i++) used[i] = -1;
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var colors = new List<Color>();
            var uv0 = new List<Vector4>();
            var uv1 = new List<Vector2>();
            var triangles = new List<int>(sm.triangles.Count);
            foreach (int v in sm.triangles)
            {
                if (used[v] < 0)
                {
                    used[v] = positions.Count;
                    var p = sm.positions[v];
                    positions.Add(p);
                    normals.Add(sm.normals[v]);
                    weights.Add(sm.weights[v]);
                    var c = new Color(0f, 0f, 0f, 0f);
                    int dominant = 0;
                    float dw = -1f;
                    foreach (var (mat, w) in sm.mats[v])
                    {
                        c += VertexColor(look, mat, p, P[BHead], partOf[v]) * w;
                        if (w > dw) { dw = w; dominant = mat; }
                    }
                    float ao = sm.ao[v];
                    c = new Color(c.r * Mathf.Lerp(1f, ao, 0.35f), c.g * Mathf.Lerp(1f, ao, 0.4f), c.b * Mathf.Lerp(1f, ao, 0.42f), c.a);
                    colors.Add(c);
                    uv0.Add(new Vector4(p.x, p.y, p.z, 0f));
                    uv1.Add(new Vector2(ao, MatType(dominant)));
                }
                triangles.Add(used[v]);
            }

            var mesh = new Mesh { name = "Human_" + look, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(triangles, 0);
            mesh.boneWeights = weights.ToArray();
            mesh.RecalculateBounds();
            asset.mesh = mesh;
            asset.sole = positions.Min(p => p.y);
            asset.top = positions.Max(p => p.y);
            asset.ankle = (P[BFt(0)].y + P[BFt(1)].y) * 0.5f;
            Debug.Log($"HUMAN {look}: verts={positions.Count} tris={triangles.Count / 3} sole={asset.sole:F3} top={asset.top:F3} ankle={asset.ankle:F3}");
            return asset;
        }

        static Bounds SculptBounds(Sculpt s)
        {
            bool first = true;
            var b = new Bounds();
            foreach (var p in s.prims)
            {
                if (p.subtract) continue;
                var pb = new Bounds(p.center, Vector3.one * p.radius * 2f);
                if (first) { b = pb; first = false; }
                else b.Encapsulate(pb);
            }
            b.Expand(0.03f);
            return b;
        }

        static float MatType(int mat)
        {
            switch (mat)
            {
                case MHair: case MBrow: return 2f;
                case MShirt: case MTrousers: case MApron: case MCoat: return 1f;
                case MTie: return 4f;
                case MShoes: case MNails: case MMouth: case MTeeth: case MBelt: case MSole: case MSocket: return 3f;
                default: return 0f;
            }
        }

        static Color Srgb(float r, float g, float b, float smooth) => new Color(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), smooth);

        static Color Palette(Persona look, int mat)
        {
            switch (look)
            {
                case Persona.Sasha:
                    switch (mat)
                    {
                        case MSkin: return Srgb(0.84f, 0.66f, 0.56f, 0.42f);
                        case MLips: return Srgb(0.74f, 0.46f, 0.43f, 0.55f);
                        case MHair: return Srgb(0.16f, 0.11f, 0.08f, 0.5f);
                        case MBrow: return Srgb(0.14f, 0.1f, 0.08f, 0.3f);
                        case MShirt: return Srgb(0.26f, 0.31f, 0.38f, 0.12f);
                        case MTrousers: return Srgb(0.15f, 0.15f, 0.17f, 0.1f);
                        case MShoes: return Srgb(0.14f, 0.1f, 0.08f, 0.65f);
                        case MApron: return Srgb(0.4f, 0.27f, 0.17f, 0.22f);
                        case MBelt: return Srgb(0.2f, 0.13f, 0.08f, 0.5f);
                    }
                    break;
                case Persona.Arkady:
                    switch (mat)
                    {
                        case MSkin: return Srgb(0.83f, 0.67f, 0.6f, 0.38f);
                        case MLips: return Srgb(0.7f, 0.48f, 0.46f, 0.45f);
                        case MHair: return Srgb(0.68f, 0.67f, 0.64f, 0.4f);
                        case MBrow: return Srgb(0.55f, 0.53f, 0.5f, 0.3f);
                        case MShirt: return Srgb(0.86f, 0.85f, 0.8f, 0.15f);
                        case MCoat: return Srgb(0.42f, 0.33f, 0.24f, 0.1f);
                        case MTrousers: return Srgb(0.3f, 0.3f, 0.31f, 0.1f);
                        case MShoes: return Srgb(0.32f, 0.18f, 0.09f, 0.7f);
                        case MTie: return Srgb(0.45f, 0.1f, 0.1f, 0.2f);
                    }
                    break;
                case Persona.Monster:
                    switch (mat)
                    {
                        case MSkin: return Srgb(0.5f, 0.52f, 0.46f, 0.5f);
                        case MLips: return Srgb(0.35f, 0.25f, 0.27f, 0.6f);
                        case MHair: return Srgb(0.12f, 0.11f, 0.1f, 0.4f);
                        case MBrow: return Srgb(0.12f, 0.11f, 0.1f, 0.3f);
                        case MTrousers: return Srgb(0.19f, 0.17f, 0.15f, 0.12f);
                        case MCoat: return Srgb(0.16f, 0.14f, 0.13f, 0.1f);
                        case MNails: return Srgb(0.18f, 0.15f, 0.09f, 0.75f);
                        case MMouth: return Srgb(0.035f, 0.008f, 0.008f, 0.35f);
                        case MTeeth: return Srgb(0.62f, 0.56f, 0.4f, 0.6f);
                        case MSocket: return Srgb(0.02f, 0.012f, 0.012f, 0.3f);
                    }
                    break;
            }
            switch (mat)
            {
                case MNails: return Srgb(0.85f, 0.7f, 0.66f, 0.75f);
                case MMouth: return Srgb(0.25f, 0.07f, 0.07f, 0.7f);
                case MTeeth: return Srgb(0.85f, 0.82f, 0.72f, 0.6f);
                case MSole: return Srgb(0.08f, 0.07f, 0.06f, 0.2f);
                case MSocket: return Srgb(0.1f, 0.06f, 0.05f, 0.4f);
                case MBelt: return Srgb(0.12f, 0.08f, 0.06f, 0.5f);
                default: return Palette(look, MSkin);
            }
        }

        static float Blob(Vector3 q, Vector3 c, float r) => Mathf.Exp(-(q - c).sqrMagnitude / (r * r));

        static Color VertexColor(Persona look, int mat, Vector3 p, Vector3 headPos, int part)
        {
            var c = Palette(look, mat);
            var q = p - headPos;
            if (mat == MSkin)
            {
                if (look == Persona.Monster)
                {
                    float mottled = Sculpt.Fbm(p * 11f);
                    c = Color.Lerp(c, Srgb(0.42f, 0.33f, 0.38f, c.a), Mathf.Clamp01((mottled - 0.45f) * 2.2f));
                    float vein = Mathf.Clamp01(1f - Mathf.Abs(Sculpt.Noise(p * 26f) - 0.5f) * 22f);
                    c = Color.Lerp(c, Srgb(0.2f, 0.24f, 0.3f, c.a), vein * 0.75f);
                    float rot = Mathf.Clamp01((Sculpt.Fbm(p * 5f + Vector3.one * 9f) - 0.6f) * 3f);
                    c = Color.Lerp(c, Srgb(0.3f, 0.25f, 0.16f, c.a), rot * 0.6f);
                    if (part == 1)
                    {
                        float eyes = Blob(new Vector3(Mathf.Abs(q.x), q.y, q.z), new Vector3(0.033f, 0.083f, 0.085f), 0.028f);
                        c = Color.Lerp(c, Srgb(0.12f, 0.08f, 0.09f, c.a), eyes * 0.85f);
                        float mouth = Blob(q, new Vector3(0f, -0.01f, 0.095f), 0.035f);
                        c = Color.Lerp(c, Srgb(0.25f, 0.12f, 0.12f, c.a), mouth * 0.6f);
                    }
                    if (part == 2) c = Color.Lerp(c, Srgb(0.3f, 0.26f, 0.24f, c.a), 0.35f);
                    return c;
                }
                float sx = Mathf.Abs(q.x);
                var qa = new Vector3(sx, q.y, q.z);
                var tone = Sculpt.Fbm(p * 30f);
                c *= 0.95f + tone * 0.1f;
                if (part == 1)
                {
                    var warm = Srgb(0.86f, 0.52f, 0.47f, c.a);
                    c = Color.Lerp(c, warm, Blob(qa, new Vector3(0.045f, 0.052f, 0.075f), 0.024f) * 0.4f);
                    c = Color.Lerp(c, warm, Blob(q, new Vector3(0f, 0.035f, 0.115f), 0.014f) * 0.35f);
                    c = Color.Lerp(c, warm, Blob(qa, new Vector3(0.082f, 0.06f, -0.01f), 0.025f) * 0.45f);
                    c = Color.Lerp(c, Srgb(0.6f, 0.47f, 0.48f, c.a), Blob(qa, new Vector3(0.032f, 0.066f, 0.088f), 0.011f) * 0.55f);
                    if (look == Persona.Sasha)
                    {
                        float jaw = Mathf.Clamp01(Mathf.InverseLerp(0.045f, 0.015f, q.y)) * Mathf.Clamp01(Mathf.InverseLerp(-0.07f, -0.035f, q.y));
                        float front = Mathf.Clamp01(Mathf.InverseLerp(0.0f, 0.05f, q.z));
                        float lip = Blob(q, new Vector3(0f, 0.002f, 0.104f), 0.018f);
                        float stubble = jaw * front * (1f - lip * 0.8f) + Blob(q, new Vector3(0f, 0.017f, 0.11f), 0.012f) * 0.8f;
                        c = Color.Lerp(c, Srgb(0.5f, 0.44f, 0.42f, 0.3f), Mathf.Clamp01(stubble) * 0.4f);
                    }
                    if (look == Persona.Arkady)
                    {
                        float spots = Mathf.Clamp01((Sculpt.Noise(p * 140f) - 0.78f) * 5f) * Mathf.Clamp01(Mathf.InverseLerp(0.08f, 0.16f, q.y));
                        c = Color.Lerp(c, Srgb(0.62f, 0.46f, 0.36f, c.a), spots * 0.5f);
                    }
                }
                if (part == 2) c = Color.Lerp(c, Srgb(0.86f, 0.58f, 0.52f, c.a), 0.12f);
                return c;
            }
            if (mat == MApron)
            {
                float stain = Mathf.Clamp01((Sculpt.Fbm(p * 7f) - 0.58f) * 4f);
                c = Color.Lerp(c, Srgb(0.22f, 0.13f, 0.08f, 0.35f), stain * 0.6f);
            }
            if (mat == MShirt || mat == MTrousers || mat == MCoat || mat == MApron)
                c *= 0.9f + Sculpt.Fbm(p * 9f) * 0.2f;
            if (look == Persona.Monster && (mat == MCoat || mat == MTrousers))
            {
                float grime = Mathf.Clamp01((Sculpt.Fbm(p * 6f) - 0.45f) * 2f);
                c = Color.Lerp(c, Srgb(0.09f, 0.06f, 0.05f, 0.4f), grime * 0.7f);
            }
            return c;
        }

        static Func<Vector3, (int, float)[]> Mix(params (int bone, float w)[] w) => _ => w;

        static void HumanBody(Sculpt s, Vector3[] P, Persona look)
        {
            bool sasha = look == Persona.Sasha;
            float bulk = sasha ? 1.04f : 1.05f;
            float belly = sasha ? 0f : 0.012f;
            int top = sasha ? MShirt : MCoat;
            var ul = new[] { P[BUl(0)], P[BUl(1)] };
            float ulY = (ul[0].y + ul[1].y) * 0.5f, ulZ = ul[0].z;

            s.Ellipsoid(new Vector3(0f, ulY, ulZ - 0.005f), new Vector3(0.146f, 0.105f, 0.11f), BHips, MTrousers, 0.03f);
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                var b = s.Ellipsoid(new Vector3(sx * 0.062f, ulY - 0.055f, ulZ - 0.055f), new Vector3(0.072f, 0.08f, 0.065f), BHips, MTrousers, 0.03f);
                b.weights = Mix((BHips, 0.55f), (BUl(i), 0.45f));
            }
            s.Ellipsoid(new Vector3(0f, P[BAbd].y, -0.028f), new Vector3((sasha ? 0.138f : 0.153f) * bulk, 0.12f, 0.098f + belly), BAbd, top, 0.05f);
            s.Ellipsoid(new Vector3(0f, P[BTorso].y + 0.06f, -0.035f), new Vector3(0.15f * bulk, 0.17f, 0.106f + belly * 0.4f), BTorso, top, 0.04f);
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                s.Ellipsoid(new Vector3(sx * 0.062f, P[BTorso].y + 0.1f, 0.025f), new Vector3(0.07f, 0.058f, 0.05f), BTorso, top, 0.035f);
                var trap = s.Cone(new Vector3(sx * 0.035f, P[BNeck].y - 0.025f, -0.035f), new Vector3(sx * 0.17f, P[BUa(i)].y + 0.008f, -0.03f), 0.055f, 0.047f, BTorso, top, 0.045f);
                trap.weights = Mix((BTorso, 0.6f), (BSh(i), 0.4f));
                var delt = s.Ellipsoid(P[BUa(i)] + new Vector3(sx * 0.012f, -0.005f, 0f), new Vector3(0.052f, 0.064f, 0.056f), BUa(i), top, 0.03f);
                delt.weights = Mix((BUa(i), 0.7f), (BSh(i), 0.3f));
            }
            s.Ellipsoid(new Vector3(0f, P[BTorso].y + 0.14f, -0.075f), new Vector3(0.14f, 0.09f, 0.065f), BTorso, top, 0.04f);

            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                Vector3 ua = P[BUa(i)], la = P[BLa(i)], fi = P[BFi(i)];
                if (sasha)
                {
                    var fa = (fi - la).normalized;
                    s.Cone(ua, la, 0.047f, 0.043f, BUa(i), MShirt, 0.02f);
                    var elbowS = s.Ellipsoid(la, Vector3.one * 0.044f, BLa(i), MShirt, 0.03f);
                    elbowS.weights = Mix((BLa(i), 0.5f), (BUa(i), 0.5f));
                    var roll = s.Cone(la - fa * 0.005f, la + fa * 0.06f, 0.05f, 0.046f, BLa(i), MShirt, 0.006f);
                    roll.bump = 0.002f;
                    roll.bumpFreq = 90f;
                    roll.weights = Mix((BLa(i), 0.8f), (BUa(i), 0.2f));
                }
                else
                {
                    s.Cone(ua, la, 0.048f, 0.042f, BUa(i), MCoat, 0.02f);
                    var elbow = s.Ellipsoid(la, Vector3.one * 0.043f, BLa(i), MCoat, 0.03f);
                    elbow.weights = Mix((BLa(i), 0.5f), (BUa(i), 0.5f));
                    var a = (fi - la).normalized;
                    s.Cone(la, fi - a * 0.02f, 0.042f, 0.038f, BLa(i), MCoat, 0.02f);
                    var cuff = s.Cone(fi - a * 0.05f, fi - a * 0.005f, 0.036f, 0.036f, BLa(i), MShirt, 0.004f);
                    cuff.bias = -0.002f;
                }

                Vector3 l = P[BLl(i)], ft = P[BFt(i)];
                var thigh = s.Cone(ul[i] + new Vector3(0f, 0.03f, 0f), l, 0.088f, 0.058f, BUl(i), MTrousers, 0.04f);
                thigh.bump = 0.0025f;
                thigh.bumpFreq = 25f;
                var knee = s.Ellipsoid(l + new Vector3(0f, 0f, 0.008f), new Vector3(0.057f, 0.062f, 0.06f), BLl(i), MTrousers, 0.03f);
                knee.weights = Mix((BLl(i), 0.5f), (BUl(i), 0.5f));
                s.Ellipsoid(Vector3.Lerp(l, ft, 0.3f) + new Vector3(0f, 0f, -0.018f), new Vector3(0.054f, 0.09f, 0.055f), BLl(i), MTrousers, 0.03f);
                var shin = s.Cone(l, ft + new Vector3(0f, 0.012f, -0.004f), 0.055f, 0.051f, BLl(i), MTrousers, 0.03f);
                shin.bump = 0.002f;
                shin.bumpFreq = 30f;
                Shoe(s, ft, i, sasha ? MShoes : MShoes);
            }

            if (sasha)
            {
                var apron = s.Ellipsoid(new Vector3(0f, 0.93f, -0.02f), new Vector3(0.19f, 0.6f, 0.15f), BHips, MApron, 0.004f);
                apron.clip = p => Mathf.Max(Mathf.Max(0.035f - p.z, p.y - 1.37f), Mathf.Max(0.5f - p.y, Mathf.Abs(p.x) - Mathf.Lerp(0.165f, 0.105f, Mathf.InverseLerp(1.04f, 1.14f, p.y))));
                apron.weights = p =>
                {
                    if (p.y > 1.0f) return new[] { (BAbd, 0.6f), (BTorso, 0.4f) };
                    float t = Mathf.InverseLerp(1.0f, 0.55f, p.y);
                    float left = Mathf.Clamp01(0.5f - p.x * 4f);
                    return new[] { (BHips, 1f - 0.22f * t), (BUl(0), 0.22f * t * left), (BUl(1), 0.22f * t * (1f - left)) };
                };
                apron.shell = 0.0065f;
                apron.bias = 0.004f;
                var tie = s.Ellipsoid(new Vector3(0f, 1.0f, -0.03f), new Vector3(0.152f, 0.013f, 0.112f), BAbd, MApron, 0.004f);
                tie.bias = 0.002f;
                for (int i = 0; i < 2; i++)
                {
                    float sx = Sx(i);
                    var strap = s.Cone(new Vector3(sx * 0.098f, 1.36f, 0.105f), new Vector3(sx * 0.065f, 1.5f, -0.015f), 0.0075f, 0.0075f, BTorso, MApron, 0.003f);
                    strap.bias = 0.003f;
                    s.Cone(new Vector3(sx * 0.052f, 1.505f, -0.045f), new Vector3(sx * 0.045f, 1.47f, 0.055f), 0.012f, 0.01f, BTorso, MShirt, 0.006f);
                }
                s.Cone(new Vector3(-0.05f, 1.51f, -0.05f), new Vector3(0.05f, 1.51f, -0.05f), 0.012f, 0.012f, BTorso, MShirt, 0.008f);
                var pocket = s.Box(new Vector3(0f, 0.8f, 0.112f), new Vector3(0.09f, 0.06f, 0.006f), 0.004f, BHips, MApron, 0.003f);
                pocket.weights = Mix((BHips, 0.7f), (BUl(0), 0.15f), (BUl(1), 0.15f));
            }
            else
            {
                var jacket = s.Box(new Vector3(0f, 1.13f, -0.033f), new Vector3(0.156f, 0.25f, 0.11f + belly), 0.085f, BAbd, MCoat, 0.04f);
                jacket.weights = p => p.y > 1.15f ? new[] { (BTorso, 0.6f), (BAbd, 0.4f) } : new[] { (BAbd, 0.6f), (BHips, 0.4f) };
                var skirt = s.Box(new Vector3(0f, 0.92f, -0.033f), new Vector3(0.158f, 0.13f, 0.112f + belly * 0.5f), 0.07f, BHips, MCoat, 0.03f);
                skirt.clip = p => 0.79f - p.y;
                skirt.weights = p => new[] { (BHips, 0.7f), (BUl(0), p.x < 0 ? 0.3f : 0f), (BUl(1), p.x >= 0 ? 0.3f : 0f) };
                var v = s.Box(new Vector3(0f, 1.4f, 0.07f), new Vector3(0.035f, 0.07f, 0.012f), 0.01f, BTorso, MShirt, 0.006f, Quaternion.Euler(-14f, 0f, 0f));
                v.bias = 0.004f;
                var tieKnot = s.Ellipsoid(new Vector3(0f, 1.455f, 0.085f), new Vector3(0.012f, 0.01f, 0.008f), BTorso, MTie, 0.002f);
                tieKnot.bias = 0.006f;
                var tie = s.Box(new Vector3(0f, 1.36f, 0.094f), new Vector3(0.014f, 0.085f, 0.005f), 0.004f, BTorso, MTie, 0.003f, Quaternion.Euler(-12f, 0f, 0f));
                tie.bias = 0.006f;
                for (int i = 0; i < 2; i++)
                {
                    float sx = Sx(i);
                    var lapel = s.Cone(new Vector3(sx * 0.052f, 1.47f, 0.06f), new Vector3(sx * 0.07f, 1.24f, 0.115f), 0.011f, 0.009f, BTorso, MCoat, 0.01f);
                    lapel.bias = 0.002f;
                    var collar = s.Cone(new Vector3(sx * 0.05f, 1.51f, -0.045f), new Vector3(sx * 0.04f, 1.48f, 0.05f), 0.011f, 0.009f, BTorso, MShirt, 0.006f);
                    collar.bias = 0.002f;
                }
                s.Cone(new Vector3(-0.05f, 1.515f, -0.05f), new Vector3(0.05f, 1.515f, -0.05f), 0.012f, 0.012f, BTorso, MCoat, 0.008f);
                for (int k = 0; k < 2; k++)
                {
                    var button = s.Ellipsoid(new Vector3(0.012f, 1.13f - k * 0.1f, 0.112f + belly), new Vector3(0.008f, 0.008f, 0.004f), BAbd, MBelt, 0.002f);
                    button.bias = 0.004f;
                }
            }
            if (sasha)
            {
                var belt = s.Ellipsoid(new Vector3(0f, 0.985f, -0.03f), new Vector3(0.15f, 0.02f, 0.11f), BHips, MBelt, 0.004f);
                belt.bias = 0.001f;
            }
        }

        static void Shoe(Sculpt s, Vector3 ft, int side, int mat)
        {
            var yaw = Quaternion.Euler(0f, Sx(side) * 7f, 0f);
            Vector3 F(float x, float y, float z) => ft + yaw * new Vector3(x, y, z);
            int b = BFt(side);
            s.Ellipsoid(F(0f, -0.035f, -0.028f), new Vector3(0.04f, 0.035f, 0.05f), b, mat, 0.02f, yaw);
            s.Box(F(0f, -0.042f, 0.055f), new Vector3(0.043f, 0.029f, 0.1f), 0.026f, b, mat, 0.03f, yaw);
            s.Ellipsoid(F(0f, -0.047f, 0.15f), new Vector3(0.042f, 0.025f, 0.052f), b, mat, 0.02f, yaw);
            var sole = s.Box(F(0f, -0.066f, 0.058f), new Vector3(0.047f, 0.009f, 0.13f), 0.008f, b, MSole, 0.004f, yaw);
            sole.bias = 0.002f;
            var collar = s.Cone(F(0f, -0.02f, -0.005f), F(0f, 0.03f, -0.01f), 0.044f, 0.042f, b, mat, 0.02f);
            collar.weights = Mix((b, 0.6f), (BLl(side), 0.4f));
        }

        static void MonsterBody(Sculpt s, Vector3[] P)
        {
            var ul = new[] { P[BUl(0)], P[BUl(1)] };
            float ulY = ul[0].y, ulZ = ul[0].z;
            float ribY0 = P[BTorso].y - 0.02f;

            s.Ellipsoid(new Vector3(0f, ulY, ulZ), new Vector3(0.13f, 0.095f, 0.095f), BHips, MTrousers, 0.03f);
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                s.Ellipsoid(new Vector3(sx * 0.1f, ulY + 0.1f, ulZ + 0.03f), new Vector3(0.03f, 0.025f, 0.035f), BHips, MSkin, 0.02f);
            }
            s.Ellipsoid(new Vector3(0f, P[BAbd].y + 0.03f, -0.065f), new Vector3(0.1f, 0.2f, 0.062f), BAbd, MSkin, 0.08f);
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                var obl = s.Cone(new Vector3(sx * 0.11f, ribY0 + 0.02f, -0.04f), new Vector3(sx * 0.11f, ulY + 0.09f, -0.01f), 0.035f, 0.03f, BAbd, MSkin, 0.05f);
                obl.weights = Mix((BAbd, 0.6f), (BHips, 0.2f), (BTorso, 0.2f));
            }
            var ribs = s.Ellipsoid(new Vector3(0f, ribY0 + 0.17f, -0.05f), new Vector3(0.135f, 0.25f, 0.1f), BTorso, MSkin, 0.05f);
            ribs.displace = p =>
            {
                float y = p.y - ribY0;
                float mask = Mathf.Clamp01(Mathf.InverseLerp(0.02f, 0.08f, y)) * Mathf.Clamp01(Mathf.InverseLerp(0.36f, 0.28f, y)) * Mathf.Clamp01(Mathf.InverseLerp(-0.1f, -0.02f, p.z));
                float rib = Mathf.Pow(0.5f + 0.5f * Mathf.Cos((y + Mathf.Abs(p.x) * 0.35f) * Mathf.PI * 2f / 0.034f), 2f);
                return -rib * mask * 0.0045f;
            };
            s.Cone(new Vector3(0f, ribY0 + 0.38f, 0.045f), new Vector3(0f, ribY0 + 0.1f, 0.05f), 0.012f, 0.009f, BTorso, MSkin, 0.02f);
            for (int k = 0; k < 12; k++)
            {
                float y = 1.0f + k * 0.075f;
                int bone = y < P[BAbd].y + 0.1f ? BAbd : y < P[BNeck].y - 0.05f ? BTorso : BNeck;
                float z = y < ribY0 ? -0.115f : -0.14f;
                s.Ellipsoid(new Vector3(0f, y, z), new Vector3(0.013f, 0.011f, 0.014f), bone, MSkin, 0.02f);
            }
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                var trap = s.Cone(new Vector3(sx * 0.03f, P[BNeck].y - 0.06f, -0.04f), new Vector3(sx * 0.22f, P[BUa(i)].y + 0.0f, -0.03f), 0.04f, 0.032f, BTorso, MSkin, 0.04f);
                trap.weights = Mix((BTorso, 0.6f), (BSh(i), 0.4f));
                var clav = s.Cone(new Vector3(sx * 0.02f, P[BNeck].y - 0.08f, 0.05f), new Vector3(sx * 0.22f, P[BUa(i)].y + 0.01f, 0.0f), 0.012f, 0.01f, BTorso, MSkin, 0.015f);
                clav.weights = Mix((BTorso, 0.5f), (BSh(i), 0.5f));
                var delt = s.Ellipsoid(P[BUa(i)] + new Vector3(sx * 0.01f, 0f, 0f), new Vector3(0.04f, 0.05f, 0.045f), BUa(i), MSkin, 0.03f);
                delt.weights = Mix((BUa(i), 0.7f), (BSh(i), 0.3f));
                s.Cone(P[BUa(i)], P[BLa(i)], 0.034f, 0.027f, BUa(i), MSkin, 0.02f);
                var elbow = s.Ellipsoid(P[BLa(i)], new Vector3(0.031f, 0.033f, 0.031f), BLa(i), MSkin, 0.02f);
                elbow.weights = Mix((BLa(i), 0.5f), (BUa(i), 0.5f));

                Vector3 l = P[BLl(i)], ft = P[BFt(i)];
                var thigh = s.Cone(ul[i] + new Vector3(0f, 0.03f, 0f), l, 0.064f, 0.046f, BUl(i), MTrousers, 0.04f);
                thigh.bump = 0.003f;
                thigh.bumpFreq = 22f;
                var knee = s.Ellipsoid(l, new Vector3(0.05f, 0.052f, 0.05f), BLl(i), MTrousers, 0.02f);
                knee.weights = Mix((BLl(i), 0.5f), (BUl(i), 0.5f));
                var rag = s.Cone(l, Vector3.Lerp(l, ft, 0.6f), 0.052f, 0.05f, BLl(i), MTrousers, 0.01f);
                float seed = i * 13.1f;
                rag.clip = p => (Mathf.Lerp(l.y, ft.y, 0.5f) + (Sculpt.Fbm(new Vector3(p.x * 40f + seed, 0f, p.z * 40f)) - 0.5f) * 0.12f) - p.y;
                s.Cone(l, ft + new Vector3(0f, 0.01f, -0.01f), 0.04f, 0.028f, BLl(i), MSkin, 0.03f);
                BareFoot(s, ft, i);
            }

        }

        static void BareFoot(Sculpt s, Vector3 ft, int side)
        {
            var yaw = Quaternion.Euler(0f, Sx(side) * 9f, 0f);
            Vector3 F(float x, float y, float z) => ft + yaw * new Vector3(x, y, z);
            int b = BFt(side);
            float sx = Sx(side);
            s.Ellipsoid(F(0f, -0.04f, -0.02f), new Vector3(0.034f, 0.033f, 0.045f), b, MSkin, 0.02f, yaw);
            s.Box(F(0f, -0.045f, 0.06f), new Vector3(0.038f, 0.02f, 0.075f), 0.018f, b, MSkin, 0.03f, yaw);
            for (int t = 0; t < 5; t++)
            {
                float x = sx * (-0.026f + t * 0.014f);
                float len = 0.05f - t * 0.006f;
                var start = F(x, -0.052f, 0.12f - t * 0.006f);
                var end = F(x * 1.15f, -0.066f, 0.12f - t * 0.006f + len);
                s.Cone(start, end, 0.0105f - t * 0.0008f, 0.0075f - t * 0.0006f, b, MSkin, 0.008f);
                var nail = s.Ellipsoid(end + yaw * new Vector3(0f, 0.004f, -0.004f), new Vector3(0.006f, 0.002f, 0.007f), b, MNails, 0.002f, yaw);
                nail.bias = 0.002f;
            }
        }

        static void DesignHand(Sculpt s, Vector3[] P, int side, Persona look)
        {
            bool monster = look == Persona.Monster;
            float sx = Sx(side);
            Vector3 la = P[BLa(side)], w = P[BFi(side)];
            var a = (w - la).normalized;
            var t = Vector3.ProjectOnPlane(Vector3.forward, a).normalized;
            var n = Vector3.Cross(t, a).normalized;
            if (n.x * sx > 0f) n = -n;
            int bh = BFi(side), bf = BLa(side);
            Vector3 H(float along, float thumb, float palm) => w + a * along + t * thumb + n * palm;
            var frame = Quaternion.LookRotation(a, n);

            Vector3 armStart = look == Persona.Sasha ? la + a * 0.02f : monster ? la - a * 0.01f : w - a * 0.075f;
            float r0 = monster ? 0.03f : 0.04f;
            var fore = s.Cone(armStart, w + a * 0.01f, r0, monster ? 0.022f : 0.027f, bf, MSkin, 0.02f);
            fore.weights = p => new[] { (bf, 1f - 0.6f * Mathf.Clamp01(Mathf.InverseLerp(-0.04f, 0.01f, Vector3.Dot(p - w, a)))), (bh, 0.6f * Mathf.Clamp01(Mathf.InverseLerp(-0.04f, 0.01f, Vector3.Dot(p - w, a)))) };
            if (look == Persona.Sasha)
            {
                var flex = s.Ellipsoid(Vector3.Lerp(la, w, 0.3f) + n * 0.006f, new Vector3(0.034f, 0.028f, 0.07f), bf, MSkin, 0.03f, Quaternion.LookRotation(a, n));
                flex.soft = 0.03f;
            }

            float scale = monster ? 1.05f : 1f;
            s.Box(H(0.052f * scale, 0f, 0.002f), new Vector3(0.04f, 0.0145f, 0.047f * scale), 0.013f, bh, MSkin, 0.012f, frame);
            s.Ellipsoid(H(0.038f, 0.022f, 0.009f), new Vector3(0.018f, 0.015f, 0.028f), bh, MSkin, 0.012f, frame);
            s.Ellipsoid(H(0.05f, -0.03f, 0.008f), new Vector3(0.013f, 0.012f, 0.03f), bh, MSkin, 0.012f, frame);

            float[] offs = { 0.027f, 0.009f, -0.009f, -0.026f };
            float[][] lens = monster
                ? new[] { new[] { 0.07f, 0.045f, 0.035f }, new[] { 0.075f, 0.05f, 0.038f }, new[] { 0.072f, 0.047f, 0.035f }, new[] { 0.06f, 0.04f, 0.03f } }
                : new[] { new[] { 0.042f, 0.025f, 0.02f }, new[] { 0.046f, 0.029f, 0.021f }, new[] { 0.043f, 0.027f, 0.02f }, new[] { 0.034f, 0.02f, 0.018f } };
            float[] curl = monster ? new[] { 25f, 30f, 30f } : new[] { 12f, 26f, 24f };
            for (int f = 0; f < 4; f++)
            {
                float rs = (f == 3 ? 0.86f : 1f) * (monster ? 0.8f : 1f);
                var p0 = H(0.094f * scale - Mathf.Abs(offs[f]) * 0.12f, offs[f], -0.001f);
                float angle = 0f;
                var dir = a;
                var cur = p0;
                float r = 0.0098f * rs;
                s.Ellipsoid(p0 - n * 0.004f, new Vector3(0.0085f, 0.008f, 0.009f) * rs, bh, MSkin, 0.01f, frame);
                for (int k = 0; k < 3; k++)
                {
                    angle += curl[k] + f * 2f;
                    dir = (a * Mathf.Cos(angle * Mathf.Deg2Rad) + n * Mathf.Sin(angle * Mathf.Deg2Rad) + t * offs[f] * 0.6f).normalized;
                    var next = cur + dir * lens[f][k];
                    float rn = r * 0.86f;
                    s.Cone(cur, next, r, rn, bh, MSkin, 0.004f);
                    if (k < 2) s.Ellipsoid(next, new Vector3(rn * 1.08f, rn * 1.04f, rn * 1.1f), bh, MSkin, 0.004f);
                    cur = next;
                    r = rn;
                }
                var tipFrame = Quaternion.LookRotation(dir, -n);
                var nail = s.Ellipsoid(cur - dir * 0.007f - n * r * 0.72f, new Vector3(r * 0.78f, 0.0018f, 0.0075f), bh, MNails, 0.002f, tipFrame);
                nail.bias = 0.0015f;
                if (monster)
                {
                    var claw = s.Cone(cur - dir * 0.004f - n * 0.002f, cur + dir * 0.026f + n * 0.008f, 0.0055f, 0.0008f, bh, MNails, 0.003f);
                    claw.bias = 0.003f;
                }
            }
            var t0 = H(0.022f, 0.03f, 0.012f);
            var d1 = (a * 0.62f + t * 0.55f + n * 0.5f).normalized;
            var t1 = t0 + d1 * (monster ? 0.055f : 0.042f);
            var d2 = (a * 0.8f + t * 0.25f + n * 0.55f).normalized;
            var t2 = t1 + d2 * (monster ? 0.045f : 0.033f);
            s.Cone(t0, t1, 0.0135f * (monster ? 0.8f : 1f), 0.011f * (monster ? 0.8f : 1f), bh, MSkin, 0.01f);
            s.Cone(t1, t2, 0.011f * (monster ? 0.8f : 1f), 0.0092f * (monster ? 0.8f : 1f), bh, MSkin, 0.004f);
            var tn = s.Ellipsoid(t2 - d2 * 0.007f - Vector3.Cross(d2, t).normalized * 0.0068f * Mathf.Sign(Vector3.Dot(Vector3.Cross(d2, t), -n)), new Vector3(0.0072f, 0.0018f, 0.008f), bh, MNails, 0.002f, Quaternion.LookRotation(d2, -n));
            tn.bias = 0.0015f;
            if (monster)
            {
                var claw = s.Cone(t2, t2 + d2 * 0.024f + n * 0.008f, 0.005f, 0.0008f, bh, MNails, 0.003f);
                claw.bias = 0.003f;
            }
        }

        static void DesignHead(Sculpt s, Vector3[] P, Persona look, HumanAsset asset)
        {
            Vector3 hp = P[BHead];
            Vector3 H(float x, float y, float z) => hp + new Vector3(x, y, z);
            bool monster = look == Persona.Monster;
            bool old = look == Persona.Arkady;
            const int bh = BHead;

            var neckBase = P[BNeck] + new Vector3(0f, -0.09f, -0.01f);
            var neck = s.Cone(neckBase, H(0f, 0.035f, -0.012f), monster ? 0.045f : 0.063f, monster ? 0.042f : 0.057f, BNeck, MSkin, 0.03f);
            neck.weights = p =>
            {
                float t = Mathf.InverseLerp(P[BNeck].y - 0.02f, hp.y + 0.02f, p.y);
                if (t < 0f) return new[] { (BTorso, 1f) };
                return new[] { (BNeck, 1f - Mathf.Clamp01(t) * 0.7f), (bh, Mathf.Clamp01(t) * 0.7f), (BTorso, Mathf.Clamp01(-t + 0.2f)) };
            };
            neck.soft = 0.05f;
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                var scm = s.Cone(H(sx * 0.05f, 0.045f, -0.02f), new Vector3(sx * 0.018f, P[BNeck].y - 0.005f, P[BNeck].z + (monster ? 0.035f : 0.048f)), monster ? 0.011f : 0.013f, 0.011f, BNeck, MSkin, 0.02f);
                scm.weights = Mix((BNeck, 0.7f), (bh, 0.3f));
            }
            s.Ellipsoid(H(0f, -0.048f, monster ? 0.04f : 0.05f), new Vector3(0.011f, 0.016f, 0.011f), BNeck, MSkin, 0.015f).weights = Mix((BNeck, 0.6f), (bh, 0.4f));

            if (!monster)
            {
                s.Ellipsoid(H(0f, 0.1f, -0.012f), new Vector3(0.073f, 0.097f, 0.097f), bh, MSkin, 0.02f);
                s.Ellipsoid(H(0f, 0.122f, 0.028f), new Vector3(0.066f, 0.062f, 0.07f), bh, MSkin, 0.025f);
                s.Ellipsoid(H(0f, 0.055f, 0.038f), new Vector3(0.06f, 0.055f, 0.062f), bh, MSkin, 0.025f);
                for (int i = 0; i < 2; i++)
                {
                    float sx = Sx(i);
                    s.Ellipsoid(H(sx * 0.04f, 0.048f, 0.058f), new Vector3(0.024f, 0.027f, 0.028f), bh, MSkin, 0.02f);
                    s.Ellipsoid(H(sx * 0.05f, 0.067f, 0.062f), new Vector3(0.018f, 0.012f, 0.02f), bh, MSkin, 0.015f);
                    s.Cone(H(sx * 0.058f, 0.025f, -0.005f), H(sx * 0.02f, -0.027f, 0.079f), 0.012f, 0.014f, bh, MSkin, 0.025f);
                    if (old) s.Ellipsoid(H(sx * 0.047f, 0.0f, 0.058f), new Vector3(0.02f, 0.022f, 0.02f), bh, MSkin, 0.02f);
                }
                s.Ellipsoid(H(0f, -0.024f, 0.082f), new Vector3(0.025f, 0.017f, 0.016f), bh, MSkin, 0.02f);
                s.Ellipsoid(H(0f, 0.0f, 0.035f), new Vector3(0.055f, 0.04f, 0.055f), bh, MSkin, 0.03f);
                s.Ellipsoid(H(0f, -0.02f, 0.04f), new Vector3(0.04f, 0.02f, 0.045f), bh, MSkin, 0.03f);
                s.Ellipsoid(H(0f, 0.012f, 0.085f), new Vector3(0.03f, 0.022f, 0.022f), bh, MSkin, 0.02f);

                for (int i = 0; i < 2; i++)
                {
                    float sx = Sx(i);
                    s.Cut(s.Ellipsoid(H(sx * 0.031f, 0.082f, 0.093f), new Vector3(0.019f, 0.013f, 0.016f), bh, -1, 0.01f));
                }
                for (int i = 0; i < 2; i++)
                {
                    float sx = Sx(i);
                    var e = H(sx * 0.031f, 0.08f, 0.079f);
                    asset.eyes.Add((e, 0.0122f));
                    var upper = s.Ellipsoid(e, Vector3.one * 0.0136f, bh, MSkin, 0.006f);
                    float ey = e.y;
                    upper.clip = p => (ey + (old ? 0.0038f : 0.0062f) + Mathf.Abs(p.x - e.x) * 0.12f) - p.y;
                    var lower = s.Ellipsoid(e, Vector3.one * 0.0132f, bh, MSkin, 0.006f);
                    lower.clip = p => p.y - (ey - 0.0058f);
                    s.Cone(H(sx * 0.012f, 0.1f, 0.093f), H(sx * 0.05f, 0.1f, 0.082f), 0.0095f, 0.0075f, bh, MSkin, 0.012f);
                    if (old)
                        s.Ellipsoid(H(sx * 0.031f, 0.063f, 0.088f), new Vector3(0.013f, 0.005f, 0.006f), bh, MSkin, 0.006f);
                    var brow1 = s.Ellipsoid(H(sx * 0.027f, 0.1035f, 0.099f), new Vector3(0.016f, 0.0036f, 0.004f), bh, MBrow, 0.003f, Quaternion.Euler(0f, sx * 22f, sx * 4f));
                    var brow2 = s.Ellipsoid(H(sx * 0.047f, 0.103f, 0.09f), new Vector3(0.011f, 0.003f, 0.0035f), bh, MBrow, 0.003f, Quaternion.Euler(0f, sx * 45f, -sx * 12f));
                    brow1.bias = brow2.bias = 0.0016f;
                    brow1.bump = brow2.bump = 0.0004f;
                    brow1.bumpFreq = brow2.bumpFreq = 500f;
                }

                s.Cone(H(0f, 0.083f, 0.093f), H(0f, 0.04f, 0.117f), 0.0065f, 0.0085f, bh, MSkin, 0.01f);
                s.Ellipsoid(H(0f, 0.033f, old ? 0.118f : 0.116f), new Vector3(0.011f, 0.0105f, 0.011f) * (old ? 1.12f : 1f), bh, MSkin, 0.008f);
                for (int i = 0; i < 2; i++)
                {
                    float sx = Sx(i);
                    s.Ellipsoid(H(sx * 0.0125f, 0.031f, 0.105f), new Vector3(0.0075f, 0.0066f, 0.008f), bh, MSkin, 0.008f);
                    s.Cut(s.Ellipsoid(H(sx * 0.0068f, 0.0262f, 0.111f), new Vector3(0.0036f, 0.0022f, 0.0046f), bh, -1, 0.002f));
                    if (old) s.Cut(s.Cone(H(sx * 0.02f, 0.03f, 0.105f), H(sx * 0.03f, 0.0f, 0.095f), 0.0016f, 0.0012f, bh, -1, 0.004f));
                }

                var upperLip = s.Ellipsoid(H(0f, 0.0085f, 0.1035f), new Vector3(0.023f, 0.0055f, 0.0075f) * (old ? 0.92f : 1f), bh, MLips, 0.004f);
                var lowerLip = s.Ellipsoid(H(0f, -0.004f, 0.1005f), new Vector3(0.02f, 0.0066f, 0.0078f) * (old ? 0.9f : 1f), bh, MLips, 0.004f);
                upperLip.bias = lowerLip.bias = 0.0008f;
                s.Cut(s.Ellipsoid(H(0f, 0.0025f, 0.109f), new Vector3(0.022f, 0.0008f, 0.008f), bh, MMouth, 0.0015f));
                s.Cut(s.Cone(H(0f, 0.026f, 0.111f), H(0f, 0.014f, 0.109f), 0.0018f, 0.0018f, bh, -1, 0.002f));
                s.Cut(s.Ellipsoid(H(0f, -0.0145f, 0.103f), new Vector3(0.016f, 0.002f, 0.006f), bh, -1, 0.004f));

                for (int i = 0; i < 2; i++)
                {
                    float sx = Sx(i);
                    var tilt = Quaternion.Euler(-12f, sx * 18f, 0f);
                    s.Ellipsoid(H(sx * 0.075f, 0.06f, -0.012f), new Vector3(0.011f, 0.031f, 0.019f), bh, MSkin, 0.008f, tilt);
                    s.Cut(s.Ellipsoid(H(sx * 0.0835f, 0.056f, -0.008f), new Vector3(0.0055f, 0.014f, 0.009f), bh, -1, 0.004f, tilt));
                    s.Cut(s.Ellipsoid(H(sx * 0.085f, 0.072f, -0.016f), new Vector3(0.0035f, 0.012f, 0.01f), bh, -1, 0.003f, tilt));
                    s.Ellipsoid(H(sx * 0.076f, 0.034f, -0.004f), new Vector3(0.006f, 0.009f, 0.007f) * (old ? 1.25f : 1f), bh, MSkin, 0.006f);
                }

                if (look == Persona.Sasha) HairSasha(s, H);
                else HairArkady(s, H);
            }
            else MonsterHead(s, H, asset);
        }

        static void HairCap(Sculpt s, Func<float, float, float, Vector3> H, float inflate, Func<Vector3, float> clip, Func<Vector3, float> displace)
        {
            var cranium = s.Ellipsoid(H(0f, 0.1f, -0.012f), new Vector3(0.073f, 0.097f, 0.097f) + Vector3.one * inflate, BHead, MHair, 0.02f);
            var front = s.Ellipsoid(H(0f, 0.122f, 0.028f), new Vector3(0.066f, 0.062f, 0.07f) + Vector3.one * inflate, BHead, MHair, 0.02f);
            foreach (var c in new[] { cranium, front })
            {
                c.clip = clip;
                c.displace = displace;
                c.bias = 0.003f;
            }
        }

        static void HairSasha(Sculpt s, Func<float, float, float, Vector3> H)
        {
            Vector3 hp = H(0f, 0f, 0f);
            HairCap(s, H, 0.0095f,
                p =>
                {
                    var q = p - hp;
                    float fringe = (Sculpt.Noise(new Vector3(q.x * 90f, 0f, 1.3f)) - 0.5f) * 0.014f;
                    return HairClip(q + new Vector3(0f, fringe, 0f), 0.122f, 0.08f, -0.95f);
                },
                p => -(Sculpt.Fbm((p - hp) * 36f) - 0.5f) * 0.008f);
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                var burn = s.Box(H(sx * 0.073f, 0.075f, 0.026f), new Vector3(0.006f, 0.02f, 0.009f), 0.005f, BHead, MHair, 0.008f);
                burn.bias = 0.002f;
            }
        }

        static void HairArkady(Sculpt s, Func<float, float, float, Vector3> H)
        {
            Vector3 hp = H(0f, 0f, 0f);
            HairCap(s, H, 0.006f,
                p =>
                {
                    var q = p - hp;
                    float temples = float.MinValue;
                    foreach (float sx in new[] { -1f, 1f })
                        temples = Mathf.Max(temples, 0.018f - (q - new Vector3(sx * 0.05f, 0.145f, 0.08f)).magnitude);
                    return Mathf.Max(HairClip(q, 0.14f, 0.075f, -1.05f), temples);
                },
                p =>
                {
                    var q = p - hp;
                    return -Mathf.Sin(q.x * 650f + Sculpt.Noise(q * 30f) * 4f) * 0.0007f - (Sculpt.Noise(q * 40f) - 0.5f) * 0.003f;
                });
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                var stache = s.Ellipsoid(H(sx * 0.0125f, 0.0195f, 0.111f), new Vector3(0.016f, 0.0052f, 0.008f), BHead, MHair, 0.003f, Quaternion.Euler(0f, 0f, -sx * 14f));
                stache.bias = 0.004f;
                stache.bump = 0.0007f;
                stache.bumpFreq = 450f;
            }
        }

        static float HairClip(Vector3 q, float frontY, float frontZ, float slope)
        {
            var n = new Vector3(0f, 1f, slope).normalized;
            float plane = -Vector3.Dot(q - new Vector3(0f, frontY, frontZ), n);
            float ears = float.MinValue;
            foreach (float sx in new[] { -1f, 1f })
                ears = Mathf.Max(ears, 0.026f - (q - new Vector3(sx * 0.079f, 0.058f, -0.01f)).magnitude);
            return Mathf.Max(plane, ears);
        }

        static void MonsterHead(Sculpt s, Func<float, float, float, Vector3> H, HumanAsset asset)
        {
            const int bh = BHead;
            Vector3 hp = H(0f, 0f, 0f);
            s.Ellipsoid(H(0f, 0.12f, -0.02f), new Vector3(0.07f, 0.118f, 0.1f), bh, MSkin, 0.02f);
            s.Ellipsoid(H(0f, 0.13f, 0.025f), new Vector3(0.062f, 0.075f, 0.068f), bh, MSkin, 0.025f);
            s.Ellipsoid(H(0f, 0.06f, 0.035f), new Vector3(0.056f, 0.06f, 0.06f), bh, MSkin, 0.025f);
            for (int i = 0; i < 2; i++)
            {
                float sx = Sx(i);
                s.Ellipsoid(H(sx * 0.05f, 0.072f, 0.06f), new Vector3(0.02f, 0.013f, 0.022f), bh, MSkin, 0.012f);
                s.Cone(H(sx * 0.055f, 0.03f, -0.005f), H(sx * 0.022f, -0.06f, 0.075f), 0.011f, 0.012f, bh, MSkin, 0.02f);
                s.Cut(s.Ellipsoid(H(sx * 0.05f, 0.035f, 0.06f), new Vector3(0.018f, 0.028f, 0.022f), bh, -1, 0.015f));
                s.Cut(s.Ellipsoid(H(sx * 0.032f, 0.083f, 0.09f), new Vector3(0.021f, 0.018f, 0.028f), bh, MSocket, 0.008f));
                var e = H(sx * 0.032f, 0.083f, 0.07f);
                asset.eyes.Add((e, 0.0085f));
                s.Cone(H(sx * 0.012f, 0.106f, 0.09f), H(sx * 0.055f, 0.103f, 0.077f), 0.0105f, 0.0075f, bh, MSkin, 0.02f);
                var ear = s.Ellipsoid(H(sx * 0.07f, 0.075f, -0.02f), new Vector3(0.008f, 0.038f, 0.016f), bh, MSkin, 0.008f, Quaternion.Euler(-25f, sx * 25f, 0f));
                ear.bump = 0.003f;
                ear.bumpFreq = 90f;
            }
            s.Ellipsoid(H(0f, -0.06f, 0.075f), new Vector3(0.022f, 0.016f, 0.016f), bh, MSkin, 0.02f);
            s.Ellipsoid(H(0f, -0.03f, 0.04f), new Vector3(0.048f, 0.045f, 0.05f), bh, MSkin, 0.03f);
            s.Ellipsoid(H(0f, 0.02f, 0.083f), new Vector3(0.03f, 0.03f, 0.022f), bh, MSkin, 0.02f);
            s.Cut(s.Ellipsoid(H(0f, 0.04f, 0.103f), new Vector3(0.011f, 0.016f, 0.016f), bh, MMouth, 0.004f));
            s.Cone(H(0f, 0.09f, 0.093f), H(0f, 0.06f, 0.1f), 0.006f, 0.007f, bh, MSkin, 0.01f);
            s.Cut(s.Ellipsoid(H(0f, -0.018f, 0.1f), new Vector3(0.027f, 0.032f, 0.035f), bh, MMouth, 0.006f));
            for (int k = 0; k < 9; k++)
            {
                float ang = (k - 4) * 0.33f;
                float x = Mathf.Sin(ang) * 0.025f, z = 0.083f + Mathf.Cos(ang) * 0.018f;
                float len = 0.012f + (k % 2) * 0.006f;
                var up = s.Cone(H(x, 0.006f, z - 0.006f), H(x * 0.95f, 0.006f - len, z - 0.005f), 0.003f, 0.0006f, bh, MTeeth, 0.002f);
                up.bias = 0.003f;
                var down = s.Cone(H(x * 0.9f, -0.044f, z - 0.01f), H(x * 0.88f, -0.044f + len * 0.9f, z - 0.009f), 0.0028f, 0.0006f, bh, MTeeth, 0.002f);
                down.bias = 0.003f;
            }
            var wisps = s.Ellipsoid(H(0f, 0.125f, -0.025f), new Vector3(0.074f, 0.12f, 0.103f), bh, MHair, 0.01f);
            wisps.clip = p =>
            {
                var q = p - hp;
                return Mathf.Max(HairClip(q, 0.16f, 0.05f, -1.1f), (Sculpt.Fbm(q * 35f) - 0.42f) * 0.05f);
            };
            wisps.displace = p => -(Sculpt.Fbm((p - hp) * 60f) - 0.5f) * 0.012f;
            wisps.bias = 0.002f;
        }

        public static void PreviewHumans()
        {
            string outDir = Environment.GetEnvironmentVariable("LO_PREVIEW") ?? "Builds/Preview";
            Directory.CreateDirectory(outDir);
            EnsureFolders();
            CreateMaterials();
            ResetHumanCaches();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.3f, 0.3f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.2f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.1f, 0.09f, 0.08f);

            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.6f;
            key.color = new Color(1f, 0.9f, 0.78f);
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.9f;
            rim.color = new Color(0.6f, 0.7f, 1f);
            rim.transform.rotation = Quaternion.Euler(20f, -30f, 0f);
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.intensity = 1.2f;
            lamp.range = 4f;
            lamp.color = new Color(1f, 0.75f, 0.5f);
            lamp.transform.position = new Vector3(1.2f, 2.3f, 1.6f);
            lamp.shadows = LightShadows.Soft;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 3f;
            floor.GetComponent<Renderer>().sharedMaterial = M("Ash");

            var entries = new[] { (Persona.Sasha, SashaModel, false, 1.75f), (Persona.Arkady, GuestModel, false, 1.72f), (Persona.Monster, MonsterModel, true, 2.25f) };
            var heads = new List<Transform>();
            for (int i = 0; i < entries.Length; i++)
            {
                var (look, model, monster, height) = entries[i];
                var root = new GameObject(look.ToString());
                root.transform.position = new Vector3((i - 1) * 0.95f, 0f, 0f);
                var m = BuildHuman(look, model, root.transform, height, monster);
                string clip = Environment.GetEnvironmentVariable("LO_CLIP") ?? "Idle";
                RigClip(model, clip, monster).SampleAnimation(m, float.Parse(Environment.GetEnvironmentVariable("LO_TIME") ?? "0.4", System.Globalization.CultureInfo.InvariantCulture));
                heads.Add(Bone(m, "Head"));
            }

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.065f, 0.06f);
            cam.nearClipPlane = 0.02f;
            var rt = new RenderTexture(1280, 1280, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;

            void Shot(string name, Vector3 pos, Vector3 target, float fov)
            {
                cam.transform.position = pos;
                cam.transform.LookAt(target);
                cam.fieldOfView = fov;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                RenderTexture.active = null;
            }

            Shot("all_front", new Vector3(0f, 1.15f, 4.2f), new Vector3(0f, 1.05f, 0f), 38f);
            Shot("all_back", new Vector3(0.6f, 1.3f, -3.8f), new Vector3(0f, 1.05f, 0f), 38f);
            for (int i = 0; i < entries.Length; i++)
            {
                var h = heads[i].position + new Vector3(0f, 0.08f, 0.02f);
                string n = entries[i].Item1.ToString();
                Shot(n + "_face", h + new Vector3(0.14f, 0.02f, 0.42f), h, 30f);
                Shot(n + "_side", h + new Vector3(0.5f, 0.0f, 0.05f), h, 30f);
                var r = heads[i].root.position;
                Shot(n + "_body", h + new Vector3(0.9f, -0.5f, 2.0f), new Vector3(h.x, h.y * 0.55f, h.z), 40f);
                var hand = Bone(heads[i].root.gameObject, "Fist.R").position;
                Shot(n + "_hand", hand + new Vector3(0.22f, 0.05f, 0.3f), hand + new Vector3(0f, -0.05f, 0f), 30f);
            }
            Debug.Log("HUMAN PREVIEW done");
        }
    }
}
