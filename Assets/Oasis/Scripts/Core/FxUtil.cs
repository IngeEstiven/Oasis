using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>Efectos simples hechos con primitivas (no necesitan assets).</summary>
    public static class FxUtil
    {
        public static GameObject Primitive(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>Destello esférico que crece y desaparece.</summary>
        public static void Burst(Vector3 pos, Color color, float size, float duration = 0.25f)
        {
            var go = Primitive(PrimitiveType.Sphere, pos, Vector3.one * 0.1f, OasisMaterials.Glow(color, 3f), "FX_Destello");
            var p = go.AddComponent<FxPulse>();
            p.from = Vector3.one * 0.1f;
            p.to = Vector3.one * size;
            p.duration = duration;
        }

        /// <summary>Onda expansiva plana sobre el suelo.</summary>
        public static void Shockwave(Vector3 pos, float radius, Color color, float duration = 0.45f)
        {
            var go = Primitive(PrimitiveType.Cylinder, pos + Vector3.up * 0.05f, new Vector3(0.5f, 0.03f, 0.5f), OasisMaterials.Glow(color, 2.5f), "FX_Onda");
            var p = go.AddComponent<FxPulse>();
            p.from = new Vector3(0.5f, 0.03f, 0.5f);
            p.to = new Vector3(radius * 2f, 0.03f, radius * 2f);
            p.duration = duration;
            Burst(pos + Vector3.up * 0.5f, color, radius * 0.5f, duration * 0.6f);
        }

        /// <summary>Círculo rojo de aviso en el suelo: "aquí va a caer algo".</summary>
        public static GameObject Telegraph(Vector3 groundPos, float radius, float duration, Material mat = null)
        {
            if (mat == null) mat = OasisMaterials.Glow(new Color(1f, 0.1f, 0.05f), 1.5f);
            var go = Primitive(PrimitiveType.Cylinder, groundPos + Vector3.up * 0.06f, new Vector3(0.1f, 0.02f, 0.1f), mat, "FX_Aviso");
            var t = go.AddComponent<FxTelegraph>();
            t.radius = radius;
            t.duration = duration;
            return go;
        }

        /// <summary>Rompe los objetos destructibles dentro de un radio.</summary>
        public static void BreakDestructibles(Vector3 center, float radius)
        {
            foreach (var col in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var d = col.GetComponentInParent<Destructible>();
                if (d != null) d.Break(center);
            }
        }

        /// <summary>True si el collider pertenece al jefe o a un esbirro (para no hacerse daño entre ellos).</summary>
        public static bool IsEnemy(Component c)
        {
            return c.GetComponentInParent<GuardianBoss>() != null || c.GetComponentInParent<Minion>() != null;
        }

        /// <summary>Trozos de piedra que salen volando.</summary>
        public static void Debris(Vector3 pos, int count, Material mat, float speed = 7f)
        {
            if (mat == null) mat = OasisMaterials.Lit(new Color(0.42f, 0.4f, 0.37f));
            for (int i = 0; i < count; i++)
            {
                float s = Random.Range(0.2f, 0.55f);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "FX_Escombro";
                go.layer = 2; // Ignore Raycast: así no bloquea los disparos
                go.transform.position = pos + Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * s;
                go.GetComponent<Renderer>().sharedMaterial = mat;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 5f;
                Vector3 dir = (Random.insideUnitSphere + Vector3.up * 1.2f).normalized;
                rb.linearVelocity = dir * speed * Random.Range(0.6f, 1.2f);
                rb.angularVelocity = Random.insideUnitSphere * 10f;
                Object.Destroy(go, Random.Range(2.5f, 4f));
            }
        }
    }

    /// <summary>Disco de aviso que crece y parpadea hasta que pasa su tiempo.</summary>
    public class FxTelegraph : MonoBehaviour
    {
        public float radius = 2f;
        public float duration = 1f;
        float t;

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            float d = radius * 2f * Mathf.Lerp(0.35f, 1f, k) * (1f + Mathf.Sin(t * 30f) * 0.05f);
            transform.localScale = new Vector3(d, 0.02f, d);
            if (t >= duration) Destroy(gameObject);
        }
    }

    /// <summary>Escala un objeto de 'from' a 'to' y luego lo destruye.</summary>
    public class FxPulse : MonoBehaviour
    {
        public Vector3 from = Vector3.zero;
        public Vector3 to = Vector3.one;
        public float duration = 0.3f;
        float t;

        void Update()
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            Vector3 s = Vector3.Lerp(from, to, ease);
            // Al final se encoge en Y/grosor para "desvanecerse"
            if (t > 0.65f)
            {
                float k = 1f - Mathf.InverseLerp(0.65f, 1f, t);
                s = new Vector3(s.x * (0.6f + 0.4f * k), s.y * k, s.z * (0.6f + 0.4f * k));
            }
            transform.localScale = s;
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
