using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>Roca en parábola (del jefe, de los esbirros o de la lluvia de rocas). Explota y hace daño en área.</summary>
    public class BossRock : MonoBehaviour
    {
        const float Gravity = -20f;

        Vector3 velocity, spin;
        float damage, radius, size, life = 6f;
        Transform owner;
        Material mat;
        Color fxColor;

        public static BossRock Launch(Vector3 from, Vector3 target, float flightTime, float damage, float radius,
                                      Transform owner, Material stone, Color fxColor,
                                      float telegraphRadius = 0f, Material telegraphMat = null, float scale = 1f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "RocaLanzada";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = from;
            go.transform.rotation = Random.rotation;
            go.transform.localScale = new Vector3(1.2f, 1f, 1.1f) * scale;
            go.GetComponent<Renderer>().sharedMaterial = stone != null ? stone : OasisMaterials.Lit(new Color(0.42f, 0.4f, 0.37f));

            var rock = go.AddComponent<BossRock>();
            // v = (destino - origen)/t - g*t/2   (tiro parabólico)
            rock.velocity = (target - from) / flightTime - 0.5f * flightTime * new Vector3(0f, Gravity, 0f);
            rock.spin = Random.insideUnitSphere * 360f;
            rock.damage = damage;
            rock.radius = radius;
            rock.size = 0.55f * scale;
            rock.owner = owner;
            rock.mat = stone;
            rock.fxColor = fxColor;

            if (telegraphRadius > 0f) FxUtil.Telegraph(target, telegraphRadius, flightTime, telegraphMat);
            return rock;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            velocity.y += Gravity * dt;
            Vector3 step = velocity * dt;

            if (Physics.SphereCast(transform.position, size, step.normalized, out var hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && !(owner != null && hit.collider.transform.IsChildOf(owner))
                && !FxUtil.IsEnemy(hit.collider))
            {
                Explode(hit.point);
                return;
            }

            transform.position += step;
            transform.Rotate(spin * dt, Space.World);
            life -= dt;
            if (life <= 0f) Explode(transform.position);
        }

        void Explode(Vector3 point)
        {
            FxUtil.Shockwave(point, radius, fxColor, 0.35f);
            FxUtil.Debris(point, Mathf.RoundToInt(8 * Mathf.Clamp01(size / 0.55f)) + 2, mat, 6f);

            var hitOnce = new HashSet<IDamageable>();
            foreach (var col in Physics.OverlapSphere(point, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (FxUtil.IsEnemy(col)) continue; // sin fuego amigo entre jefe y esbirros
                var d = col.GetComponentInParent<IDamageable>();
                if (d != null && hitOnce.Add(d)) d.TakeDamage(damage, point, owner != null ? owner.gameObject : null);
            }

            var cam = Camera.main;
            if (cam != null)
            {
                float dist = Vector3.Distance(cam.transform.position, point);
                float k = Mathf.Clamp01(1f - dist / 25f) * Mathf.Clamp01(radius / 3f);
                CameraShake.ShakeMain(0.35f * k);
                if (k > 0.05f) GamepadFeedback.Rumble(0.5f * k, 0.3f * k, 0.2f);
            }
            Destroy(gameObject);
        }
    }
}
