using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastOrder.EditorTools
{
    public static partial class LastOrderBuilder
    {
        const string PropsDir = Root + "/Art/PolyHaven";
        const string SurfacesDir = Root + "/Art/Textures";
        const string PropMaterialsDir = Gen + "/Materials/Props";
        const string SlabMeshesPath = Gen + "/Meshes/Slabs.asset";

        static readonly Dictionary<string, Mesh> slabMeshes = new Dictionary<string, Mesh>();
        static Mesh slabContainer;

        public enum Col { None, Box, Trigger }

        static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit");

        static void SetupPropMaterials()
        {
            Directory.CreateDirectory(PropMaterialsDir);
            AssetDatabase.Refresh();
            foreach (var dir in Directory.GetDirectories(PropsDir))
            {
                string id = Path.GetFileName(dir);
                string fbx = $"{PropsDir}/{id}/{id}.fbx";
                var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (importer == null) continue;

                var sets = TextureSets($"{PropsDir}/{id}/textures");
                var names = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().Select(m => m.name).Distinct().ToList();
                foreach (var pair in importer.GetExternalObjectMap())
                    if (pair.Key.type == typeof(Material) && !names.Contains(pair.Key.name)) names.Add(pair.Key.name);

                bool changed = false;
                foreach (string matName in names)
                {
                    string prefix = MatchTextureSet(matName, sets.Keys.ToList());
                    if (prefix == null)
                    {
                        Debug.LogWarning($"LAST ORDER ART: {id}: материал {matName} без текстур");
                        continue;
                    }
                    var mat = BuildPbrMaterial($"{PropMaterialsDir}/{Safe(matName)}.mat", sets[prefix], prefix);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }
        }

        static string Safe(string name) => string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

        static Dictionary<string, Dictionary<string, string>> TextureSets(string folder)
        {
            var sets = new Dictionary<string, Dictionary<string, string>>();
            if (!Directory.Exists(folder)) return sets;
            foreach (var file in Directory.GetFiles(folder))
            {
                if (file.EndsWith(".meta")) continue;
                string name = Path.GetFileNameWithoutExtension(file);
                foreach (var kind in new[] { "_albedo", "_normal", "_ms", "_occ", "_emissive" })
                {
                    if (!name.EndsWith(kind)) continue;
                    string prefix = name.Substring(0, name.Length - kind.Length);
                    if (!sets.TryGetValue(prefix, out var set)) sets[prefix] = set = new Dictionary<string, string>();
                    set[kind] = file.Replace('\\', '/');
                }
            }
            foreach (var key in sets.Keys.ToList())
                if (!sets[key].ContainsKey("_albedo")) sets.Remove(key);
            return sets;
        }

        static string MatchTextureSet(string matName, List<string> prefixes)
        {
            if (prefixes.Count == 0) return null;
            string m = matName.ToLowerInvariant();
            foreach (var p in prefixes) if (p.ToLowerInvariant() == m) return p;
            string best = null;
            int bestScore = 0;
            foreach (var p in prefixes)
            {
                string l = p.ToLowerInvariant();
                int score = 0;
                if (m.EndsWith(l) || l.EndsWith(m)) score = 1000 + l.Length;
                else if (m.Contains(l) || l.Contains(m)) score = 500 + l.Length;
                else
                {
                    string suffix = l.Contains('_') ? l.Substring(l.LastIndexOf('_') + 1) : l;
                    if (suffix.Length > 2 && m.Contains(suffix)) score = 200 + suffix.Length;
                }
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (best != null) return best;
            var plain = prefixes.Where(p => !p.ToLowerInvariant().Contains("glass")).OrderBy(p => p.Length).ToList();
            return plain.Count > 0 ? plain[0] : prefixes[0];
        }

        static Material BuildPbrMaterial(string path, Dictionary<string, string> set, string prefix)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(LitShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = LitShader;
            mat.shaderKeywords = Array.Empty<string>();
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(set["_albedo"]));
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.35f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);

            if (set.TryGetValue("_normal", out var normal))
            {
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (set.TryGetValue("_ms", out var ms))
            {
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ms));
                mat.SetFloat("_Smoothness", 0.85f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (set.TryGetValue("_occ", out var occ))
            {
                mat.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(occ));
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (set.TryGetValue("_emissive", out var emissive))
            {
                mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emissive));
                mat.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.6f) * 3f);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            string lower = prefix.ToLowerInvariant();
            bool glass = lower.Contains("glass") || lower.EndsWith("_flame");
            bool cutout = !glass && set["_albedo"].EndsWith(".png");
            SetOpaque(mat);
            if (glass) SetTransparent(mat, 0.28f);
            else if (cutout) SetCutout(mat, lower.Contains("leaves") || lower.Contains("label") || lower.Contains("paper"));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetOpaque(Material mat)
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = (int)RenderQueue.Geometry;
            mat.SetShaderPassEnabled("DepthOnly", true);
            mat.SetShaderPassEnabled("ShadowCaster", true);
            mat.enableInstancing = true;
        }

        static void SetCutout(Material mat, bool doubleSided)
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            if (doubleSided) mat.SetFloat("_Cull", (float)CullMode.Off);
        }

        static void SetTransparent(Material mat, float alpha)
        {
            var c = mat.GetColor("_BaseColor");
            c.a = alpha;
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);
        }

        static Material Surface(string name, string textureId, float tileMeters, Color tint, float smoothness = 0.8f, float bump = 1f)
        {
            var set = TextureSets($"{SurfacesDir}/{textureId}");
            if (!set.TryGetValue(textureId, out var maps)) throw new Exception("Нет текстуры " + textureId);
            var m = new Material(LitShader) { name = name };
            m.SetColor("_BaseColor", tint);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(maps["_albedo"]);
            m.SetTexture("_BaseMap", albedo);
            var scale = new Vector2(1f / tileMeters, 1f / tileMeters);
            m.SetTextureScale("_BaseMap", scale);
            m.mainTextureScale = scale;
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.3f);
            if (maps.TryGetValue("_normal", out var n))
            {
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(n));
                m.SetFloat("_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
            }
            if (maps.TryGetValue("_ms", out var ms))
            {
                m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ms));
                m.SetFloat("_Smoothness", smoothness);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (maps.TryGetValue("_occ", out var occ))
            {
                m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(occ));
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            SetOpaque(m);
            return SaveMaterial(m, name);
        }

        static Material Emissive(string name, Color color, float intensity)
        {
            var m = new Material(LitShader) { name = name };
            m.SetColor("_BaseColor", color * 0.6f);
            m.SetColor("_EmissionColor", color * intensity);
            m.EnableKeyword("_EMISSION");
            m.SetFloat("_Smoothness", 0.6f);
            SetOpaque(m);
            return SaveMaterial(m, name);
        }

        static void ResetSlabMeshes()
        {
            slabMeshes.Clear();
            Directory.CreateDirectory(Path.GetDirectoryName(SlabMeshesPath));
            AssetDatabase.DeleteAsset(SlabMeshesPath);
            slabContainer = new Mesh { name = "Slabs" };
            AssetDatabase.CreateAsset(slabContainer, SlabMeshesPath);
        }

        static Mesh SlabMesh(Vector3 size)
        {
            string key = $"{size.x:F3}_{size.y:F3}_{size.z:F3}";
            if (slabMeshes.TryGetValue(key, out var cached)) return cached;

            Vector3 h = size / 2f;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void Face(Vector3 normal, Vector3 right, Vector3 up, float w, float hgt)
            {
                int start = verts.Count;
                Vector3 center = Vector3.Scale(normal, h);
                Vector3 r = right * (w / 2f), u = up * (hgt / 2f);
                verts.Add(center - r - u); uvs.Add(new Vector2(0f, 0f));
                verts.Add(center + r - u); uvs.Add(new Vector2(w, 0f));
                verts.Add(center + r + u); uvs.Add(new Vector2(w, hgt));
                verts.Add(center - r + u); uvs.Add(new Vector2(0f, hgt));
                for (int i = 0; i < 4; i++) normals.Add(normal);
                tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            Face(Vector3.right, Vector3.back, Vector3.up, size.z, size.y);
            Face(Vector3.left, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.up, Vector3.right, Vector3.back, size.x, size.z);
            Face(Vector3.down, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.forward, Vector3.right, Vector3.up, size.x, size.y);
            Face(Vector3.back, Vector3.left, Vector3.up, size.x, size.y);

            var mesh = new Mesh { name = "Slab_" + key };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, slabContainer);
            slabMeshes[key] = mesh;
            return mesh;
        }

        static GameObject Slab(Transform parent, string name, Vector3 position, Vector3 size, string material,
            bool collider = true, float yaw = 0f, bool isStatic = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = SlabMesh(size);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = M(material);
            if (collider) go.AddComponent<BoxCollider>().size = size;
            if (isStatic) MarkStatic(go);
            return go;
        }

        static void MarkStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                    StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.NavigationStatic);
        }

        static GameObject PropAsset(string id)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsDir}/{id}/{id}.fbx");
            if (asset == null) throw new Exception("Нет модели " + id);
            return asset;
        }

        static GameObject Prop(string id, Transform parent, Vector3 position, float yaw = 0f, float scale = 1f,
            Col collider = Col.Box, bool isStatic = true, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(PropAsset(id), parent);
            go.name = name ?? id;
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation;
            go.transform.localScale *= scale;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
            if (collider != Col.None)
            {
                var b = LocalBounds(go);
                var box = go.AddComponent<BoxCollider>();
                box.center = b.center;
                box.size = b.size;
                box.isTrigger = collider == Col.Trigger;
            }
            if (isStatic) MarkStatic(go);
            return go;
        }

        static Bounds LocalBounds(GameObject root)
        {
            var inv = root.transform.worldToLocalMatrix;
            bool any = false;
            var result = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = inv * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                    else result.Encapsulate(p);
                }
            }
            return result;
        }

        public static void ProbeModels()
        {
            SetupPropMaterials();
            AssetDatabase.SaveAssets();
            foreach (var dir in Directory.GetDirectories(PropsDir).OrderBy(d => d))
            {
                string id = Path.GetFileName(dir);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsDir}/{id}/{id}.fbx");
                if (asset == null) { Debug.Log($"PROBE {id} MISSING"); continue; }
                var go = Object.Instantiate(asset);
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log($"PROBE {id} world size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) min=({b.min.x:F2},{b.min.y:F2},{b.min.z:F2}) max=({b.max.x:F2},{b.max.y:F2},{b.max.z:F2})");
                b = LocalBounds(go);
                int tris = go.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).Sum(f => f.sharedMesh.triangles.Length / 3);
                var mats = string.Join(",", go.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct());
                Debug.Log($"PROBE {id} size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) center=({b.center.x:F2},{b.center.y:F2},{b.center.z:F2}) rot={go.transform.rotation.eulerAngles} scale={go.transform.localScale.x:F3} tris={tris} mats={mats}");
                Object.DestroyImmediate(go);
            }
            foreach (var path in new[] { "Assets/_Project/Models/Quaternius/Casual_Male.fbx", "Assets/_Project/Models/Quaternius/Zombie_Male.fbx", "Assets/_Project/Models/Quaternius/OldClassy_Male.fbx" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) continue;
                var go = Object.Instantiate(asset);
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                    Debug.Log($"PROBE CHAR {Path.GetFileName(path)} smr={smr.name} bounds={smr.bounds.size} mats={string.Join(",", smr.sharedMaterials.Select(m => m != null ? m.name : "null"))}");
                foreach (var t in go.GetComponentsInChildren<Transform>()) if (t.name.Contains("Fist") || t.name == "Head" || t.name == "Hips") Debug.Log($"PROBE CHAR bone {t.name} pos={t.position} scale={go.transform.localScale}");
                Object.DestroyImmediate(go);
            }
        }
    }
}
