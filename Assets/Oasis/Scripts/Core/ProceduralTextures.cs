using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Texturas generadas por código (repetibles sin costuras): piedra con grietas, musgo, cuero de libro,
    /// páginas, madera y metal. Cada una con su normal map para que la luz marque el relieve.
    /// </summary>
    public static class ProceduralTextures
    {
        public enum Kind { Stone, Moss, Leather, Pages, Wood, Metal }

        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Albedo(Kind kind, int size = 256) => Get(kind, size, false);
        public static Texture2D Normal(Kind kind, int size = 256) => Get(kind, size, true);

        static Texture2D Get(Kind kind, int size, bool normal)
        {
            string key = $"{kind}_{size}_{normal}";
            if (cache.TryGetValue(key, out var t) && t != null) return t;
            var (alb, nrm) = Generate(kind, size);
            cache[$"{kind}_{size}_False"] = alb;
            cache[$"{kind}_{size}_True"] = nrm;
            return normal ? nrm : alb;
        }

        /// <summary>Genera albedo + normal. Público para que el editor pueda guardarlas como PNG.</summary>
        public static (Texture2D albedo, Texture2D normal) Generate(Kind kind, int size)
        {
            var h = new float[size * size];
            var col = new Color[size * size];
            int seed = (int)kind * 97 + 13;

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float height;
                    Color c;
                    switch (kind)
                    {
                        case Kind.Stone:
                            {
                                float n = Fbm(u, v, 4, 6, seed);
                                float cracks = Ridged(u, v, 3, 3, seed + 5);
                                float crackMask = Mathf.Pow(cracks, 10f);
                                float pebbles = Fbm(u, v, 24, 2, seed + 9);
                                height = n * 0.8f + pebbles * 0.2f - crackMask * 0.7f;
                                float tone = Mathf.Lerp(0.45f, 1.05f, n) * (1f - crackMask * 0.65f);
                                c = new Color(tone * 1.02f, tone, tone * 0.95f);
                                float lichen = Mathf.Clamp01((Fbm(u, v, 5, 3, seed + 21) - 0.62f) * 4f);
                                c = Color.Lerp(c, new Color(0.55f, 0.6f, 0.4f) * tone, lichen * 0.5f);
                                break;
                            }
                        case Kind.Moss:
                            {
                                float n = Fbm(u, v, 8, 5, seed);
                                float fine = Fbm(u, v, 40, 2, seed + 3);
                                height = n * 0.6f + fine * 0.4f;
                                c = Color.Lerp(new Color(0.55f, 0.75f, 0.35f), new Color(1.1f, 1.2f, 0.7f), n) * Mathf.Lerp(0.75f, 1.1f, fine);
                                break;
                            }
                        case Kind.Leather:
                            {
                                float grain = Fbm(u, v, 48, 3, seed);
                                float wrinkles = Fbm(u, v, 6, 4, seed + 7);
                                // Borde en relieve (marco de la tapa)
                                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                                float frame = Mathf.Clamp01(1f - Mathf.Abs(edge - 0.08f) * 60f);
                                float inner = Mathf.Clamp01(1f - Mathf.Abs(edge - 0.13f) * 90f);
                                height = grain * 0.35f + wrinkles * 0.35f + frame * 0.6f + inner * 0.4f;
                                float tone = Mathf.Lerp(0.7f, 1.05f, wrinkles) * Mathf.Lerp(0.88f, 1.05f, grain);
                                tone *= 1f - Mathf.Clamp01(0.06f - edge) * 6f; // esquinas gastadas
                                c = new Color(tone, tone, tone) + new Color(0.25f, 0.2f, 0.05f) * (frame + inner);
                                break;
                            }
                        case Kind.Pages:
                            {
                                float lines = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 120f));
                                float n = Fbm(u, v, 10, 3, seed);
                                height = lines * 0.5f + n * 0.2f;
                                float tone = Mathf.Lerp(0.82f, 1f, lines) * Mathf.Lerp(0.92f, 1.02f, n);
                                c = new Color(tone, tone * 0.96f, tone * 0.86f);
                                break;
                            }
                        case Kind.Wood:
                            {
                                float rings = Fbm(u * 0.25f, v, 4, 4, seed);
                                float grainLines = Mathf.Abs(Mathf.Sin((u * 30f + rings * 6f) * Mathf.PI));
                                height = grainLines * 0.4f + rings * 0.6f;
                                float tone = Mathf.Lerp(0.6f, 1f, grainLines * 0.5f + rings * 0.5f);
                                c = new Color(tone * 0.62f, tone * 0.4f, tone * 0.22f) * 1.4f;
                                break;
                            }
                        default: // Metal cepillado
                            {
                                float brushed = Fbm(u * 0.05f, v, 64, 3, seed);
                                float scratches = Mathf.Pow(Ridged(u, v, 12, 2, seed + 4), 14f);
                                height = brushed * 0.3f - scratches * 0.3f;
                                float tone = Mathf.Lerp(0.75f, 1f, brushed) - scratches * 0.2f;
                                c = new Color(tone, tone, tone * 1.02f);
                                break;
                            }
                    }
                    h[y * size + x] = height;
                    c.a = 1f;
                    col[y * size + x] = c;
                }

            var albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = $"Oasis_{kind}_Albedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            albedo.SetPixels(col);
            albedo.Apply(true);

            float strength = kind == Kind.Stone ? 5f : kind == Kind.Leather ? 4f : 2.5f;
            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = $"Oasis_{kind}_Normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            var nc = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float l = h[y * size + (x - 1 + size) % size];
                    float r = h[y * size + (x + 1) % size];
                    float d = h[((y - 1 + size) % size) * size + x];
                    float u = h[((y + 1) % size) * size + x];
                    Vector3 n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                    nc[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            normal.SetPixels(nc);
            normal.Apply(true);
            return (albedo, normal);
        }

        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

        /// <summary>Igual que Textured pero reutiliza el material si ya se creó con esos datos.</summary>
        public static Material Cached(Kind kind, Color tint, float smoothness = 0.15f, float tiling = 1f, float metallic = 0f)
        {
            string key = $"{kind}_{ColorUtility.ToHtmlStringRGB(tint)}_{smoothness:0.00}_{tiling:0.0}_{metallic:0.0}";
            if (!matCache.TryGetValue(key, out var m) || m == null)
            {
                m = Textured(kind, tint, smoothness, tiling, metallic);
                matCache[key] = m;
            }
            return m;
        }

        /// <summary>Material con textura + relieve (Built-in Standard o URP Lit según el proyecto).</summary>
        public static Material Textured(Kind kind, Color tint, float smoothness = 0.15f, float tiling = 1f, float metallic = 0f)
        {
            var m = OasisMaterials.CreateLit(tint, smoothness);
            ApplyTo(m, Albedo(kind), Normal(kind), tiling, metallic);
            return m;
        }

        public static void ApplyTo(Material m, Texture2D albedo, Texture2D normal, float tiling, float metallic)
        {
            m.SetTexture("_MainTex", albedo);
            m.SetTexture("_BaseMap", albedo);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTextureScale("_MainTex", Vector2.one * tiling);
            m.SetTextureScale("_BaseMap", Vector2.one * tiling);
            m.SetFloat("_Metallic", metallic);
        }

        // ------------------------------------------------------------------
        // Ruido "value noise" periódico (se repite sin costuras)

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 2147483647;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xffffff) / (float)0xffffff;
            }
        }

        static float ValueNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            int xa = ((x0 % period) + period) % period, ya = ((y0 % period) + period) % period;
            int xb = (xa + 1) % period, yb = (ya + 1) % period;
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), sx);
            float b = Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), sx);
            return Mathf.Lerp(a, b, sy);
        }

        static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = Mathf.Max(1, basePeriod);
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(u, v, p, seed + i * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        static float Ridged(float u, float v, int basePeriod, int octaves, int seed)
        {
            float n = Fbm(u, v, basePeriod, octaves, seed);
            return 1f - Mathf.Abs(n * 2f - 1f);
        }
    }
}
