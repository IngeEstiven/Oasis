using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Malla de "roca tallada": mezcla de cubo y esfera con ruido, caras facetadas.
    /// Ocupa el mismo espacio que un cubo de 1x1x1, así que sustituye a los cubos del golem
    /// sin cambiar sus proporciones, pero se ve como piedra y no como caja.
    /// </summary>
    public static class RockMesh
    {
        static readonly Dictionary<int, Mesh> cache = new Dictionary<int, Mesh>();

        public static Mesh Get(int seed, float roughness = 0.18f, float boxiness = 0.55f)
        {
            int key = seed * 1000 + Mathf.RoundToInt(roughness * 100) * 10 + Mathf.RoundToInt(boxiness * 9);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = Create(seed, roughness, boxiness);
            cache[key] = m;
            return m;
        }

        public static Mesh Create(int seed, float roughness, float boxiness)
        {
            // Icosfera subdividida
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] baseV =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            foreach (var v in baseV) verts.Add(v.normalized);
            int[] baseT =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            tris.AddRange(baseT);
            for (int s = 0; s < 2; s++)
            {
                var mid = new Dictionary<long, int>();
                var next = new List<int>();
                int Mid(int a, int b)
                {
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(k, out int i)) return i;
                    verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                    mid[k] = verts.Count - 1;
                    return verts.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }

            // Forma: medio cubo, medio esfera, con bultos
            var rnd = new System.Random(seed);
            Vector3 off = new Vector3((float)rnd.NextDouble() * 50f, (float)rnd.NextDouble() * 50f, (float)rnd.NextDouble() * 50f);
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = verts[i];
                float maxC = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
                Vector3 cube = p / maxC;
                Vector3 shape = Vector3.Lerp(p, cube, boxiness);
                float n = Noise3(p * 2.2f + off) - 0.5f;
                float n2 = Noise3(p * 5f + off * 1.7f) - 0.5f;
                shape *= 1f + n * roughness * 2f + n2 * roughness * 0.6f;
                verts[i] = shape;
            }

            // Normalizamos a un cubo de 1x1x1 centrado
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (var v in verts) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
            Vector3 size = max - min, center = (max + min) * 0.5f;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i] - center;
                verts[i] = new Vector3(v.x / size.x, v.y / size.y, v.z / size.z);
            }

            // Caras facetadas con UV proyectada según la orientación de cada cara
            var fv = new Vector3[tris.Count];
            var fn = new Vector3[tris.Count];
            var fuv = new Vector2[tris.Count];
            var ft = new int[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = k == 0 ? a : k == 1 ? b : c;
                    fv[i + k] = p;
                    fn[i + k] = n;
                    Vector2 uv = an.x >= an.y && an.x >= an.z ? new Vector2(p.z, p.y)
                               : an.y >= an.z ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
                    fuv[i + k] = uv * 1.5f + new Vector2(0.37f, 0.71f);
                    ft[i + k] = i + k;
                }
            }

            var mesh = new Mesh { name = $"Roca_{seed}" };
            mesh.vertices = fv;
            mesh.normals = fn;
            mesh.uv = fuv;
            mesh.triangles = ft;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static float Noise3(Vector3 p)
        {
            Vector3Int i = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
            Vector3 f = p - i;
            f = new Vector3(f.x * f.x * (3 - 2 * f.x), f.y * f.y * (3 - 2 * f.y), f.z * f.z * (3 - 2 * f.z));
            float H(int x, int y, int z)
            {
                unchecked
                {
                    int h = x * 73856093 ^ y * 19349663 ^ z * 83492791;
                    h = (h ^ (h >> 13)) * 1274126177;
                    return ((h ^ (h >> 16)) & 0xffff) / 65535f;
                }
            }
            float x00 = Mathf.Lerp(H(i.x, i.y, i.z), H(i.x + 1, i.y, i.z), f.x);
            float x10 = Mathf.Lerp(H(i.x, i.y + 1, i.z), H(i.x + 1, i.y + 1, i.z), f.x);
            float x01 = Mathf.Lerp(H(i.x, i.y, i.z + 1), H(i.x + 1, i.y, i.z + 1), f.x);
            float x11 = Mathf.Lerp(H(i.x, i.y + 1, i.z + 1), H(i.x + 1, i.y + 1, i.z + 1), f.x);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, f.y), Mathf.Lerp(x01, x11, f.y), f.z);
        }
    }
}
