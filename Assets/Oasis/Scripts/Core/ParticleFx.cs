using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Partículas creadas por código (chispas, polvo, energía) con una textura de punto suave aditiva.
    /// Si importas paquetes de VFX, puedes asignar sus prefabs en OasisAssetLibrary y se usarán en su lugar.
    /// </summary>
    public static class ParticleFx
    {
        static Material additive, alpha;
        static Texture2D dot;

        static Texture2D Dot
        {
            get
            {
                if (dot != null) return dot;
                const int s = 64;
                dot = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "Oasis_Punto", wrapMode = TextureWrapMode.Clamp };
                var c = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f - 0.5f, s / 2f - 0.5f)) / (s / 2f);
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a);
                        c[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                dot.SetPixels(c);
                dot.Apply();
                return dot;
            }
        }

        public static Material Additive
        {
            get
            {
                if (additive != null) return additive;
                var sh = Shader.Find("Legacy Shaders/Particles/Additive");
                if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                additive = new Material(sh) { name = "Oasis_ParticulasAditivas" };
                additive.mainTexture = Dot;
                additive.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                return additive;
            }
        }

        public static Material AlphaBlended
        {
            get
            {
                if (alpha != null) return alpha;
                var sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
                alpha = new Material(sh) { name = "Oasis_ParticulasAlpha" };
                alpha.mainTexture = Dot;
                alpha.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                return alpha;
            }
        }

        static ParticleSystem Make(string name, Vector3 pos, bool additiveBlend)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = additiveBlend ? Additive : AlphaBlended;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            return ps;
        }

        static void FadeAndShrink(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        }

        /// <summary>Explosión de chispas en todas direcciones.</summary>
        public static ParticleSystem Burst(Vector3 pos, Color color, int count = 25, float speed = 6f, float size = 0.25f,
                                           float life = 0.6f, float gravity = 0f, bool additiveBlend = true)
        {
            var ps = Make("FX_Chispas", pos, additiveBlend);
            var main = ps.main;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
            main.gravityModifier = gravity;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }

        /// <summary>Anillo de partículas que se expande por el suelo.</summary>
        public static ParticleSystem Ring(Vector3 pos, float radius, Color color, int count = 60, float life = 0.6f)
        {
            var ps = Make("FX_Anillo", pos + Vector3.up * 0.2f, true);
            var main = ps.main;
            main.duration = 0.4f;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius / life * 0.8f, radius / life * 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startColor = color;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }

        /// <summary>Columna de energía hacia arriba (curaciones, potenciadores, definitivas).</summary>
        public static ParticleSystem Pillar(Vector3 pos, Color color, float height = 3f, int count = 40, float radius = 0.6f)
        {
            var ps = Make("FX_Columna", pos, true);
            var main = ps.main;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(height * 0.8f, height * 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            main.startColor = color;
            var em = ps.emission;
            em.rateOverTime = count / 0.6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }

        /// <summary>Estela continua que sigue a un objeto (proyectiles). Se apaga sola al destruirse el objeto.</summary>
        public static ParticleSystem Trail(Transform follow, Color color, float size = 0.18f, float rate = 60f)
        {
            var ps = Make("FX_Estela", follow.position, true);
            ps.transform.SetParent(follow, true);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = 0.35f;
            main.startSpeed = 0.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.stopAction = ParticleSystemStopAction.None;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.rateOverDistance = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }

        /// <summary>Polvo de piedra (golpes del golem).</summary>
        public static ParticleSystem Dust(Vector3 pos, float radius, int count = 40)
        {
            var ps = Make("FX_Polvo", pos + Vector3.up * 0.3f, false);
            var main = ps.main;
            main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.4f, radius * 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2f);
            main.startColor = new Color(0.55f, 0.5f, 0.44f, 0.55f);
            main.gravityModifier = -0.05f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = radius * 0.3f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            FadeAndShrink(ps);
            ps.Play();
            return ps;
        }
    }
}
