using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        const string BlenderRigDir = "Tools/blender/rigs";
        const string BlenderOutDir = "Tools/blender/out";

        static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        [MenuItem("Last Order/Экспорт скелетов для Blender")]
        public static void ExportRigs()
        {
            Directory.CreateDirectory(BlenderRigDir);
            foreach (var (look, model, monster) in new[]
                     {
                         (Persona.Sasha, SashaModel, false),
                         (Persona.Arkady, GuestModel, false),
                         (Persona.Monster, MonsterModel, true),
                     })
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                ApplyProfile(go, monster);
                PoseBind(go);
                var sb = new StringBuilder();
                sb.Append("{\n  \"persona\": \"").Append(look).Append("\",\n  \"monster\": ").Append(monster ? "true" : "false").Append(",\n  \"bones\": [\n");
                for (int i = 0; i < RigBones.Length; i++)
                {
                    var t = Bone(go, RigBones[i]);
                    var p = t.position;
                    string parent = t.parent != null && RigBones.Contains(t.parent.name) ? t.parent.name : "";
                    sb.Append("    {\"name\": \"").Append(RigBones[i]).Append("\", \"parent\": \"").Append(parent)
                      .Append("\", \"pos\": [").Append(F(p.x)).Append(", ").Append(F(p.y)).Append(", ").Append(F(p.z)).Append("]}")
                      .Append(i < RigBones.Length - 1 ? ",\n" : "\n");
                }
                sb.Append("  ]\n}\n");
                File.WriteAllText($"{BlenderRigDir}/rig_{look}.json", sb.ToString());
                Object.DestroyImmediate(go);
                Debug.Log($"RIG EXPORT {look}");
            }
        }

        static string BlenderHumanPath(Persona look) => $"{BlenderOutDir}/Human_{look}.bin.gz";

        static HumanAsset LoadBlenderHuman(Persona look)
        {
            string path = BlenderHumanPath(look);
            if (!File.Exists(path)) return null;
            byte[] raw;
            using (var file = File.OpenRead(path))
            using (var gz = new GZipStream(file, CompressionMode.Decompress))
            using (var mem = new MemoryStream())
            {
                gz.CopyTo(mem);
                raw = mem.ToArray();
            }
            using (var r = new BinaryReader(new MemoryStream(raw)))
            {
                if (new string(r.ReadChars(4)) != "LOH2") throw new InvalidDataException($"{path}: неизвестный формат");
                int n = r.ReadInt32(), triCount = r.ReadInt32(), shapeCount = r.ReadInt32();
                Vector3[] Read3()
                {
                    var a = new Vector3[n];
                    for (int i = 0; i < n; i++) a[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    return a;
                }
                var positions = Read3();
                var normals = Read3();
                var colors = new Color[n];
                for (int i = 0; i < n; i++) colors[i] = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var info = new Vector2[n];
                for (int i = 0; i < n; i++) info[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                var idx = new int[n * 4];
                for (int i = 0; i < idx.Length; i++) idx[i] = r.ReadInt32();
                var wts = new float[n * 4];
                for (int i = 0; i < wts.Length; i++) wts[i] = r.ReadSingle();
                var tris = new int[triCount * 3];
                for (int i = 0; i < tris.Length; i++) tris[i] = r.ReadInt32();

                var mesh = new Mesh { name = "Human_" + look, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetUVs(0, positions.Select(p => new Vector4(p.x, p.y, p.z, 0f)).ToList());
                mesh.SetUVs(1, info);
                mesh.SetTriangles(tris, 0);
                var bw = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                    bw[i] = new BoneWeight
                    {
                        boneIndex0 = idx[i * 4], weight0 = wts[i * 4],
                        boneIndex1 = idx[i * 4 + 1], weight1 = wts[i * 4 + 1],
                        boneIndex2 = idx[i * 4 + 2], weight2 = wts[i * 4 + 2],
                        boneIndex3 = idx[i * 4 + 3], weight3 = wts[i * 4 + 3],
                    };
                mesh.boneWeights = bw;
                for (int s = 0; s < shapeCount; s++)
                {
                    string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                    var delta = Read3();
                    var deltaNormals = Read3();
                    mesh.AddBlendShapeFrame(name, 100f, delta, deltaNormals, null);
                }
                var asset = new HumanAsset { mesh = mesh };
                int eyes = r.ReadInt32();
                for (int i = 0; i < eyes; i++)
                    asset.eyes.Add((new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle()));
                asset.sole = r.ReadSingle();
                asset.top = r.ReadSingle();
                asset.ankle = r.ReadSingle();
                mesh.RecalculateBounds();
                Debug.Log($"HUMAN {look} из Blender: verts={n} tris={triCount} shapes={shapeCount} sole={asset.sole:F3} top={asset.top:F3}");
                return asset;
            }
        }
    }
}
