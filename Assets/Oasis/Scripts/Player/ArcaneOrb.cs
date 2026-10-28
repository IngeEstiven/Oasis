using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>Proyectil del jugador. Se mueve con SphereCast (no necesita Rigidbody).</summary>
    public class ArcaneOrb : MonoBehaviour
    {
        Vector3 dir;
        float speed, damage, remaining, radius = 0.2f;
        Transform owner;
        Color color;

        public static ArcaneOrb Spawn(Vector3 pos, Vector3 dir, float speed, float damage, float range, Transform owner, Color color)
        {
            var go = FxUtil.Primitive(PrimitiveType.Sphere, pos, Vector3.one * 0.25f, OasisMaterials.Glow(color, 3f), "OrbeArcano");

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 4f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.startWidth = 0.25f;
            trail.endWidth = 0f;
            trail.sharedMaterial = OasisMaterials.Glow(color, 2f);
            trail.shadowCastingMode = ShadowCastingMode.Off;

            var orb = go.AddComponent<ArcaneOrb>();
            orb.dir = dir;
            orb.speed = speed;
            orb.damage = damage;
            orb.remaining = range;
            orb.owner = owner;
            orb.color = color;
            return orb;
        }

        void Update()
        {
            float step = speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, radius, dir, out var hit, step, ~0, QueryTriggerInteraction.Ignore)
                && (owner == null || !hit.collider.transform.IsChildOf(owner)))
            {
                Impact(hit);
                return;
            }

            transform.position += dir * step;
            remaining -= step;
            if (remaining <= 0f) Destroy(gameObject);
        }

        void Impact(RaycastHit hit)
        {
            var target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null)
                target.TakeDamage(damage, hit.point, owner != null ? owner.gameObject : null);

            FxUtil.Burst(hit.point, color, target != null ? 1.2f : 0.7f, 0.2f);
            Destroy(gameObject);
        }
    }
}
