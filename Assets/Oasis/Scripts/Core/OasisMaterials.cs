using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// Crea materiales URP por código (para efectos y para el cuerpo del jefe).
    /// Si no encuentra URP cae al shader Standard.
    /// </summary>
    public static class OasisMaterials
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        /// <summary>
        /// True si el proyecto está renderizando con URP. Ojo: este proyecto tiene el paquete URP
        /// instalado pero sin asset de URP asignado, así que en realidad usa el pipeline Built-in.
        /// </summary>
        public static bool UsingURP
        {
            get
            {
                var rp = GraphicsSettings.currentRenderPipeline;
                return rp != null && rp.GetType().Name.Contains("Universal");
            }
        }

        static Shader LitShader
        {
            get
            {
                Shader s = UsingURP ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
                if (s == null) s = Shader.Find("Standard");
                return s;
            }
        }

        public static Material CreateLit(Color color, float smoothness = 0.12f)
        {
            var m = new Material(LitShader);
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Glossiness", smoothness);
            // Emisión activada (en negro) para poder hacer el "flash" de daño con MaterialPropertyBlock.
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        public static Material CreateGlow(Color color, float intensity)
        {
            var unlit = UsingURP ? Shader.Find("Universal Render Pipeline/Unlit") : null;
            Material m = unlit != null ? new Material(unlit) : CreateLit(Color.black);
            SetGlow(m, color, intensity);
            return m;
        }

        public static void SetGlow(Material m, Color color, float intensity)
        {
            if (m == null) return;
            if (m.shader != null && m.shader.name.Contains("Unlit"))
            {
                Color hdr = color * intensity;
                hdr.a = 1f;
                m.SetColor("_BaseColor", hdr);
            }
            else
            {
                // Built-in sin HDR/bloom: si la emisión pasa de 1 todo se ve blanco, así que la limitamos.
                float k = UsingURP ? intensity : Mathf.Clamp(intensity * 0.35f, 0.2f, 1.05f);
                Color e = color * k;
                e.a = 1f;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_BaseColor", Color.black);
                m.SetColor("_Color", Color.black);
                m.SetColor("_EmissionColor", e);
            }
        }

        public static Material Lit(Color color)
        {
            string key = "lit_" + ColorUtility.ToHtmlStringRGBA(color);
            if (!cache.TryGetValue(key, out var m) || m == null)
            {
                m = CreateLit(color);
                cache[key] = m;
            }
            return m;
        }

        static Material text3D;

        /// <summary>
        /// Material para textos 3D (TextMesh) que NO se ven a través de las paredes.
        /// Si el shader no está disponible usa el de la fuente (se ve encima de todo).
        /// </summary>
        public static Material Text3D(Font font)
        {
            if (font == null) return null;
            if (text3D == null)
            {
                var sh = Shader.Find("Oasis/Text3D");
                if (sh == null) return font.material;
                text3D = new Material(sh) { name = "Oasis_Texto3D" };
                text3D.mainTexture = font.material.mainTexture;
                Font.textureRebuilt += f => { if (text3D != null && f == font) text3D.mainTexture = f.material.mainTexture; };
            }
            return text3D;
        }

        /// <summary>Material brillante tipo metal/cristal, reutilizado (monedas, oro, frascos...).</summary>
        public static Material Shiny(Color color, float smoothness, float metallic = 0f)
        {
            string key = $"shiny_{ColorUtility.ToHtmlStringRGBA(color)}_{smoothness:0.00}_{metallic:0.00}";
            if (!cache.TryGetValue(key, out var m) || m == null)
            {
                m = CreateLit(color, smoothness);
                m.SetFloat("_Metallic", metallic);
                cache[key] = m;
            }
            return m;
        }

        public static Material Glow(Color color, float intensity)
        {
            string key = "glow_" + ColorUtility.ToHtmlStringRGBA(color) + "_" + intensity.ToString("0.0");
            if (!cache.TryGetValue(key, out var m) || m == null)
            {
                m = CreateGlow(color, intensity);
                cache[key] = m;
            }
            return m;
        }
    }
}
