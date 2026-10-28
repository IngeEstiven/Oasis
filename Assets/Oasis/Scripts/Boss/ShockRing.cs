using UnityEngine;

namespace Oasis
{
    /// <summary>Anillo de energía que se expande por el suelo. Hay que saltarlo.</summary>
    public class ShockRing : MonoBehaviour
    {
        const int Segments = 40;

        Vector3 center;
        float speed, maxRadius, damage, r = 1f;
        Transform[] segs;
        bool hitPlayer;

        public static void Spawn(Vector3 center, float speed, float maxRadius, float damage, Color color)
        {
            var go = new GameObject("FX_AnilloExpansivo");
            var ring = go.AddComponent<ShockRing>();
            ring.center = center;
            ring.speed = speed;
            ring.maxRadius = maxRadius;
            ring.damage = damage;

            var mat = OasisMaterials.Glow(color, 2.5f);
            ring.segs = new Transform[Segments];
            for (int i = 0; i < Segments; i++)
            {
                var s = FxUtil.Primitive(PrimitiveType.Cube, center, Vector3.one * 0.3f, mat, "Segmento");
                s.transform.SetParent(go.transform, true);
                ring.segs[i] = s.transform;
            }
        }

        void Update()
        {
            r += speed * Time.deltaTime;
            float segLen = 2f * Mathf.PI * r / Segments * 0.85f;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                segs[i].position = center + dir * r + Vector3.up * 0.35f;
                segs[i].rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir));
                segs[i].localScale = new Vector3(0.3f, 0.7f, segLen);
            }

            var player = PlayerHealth.Instance;
            if (!hitPlayer && player != null && !player.IsDead)
            {
                Vector3 pp = player.transform.position;
                Vector3 flat = new Vector3(pp.x - center.x, 0f, pp.z - center.z);
                bool grounded = pp.y - center.y < 0.9f; // saltando se esquiva
                if (grounded && Mathf.Abs(flat.magnitude - r) < 0.75f)
                {
                    hitPlayer = true;
                    player.TakeDamage(damage, pp, gameObject);
                    var ctrl = player.GetComponent<OasisPlayerController>();
                    if (ctrl != null) ctrl.AddKnockback(flat.normalized * 9f + Vector3.up * 5f);
                }
            }

            if (r >= maxRadius) Destroy(gameObject);
        }
    }
}
