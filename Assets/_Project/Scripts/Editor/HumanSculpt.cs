using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LastOrder.EditorTools
{
    public enum SdfShape { Cone, Ellipsoid, Box }

    public class Prim
    {
        public SdfShape shape;
        public bool subtract;
        public Vector3 a, b;
        public float ra, rb;
        public Vector3 c, r;
        public Quaternion rot = Quaternion.identity;
        public float round;
        public float k = 0.012f;
        public int bone;
        public int mat;
        public float bias;
        public float bump;
        public float bumpFreq = 40f;
        public Func<Vector3, float> displace;
        public Func<Vector3, float> clip;
        public Func<Vector3, (int bone, float w)[]> weights;
        public float soft = 0.018f;
        public float shell;
        public bool noWeight;

        internal Vector3 center;
        internal float radius;
        internal Quaternion inv;
        internal Vector3 ba;
        internal float l2, rr, a2, il2;

        internal void Prepare()
        {
            inv = Quaternion.Inverse(rot);
            float extra = bump + 0.01f + (displace != null ? 0.02f : 0f);
            switch (shape)
            {
                case SdfShape.Cone:
                    center = (a + b) * 0.5f;
                    radius = (b - a).magnitude * 0.5f + Mathf.Max(ra, rb) + extra;
                    ba = b - a;
                    l2 = Vector3.Dot(ba, ba);
                    rr = ra - rb;
                    a2 = l2 - rr * rr;
                    il2 = 1f / Mathf.Max(l2, 1e-9f);
                    break;
                case SdfShape.Ellipsoid:
                    center = c;
                    radius = Mathf.Max(r.x, Mathf.Max(r.y, r.z)) + extra;
                    break;
                default:
                    center = c;
                    radius = r.magnitude + extra;
                    break;
            }
        }

        public float Dist(Vector3 p)
        {
            float d;
            switch (shape)
            {
                case SdfShape.Cone: d = RoundCone(p); break;
                case SdfShape.Ellipsoid: d = Ellipsoid(inv * (p - c)); break;
                default: d = RoundBox(inv * (p - c)); break;
            }
            if (bump > 0f) d += (Sculpt.Noise(p * bumpFreq) - 0.5f) * 2f * bump;
            if (displace != null) d += displace(p);
            if (shell > 0f) d = Mathf.Abs(d) - shell;
            if (clip != null) d = Sculpt.SMax(d, clip(p), 0.004f);
            return d;
        }

        float RoundCone(Vector3 p)
        {
            if (l2 < 1e-9f) return (p - a).magnitude - ra;
            Vector3 pa = p - a;
            float y = Vector3.Dot(pa, ba);
            float z = y - l2;
            Vector3 w = pa * l2 - ba * y;
            float x2 = Vector3.Dot(w, w);
            float y2 = y * y * l2;
            float z2 = z * z * l2;
            float kk = Mathf.Sign(rr) * rr * rr * x2;
            if (Mathf.Sign(z) * a2 * z2 > kk) return Mathf.Sqrt(x2 + z2) * il2 - rb;
            if (Mathf.Sign(y) * a2 * y2 < kk) return Mathf.Sqrt(x2 + y2) * il2 - ra;
            return (Mathf.Sqrt(x2 * a2 * il2) + y * rr) * il2 - ra;
        }

        float Ellipsoid(Vector3 p)
        {
            float k0 = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z).magnitude;
            float k1 = new Vector3(p.x / (r.x * r.x), p.y / (r.y * r.y), p.z / (r.z * r.z)).magnitude;
            if (k1 < 1e-9f) return -Mathf.Min(r.x, Mathf.Min(r.y, r.z));
            return k0 * (k0 - 1f) / k1;
        }

        float RoundBox(Vector3 p)
        {
            Vector3 q = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - r + Vector3.one * round;
            Vector3 m = Vector3.Max(q, Vector3.zero);
            return m.magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - round;
        }
    }

    public class SculptMesh
    {
        public readonly List<Vector3> positions = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<List<(int mat, float w)>> mats = new List<List<(int mat, float w)>>();
        public readonly List<float> ao = new List<float>();
        public readonly List<BoneWeight> weights = new List<BoneWeight>();
        public readonly List<int> triangles = new List<int>();
    }

    public class Sculpt
    {
        public readonly List<Prim> prims = new List<Prim>();

        public Prim Add(Prim p) { prims.Add(p); return p; }

        public Prim Cone(Vector3 a, Vector3 b, float ra, float rb, int bone, int mat, float k = 0.012f) =>
            Add(new Prim { shape = SdfShape.Cone, a = a, b = b, ra = ra, rb = rb, bone = bone, mat = mat, k = k });

        public Prim Ellipsoid(Vector3 c, Vector3 r, int bone, int mat, float k = 0.012f, Quaternion? rot = null) =>
            Add(new Prim { shape = SdfShape.Ellipsoid, c = c, r = r, bone = bone, mat = mat, k = k, rot = rot ?? Quaternion.identity });

        public Prim Box(Vector3 c, Vector3 halfSize, float round, int bone, int mat, float k = 0.012f, Quaternion? rot = null) =>
            Add(new Prim { shape = SdfShape.Box, c = c, r = halfSize, round = round, bone = bone, mat = mat, k = k, rot = rot ?? Quaternion.identity });

        public Prim Cut(Prim p) { p.subtract = true; return p; }

        public static float SMin(float a, float b, float k)
        {
            if (k <= 0f) return Mathf.Min(a, b);
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        public static float SMax(float a, float b, float k) => -SMin(-a, -b, k);

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }

        public static float Noise(Vector3 p)
        {
            int ix = Mathf.FloorToInt(p.x), iy = Mathf.FloorToInt(p.y), iz = Mathf.FloorToInt(p.z);
            float fx = p.x - ix, fy = p.y - iy, fz = p.z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Hash(ix, iy, iz), Hash(ix + 1, iy, iz), fx);
            float b = Mathf.Lerp(Hash(ix, iy + 1, iz), Hash(ix + 1, iy + 1, iz), fx);
            float c = Mathf.Lerp(Hash(ix, iy, iz + 1), Hash(ix + 1, iy, iz + 1), fx);
            float d = Mathf.Lerp(Hash(ix, iy + 1, iz + 1), Hash(ix + 1, iy + 1, iz + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
        }

        public static float Fbm(Vector3 p) => Noise(p) * 0.6f + Noise(p * 2.13f + Vector3.one * 7.1f) * 0.3f + Noise(p * 4.37f + Vector3.one * 3.3f) * 0.1f;

        public void Prepare()
        {
            foreach (var p in prims) p.Prepare();
        }

        public float Eval(Vector3 p)
        {
            float d = 1e3f;
            var list = prims;
            for (int i = 0; i < list.Count; i++)
            {
                var pr = list[i];
                float lb = (p - pr.center).magnitude - pr.radius;
                if (!pr.subtract)
                {
                    if (lb > d + pr.k) continue;
                    d = SMin(d, pr.Dist(p), pr.k);
                }
                else
                {
                    if (lb > -d + pr.k) continue;
                    d = SMax(d, -pr.Dist(p), pr.k);
                }
            }
            return d;
        }

        public List<(int mat, float w)> Materials(Vector3 p, float tau)
        {
            var scores = new List<(int mat, float s)>();
            var cuts = new List<(int mat, float d)>();
            float best = 1e3f;
            foreach (var pr in prims)
            {
                float di = pr.Dist(p);
                if (!pr.subtract)
                {
                    float sc = di - pr.bias;
                    scores.Add((pr.mat, sc));
                    best = Mathf.Min(best, sc);
                }
                else if (pr.mat >= 0 && Mathf.Abs(di) < tau * 3f)
                {
                    cuts.Add((pr.mat, di));
                }
            }
            var result = new List<(int mat, float w)>();
            void Put(int mat, float w)
            {
                for (int i = 0; i < result.Count; i++)
                    if (result[i].mat == mat) { result[i] = (mat, result[i].w + w); return; }
                result.Add((mat, w));
            }
            foreach (var (mat, sc) in scores)
            {
                float w = Mathf.Exp(-(sc - best) / tau);
                if (w > 1e-3f) Put(mat, w);
            }
            float total = result.Sum(x => x.w);
            foreach (var (mat, d) in cuts)
                Put(mat, total * 2f * Mathf.Exp(-Mathf.Abs(d) / (tau * 1.6f)));
            total = result.Sum(x => x.w);
            for (int i = 0; i < result.Count; i++) result[i] = (result[i].mat, result[i].w / total);
            return result;
        }

        public Vector3 Gradient(Vector3 p, float e)
        {
            float x = Eval(p + new Vector3(e, 0, 0)) - Eval(p - new Vector3(e, 0, 0));
            float y = Eval(p + new Vector3(0, e, 0)) - Eval(p - new Vector3(0, e, 0));
            float z = Eval(p + new Vector3(0, 0, e)) - Eval(p - new Vector3(0, 0, e));
            var g = new Vector3(x, y, z);
            return g.sqrMagnitude > 1e-12f ? g.normalized : Vector3.up;
        }

        public BoneWeight Weights(Vector3 p)
        {
            var acc = new Dictionary<int, float>();
            float dmin = 1e3f;
            var ds = new float[prims.Count];
            for (int i = 0; i < prims.Count; i++)
            {
                var pr = prims[i];
                if (pr.subtract || pr.noWeight) { ds[i] = 1e3f; continue; }
                ds[i] = pr.Dist(p);
                dmin = Mathf.Min(dmin, ds[i]);
            }
            for (int i = 0; i < prims.Count; i++)
            {
                var pr = prims[i];
                if (ds[i] >= 1e3f) continue;
                float w = Mathf.Exp(-Mathf.Max(ds[i] - dmin, 0f) / pr.soft);
                if (w < 1e-4f) continue;
                if (pr.weights != null)
                    foreach (var (bone, bw) in pr.weights(p)) Accumulate(acc, bone, w * bw);
                else Accumulate(acc, pr.bone, w);
            }
            var sorted = new List<KeyValuePair<int, float>>(acc);
            sorted.Sort((x, y) => y.Value.CompareTo(x.Value));
            var result = new BoneWeight();
            float total = 0f;
            for (int i = 0; i < Mathf.Min(4, sorted.Count); i++) total += sorted[i].Value;
            if (sorted.Count == 0 || total <= 0f) { result.boneIndex0 = 0; result.weight0 = 1f; return result; }
            for (int i = 0; i < Mathf.Min(4, sorted.Count); i++)
            {
                float w = sorted[i].Value / total;
                switch (i)
                {
                    case 0: result.boneIndex0 = sorted[i].Key; result.weight0 = w; break;
                    case 1: result.boneIndex1 = sorted[i].Key; result.weight1 = w; break;
                    case 2: result.boneIndex2 = sorted[i].Key; result.weight2 = w; break;
                    case 3: result.boneIndex3 = sorted[i].Key; result.weight3 = w; break;
                }
            }
            return result;
        }

        static void Accumulate(Dictionary<int, float> acc, int bone, float w)
        {
            acc.TryGetValue(bone, out float v);
            acc[bone] = v + w;
        }

        public float Occlusion(Vector3 p, Vector3 n)
        {
            float occ = 0f, scale = 1f;
            for (int i = 1; i <= 5; i++)
            {
                float h = 0.006f * i * i;
                float d = Eval(p + n * h);
                occ += (h - Mathf.Max(d, 0f)) * scale;
                scale *= 0.6f;
            }
            return Mathf.Clamp01(1f - occ * 9f);
        }

        public void Polygonize(Bounds box, float cell, SculptMesh output)
        {
            Prepare();
            const int B = 4;
            Vector3 min = box.min;
            int nx = Mathf.CeilToInt(box.size.x / cell) + 1;
            int ny = Mathf.CeilToInt(box.size.y / cell) + 1;
            int nz = Mathf.CeilToInt(box.size.z / cell) + 1;
            int cx = (nx - 1) / B + 2, cy = (ny - 1) / B + 2, cz = (nz - 1) / B + 2;
            var coarse = new float[cx * cy * cz];
            for (int k = 0; k < cz; k++)
            for (int j = 0; j < cy; j++)
            for (int i = 0; i < cx; i++)
                coarse[i + cx * (j + cy * k)] = Eval(min + new Vector3(i, j, k) * cell * B);

            float diag = cell * B * 1.7320508f * 1.25f;
            var skip = new bool[(cx - 1) * (cy - 1) * (cz - 1)];
            var skipSign = new float[skip.Length];
            for (int k = 0; k < cz - 1; k++)
            for (int j = 0; j < cy - 1; j++)
            for (int i = 0; i < cx - 1; i++)
            {
                float best = 0f;
                for (int c = 0; c < 8; c++)
                {
                    float v = coarse[(i + (c & 1)) + cx * ((j + ((c >> 1) & 1)) + cy * (k + ((c >> 2) & 1)))];
                    if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
                }
                int idx = i + (cx - 1) * (j + (cy - 1) * k);
                skip[idx] = Mathf.Abs(best) > diag;
                skipSign[idx] = Mathf.Sign(best) * cell * 2f;
            }

            var v3 = new float[nx * ny * nz];
            for (int k = 0; k < nz; k++)
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int bi = Mathf.Min(i / B, cx - 2), bj = Mathf.Min(j / B, cy - 2), bk = Mathf.Min(k / B, cz - 2);
                bool canSkip = true;
                float sign = 0f;
                for (int dz = (k % B == 0 && bk > 0) ? -1 : 0; dz <= 0 && canSkip; dz++)
                for (int dy = (j % B == 0 && bj > 0) ? -1 : 0; dy <= 0 && canSkip; dy++)
                for (int dx = (i % B == 0 && bi > 0) ? -1 : 0; dx <= 0 && canSkip; dx++)
                {
                    int idx = (bi + dx) + (cx - 1) * ((bj + dy) + (cy - 1) * (bk + dz));
                    if (!skip[idx]) canSkip = false;
                    else sign = skipSign[idx];
                }
                v3[i + nx * (j + ny * k)] = canSkip ? sign : Eval(min + new Vector3(i, j, k) * cell);
            }

            var cellVertex = new int[nx * ny * nz];
            for (int i = 0; i < cellVertex.Length; i++) cellVertex[i] = -1;
            int start = output.positions.Count;
            var local = new List<Vector3>();
            var vals = new float[8];
            for (int k = 0; k < nz - 1; k++)
            for (int j = 0; j < ny - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int mask = 0;
                for (int c = 0; c < 8; c++)
                {
                    float v = v3[(i + (c & 1)) + nx * ((j + ((c >> 1) & 1)) + ny * (k + ((c >> 2) & 1)))];
                    vals[c] = v;
                    if (v < 0f) mask |= 1 << c;
                }
                if (mask == 0 || mask == 255) continue;
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int e = 0; e < 12; e++)
                {
                    int c0 = EdgeA[e], c1 = EdgeB[e];
                    if (((mask >> c0) & 1) == ((mask >> c1) & 1)) continue;
                    float t = vals[c0] / (vals[c0] - vals[c1]);
                    Vector3 p0 = new Vector3(c0 & 1, (c0 >> 1) & 1, (c0 >> 2) & 1);
                    Vector3 p1 = new Vector3(c1 & 1, (c1 >> 1) & 1, (c1 >> 2) & 1);
                    sum += Vector3.Lerp(p0, p1, t);
                    count++;
                }
                Vector3 pos = min + (new Vector3(i, j, k) + sum / count) * cell;
                cellVertex[i + nx * (j + ny * k)] = start + local.Count;
                local.Add(pos);
            }

            for (int n = 0; n < local.Count; n++)
            {
                Vector3 p = local[n], origin = p;
                for (int it = 0; it < 3; it++)
                {
                    float d = Eval(p);
                    p -= Gradient(p, cell * 0.25f) * d;
                }
                if ((p - origin).magnitude > cell * 1.5f) p = origin;
                local[n] = p;
                output.positions.Add(p);
                var normal = Gradient(p, cell * 0.35f);
                output.normals.Add(normal);
                output.mats.Add(Materials(p, cell * 0.45f));
                output.ao.Add(Occlusion(p, normal));
                output.weights.Add(Weights(p));
            }

            for (int k = 0; k < nz; k++)
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                float v0 = v3[i + nx * (j + ny * k)];
                if (i < nx - 1 && j > 0 && k > 0 && j < ny - 1 && k < nz - 1)
                {
                    float v1 = v3[(i + 1) + nx * (j + ny * k)];
                    if ((v0 < 0f) != (v1 < 0f))
                        Quad(output, cellVertex, nx, ny, (i, j - 1, k - 1), (i, j, k - 1), (i, j, k), (i, j - 1, k), v0 < 0f ? Vector3.right : Vector3.left);
                }
                if (j < ny - 1 && i > 0 && k > 0 && i < nx - 1 && k < nz - 1)
                {
                    float v1 = v3[i + nx * ((j + 1) + ny * k)];
                    if ((v0 < 0f) != (v1 < 0f))
                        Quad(output, cellVertex, nx, ny, (i - 1, j, k - 1), (i, j, k - 1), (i, j, k), (i - 1, j, k), v0 < 0f ? Vector3.up : Vector3.down);
                }
                if (k < nz - 1 && i > 0 && j > 0 && i < nx - 1 && j < ny - 1)
                {
                    float v1 = v3[i + nx * (j + ny * (k + 1))];
                    if ((v0 < 0f) != (v1 < 0f))
                        Quad(output, cellVertex, nx, ny, (i - 1, j - 1, k), (i, j - 1, k), (i, j, k), (i - 1, j, k), v0 < 0f ? Vector3.forward : Vector3.back);
                }
            }
        }

        static readonly int[] EdgeA = { 0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3 };
        static readonly int[] EdgeB = { 1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7 };

        static void Quad(SculptMesh m, int[] cells, int nx, int ny, (int, int, int) c0, (int, int, int) c1, (int, int, int) c2, (int, int, int) c3, Vector3 outward)
        {
            int a = cells[c0.Item1 + nx * (c0.Item2 + ny * c0.Item3)];
            int b = cells[c1.Item1 + nx * (c1.Item2 + ny * c1.Item3)];
            int c = cells[c2.Item1 + nx * (c2.Item2 + ny * c2.Item3)];
            int d = cells[c3.Item1 + nx * (c3.Item2 + ny * c3.Item3)];
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            var p = m.positions;
            if ((p[a] - p[c]).sqrMagnitude <= (p[b] - p[d]).sqrMagnitude)
            {
                Tri(m, a, b, c, outward);
                Tri(m, a, c, d, outward);
            }
            else
            {
                Tri(m, b, c, d, outward);
                Tri(m, b, d, a, outward);
            }
        }

        static void Tri(SculptMesh m, int a, int b, int c, Vector3 outward)
        {
            var p = m.positions;
            if (a == b || b == c || a == c) return;
            var n = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
            if (Vector3.Dot(n, outward) < 0f) { int t = b; b = c; c = t; }
            m.triangles.Add(a);
            m.triangles.Add(b);
            m.triangles.Add(c);
        }
    }
}
