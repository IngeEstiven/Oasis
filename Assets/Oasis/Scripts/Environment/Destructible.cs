using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Objeto que se rompe en pedazos (vallas, cajas, bancos, arbustos...).
    /// El jefe lo atraviesa rompiéndolo, y también se rompe con golpes, rocas y orbes.
    /// BossArena se lo añade solo a los props cercanos al empezar la partida.
    /// </summary>
    public class Destructible : MonoBehaviour, IDamageable
    {
        public float health = 20f;
        public bool IsBroken { get; private set; }

        Collider[] cols;
        Renderer[] rends;

        public Collider[] Colliders
        {
            get
            {
                if (cols == null) cols = GetComponentsInChildren<Collider>();
                return cols;
            }
        }

        void Awake()
        {
            if (cols == null) cols = GetComponentsInChildren<Collider>();
            if (rends == null) rends = GetComponentsInChildren<Renderer>();
        }

        public void TakeDamage(float amount, Vector3 hitPoint, GameObject source)
        {
            if (IsBroken) return;
            health -= amount;
            if (health <= 0f) Break(hitPoint);
        }

        public void Break(Vector3 from)
        {
            if (IsBroken) return;
            IsBroken = true;
            if (rends == null) rends = GetComponentsInChildren<Renderer>();

            Bounds b = default;
            bool has = false;
            Material mat = null;
            foreach (var r in rends)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { b = r.bounds; has = true; mat = r.sharedMaterial; }
                else b.Encapsulate(r.bounds);
                r.enabled = false;
            }
            foreach (var c in Colliders)
                if (c != null) c.enabled = false;

            if (has) SpawnChunks(b, mat, from);
            BossArena.NotifyBroken();
        }

        static void SpawnChunks(Bounds b, Material mat, Vector3 from)
        {
            float vol = Mathf.Max(0.05f, b.size.x * b.size.y * b.size.z);
            int count = Mathf.Clamp(Mathf.RoundToInt(vol * 1.5f), 4, 14);
            float baseSize = Mathf.Clamp(Mathf.Pow(vol / count, 1f / 3f), 0.15f, 0.9f);
            if (mat == null) mat = OasisMaterials.Lit(new Color(0.42f, 0.4f, 0.37f));

            for (int i = 0; i < count; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "FX_Pedazo";
                go.layer = 2; // Ignore Raycast
                Vector3 p = new Vector3(
                    Random.Range(b.min.x, b.max.x),
                    Random.Range(b.min.y, b.max.y),
                    Random.Range(b.min.z, b.max.z));
                go.transform.position = p;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * baseSize * Random.Range(0.6f, 1.2f);
                go.GetComponent<Renderer>().sharedMaterial = mat;

                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 3f;
                Vector3 away = p - from;
                away.y = 0f;
                rb.linearVelocity = away.normalized * Random.Range(3f, 7f) + Vector3.up * Random.Range(2f, 5f);
                rb.angularVelocity = Random.insideUnitSphere * 8f;
                Object.Destroy(go, Random.Range(4f, 6f));
            }
        }
    }
}
