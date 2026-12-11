using System.Linq;
using LastOrder.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastOrder.Tests
{
    public class SculptTests
    {
        [Test]
        public void SmoothMinIsBelowBothInputs()
        {
            Assert.LessOrEqual(Sculpt.SMin(0.1f, 0.12f, 0.05f), 0.1f);
            Assert.AreEqual(0.1f, Sculpt.SMin(0.1f, 0.5f, 0.05f), 1e-5f);
            Assert.GreaterOrEqual(Sculpt.SMax(0.1f, 0.12f, 0.05f), 0.12f);
        }

        [Test]
        public void NoiseIsDeterministicAndBounded()
        {
            var p = new Vector3(1.3f, -2.7f, 0.4f);
            Assert.AreEqual(Sculpt.Noise(p), Sculpt.Noise(p));
            for (int i = 0; i < 200; i++)
                Assert.That(Sculpt.Noise(new Vector3(i * 0.37f, i * 0.11f, -i * 0.23f)), Is.InRange(0f, 1f));
        }

        [Test]
        public void SphereSdfHasCorrectSign()
        {
            var s = new Sculpt();
            s.Ellipsoid(Vector3.zero, Vector3.one * 0.1f, 0, 0);
            s.Prepare();
            Assert.Less(s.Eval(Vector3.zero), 0f);
            Assert.Greater(s.Eval(Vector3.one * 0.2f), 0f);
            Assert.AreEqual(0f, s.Eval(new Vector3(0.1f, 0f, 0f)), 0.002f);
        }

        [Test]
        public void CutRemovesMaterial()
        {
            var s = new Sculpt();
            s.Ellipsoid(Vector3.zero, Vector3.one * 0.1f, 0, 0);
            s.Cut(s.Ellipsoid(new Vector3(0.1f, 0f, 0f), Vector3.one * 0.05f, 0, -1, 0.004f));
            s.Prepare();
            Assert.Greater(s.Eval(new Vector3(0.09f, 0f, 0f)), 0f);
            Assert.Less(s.Eval(new Vector3(-0.09f, 0f, 0f)), 0f);
        }

        [Test]
        public void PolygonizedSphereIsWatertightAndOnSurface()
        {
            var s = new Sculpt();
            s.Ellipsoid(Vector3.zero, Vector3.one * 0.1f, 0, 0);
            var mesh = new SculptMesh();
            s.Polygonize(new Bounds(Vector3.zero, Vector3.one * 0.26f), 0.01f, mesh);
            Assert.Greater(mesh.triangles.Count, 300);
            Assert.AreEqual(0, mesh.triangles.Count % 3);
            foreach (var p in mesh.positions) Assert.AreEqual(0.1f, p.magnitude, 0.003f);

            var edges = new System.Collections.Generic.Dictionary<(int, int), int>();
            for (int i = 0; i < mesh.triangles.Count; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = mesh.triangles[i + e], b = mesh.triangles[i + (e + 1) % 3];
                var key = a < b ? (a, b) : (b, a);
                edges[key] = edges.TryGetValue(key, out int c) ? c + 1 : 1;
            }
            Assert.IsTrue(edges.Values.All(c => c == 2), "у сферы есть дыры");

            int outward = 0;
            for (int i = 0; i < mesh.triangles.Count; i += 3)
            {
                Vector3 a = mesh.positions[mesh.triangles[i]], b = mesh.positions[mesh.triangles[i + 1]], c = mesh.positions[mesh.triangles[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) > 0f) outward++;
            }
            Assert.That(outward, Is.EqualTo(mesh.triangles.Count / 3).Or.EqualTo(0), "треугольники смотрят в разные стороны");
        }
    }

    public class GeneratedContentTests
    {
        const string Prefabs = "Assets/_Project/Generated/Prefabs/";

        static GameObject Prefab(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + name + ".prefab");
            if (go == null) Assert.Ignore("Сначала собери проект: нет " + name);
            return go;
        }

        [TestCase("Actor_Sasha", 2)]
        [TestCase("Actor_Arkady", 2)]
        [TestCase("RegularGuest", 2)]
        [TestCase("Player", 2)]
        public void HumansHaveBlinkingEyes(string name, int lids)
        {
            var face = Prefab(name).GetComponentInChildren<FaceRig>(true);
            Assert.IsNotNull(face, name + " без FaceRig");
            Assert.AreEqual(2, face.EyeCount);
            Assert.AreEqual(lids, face.LidCount);
            var so = new SerializedObject(face);
            Assert.IsFalse(so.FindProperty("blind").boolValue);
            Assert.IsNotNull(so.FindProperty("head").objectReferenceValue);
        }

        [Test]
        public void MonsterIsBlindAndFullyWired()
        {
            var monster = Prefab("Monster");
            var face = monster.GetComponentInChildren<FaceRig>(true);
            Assert.IsNotNull(face);
            Assert.AreEqual(0, face.LidCount);
            Assert.IsTrue(new SerializedObject(face).FindProperty("blind").boolValue);

            var mutation = monster.GetComponent<MonsterMutation>();
            Assert.IsNotNull(mutation);
            var so = new SerializedObject(mutation);
            foreach (var field in new[] { "ai", "animator", "head", "neck", "torso", "abdomen" })
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, "MonsterMutation." + field);
            foreach (var field in new[] { "upperArms", "lowerArms", "fists" })
            {
                var arr = so.FindProperty(field);
                Assert.AreEqual(2, arr.arraySize, field);
                for (int i = 0; i < 2; i++) Assert.IsNotNull(arr.GetArrayElementAtIndex(i).objectReferenceValue, field);
            }
        }

        [Test]
        public void MonsterBonesAreNotStretched()
        {
            foreach (var t in Prefab("Monster").GetComponentsInChildren<Transform>(true))
                if (t.name == "Neck" || t.name.StartsWith("UpperArm") || t.name.StartsWith("LowerArm"))
                    Assert.Less((t.localScale - Vector3.one).magnitude, 1e-3f, t.name + " растянута: " + t.localScale.ToString("F3"));
        }

        [TestCase("Human_Sasha")]
        [TestCase("Human_Arkady")]
        [TestCase("Human_Monster")]
        public void HumanMeshesAreSkinnedAndWithinBudget(string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Generated/Meshes/" + name + ".asset");
            if (mesh == null) Assert.Ignore("Сначала собери проект");
            Assert.Less(mesh.triangles.Length / 3, 260000);
            Assert.AreEqual(19, mesh.bindposes.Length);
            Assert.AreEqual(mesh.vertexCount, mesh.boneWeights.Length);
            Assert.AreEqual(mesh.vertexCount, mesh.colors.Length);
        }

        [Test]
        public void CafeHasSafeWithKeyInside()
        {
            var scene = EditorBuildSettings.scenes.FirstOrDefault(s => s.path.EndsWith("Scene_Cafe.unity"));
            if (scene == null) Assert.Ignore("Сначала собери проект");
            string text = System.IO.File.ReadAllText(scene.path);
            StringAssert.Contains("code: 2340", text);
            StringAssert.Contains("m_Name: BasementKey_cafe_key", text);
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(text, "m_Name: BasementKey_cafe_key").Count);
        }

        [Test]
        public void ChaseMusicIsAvailable()
        {
            var clip = Resources.Load<AudioClip>("Ambient/Chase");
            Assert.IsNotNull(clip);
            Assert.AreEqual(9.6f, clip.length, 0.05f);
        }

        [Test]
        public void MainMenuHasContinueAndQuality()
        {
            var scene = EditorBuildSettings.scenes.FirstOrDefault(s => s.path.EndsWith("Scene_MainMenu.unity"));
            if (scene == null) Assert.Ignore("Сначала собери проект");
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.path.EndsWith("Scene_Cafe.unity")));
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.path.EndsWith("Scene_Basement.unity")));
            string text = System.IO.File.ReadAllText(scene.path);
            StringAssert.Contains("continueButton", text);
            StringAssert.Contains("qualityValue", text);
        }
    }
}
