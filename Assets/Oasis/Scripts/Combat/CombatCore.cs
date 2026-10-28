using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>Enemigos que pueden ser ralentizados (escarcha, etc.).</summary>
    public interface IStatusTarget
    {
        void ApplySlow(float speedMultiplier, float duration);
    }

    /// <summary>Lista rápida de enemigos vivos (esbirros, mímicos y el jefe).</summary>
    public static class EnemyRegistry
    {
        static GuardianBoss boss;
        static readonly List<Component> result = new List<Component>();

        public static List<Component> Alive()
        {
            result.Clear();
            foreach (var m in Minion.All) if (m != null && !m.IsDead) result.Add(m);
            if (boss == null) boss = UnityEngine.Object.FindAnyObjectByType<GuardianBoss>();
            if (boss != null && !boss.IsDead) result.Add(boss);
            var arch = ArchivistBoss.Active;
            if (arch != null && !arch.IsDead) result.Add(arch);
            return result;
        }

        public static Vector3 Center(Component c)
        {
            if (c is GuardianBoss) return c.transform.position + Vector3.up * 3.2f;
            if (c is ArchivistBoss) return c.transform.position + Vector3.up * 1.7f;
            return c.transform.position + Vector3.up * 1f;
        }

        /// <summary>El enemigo más cercano a una dirección (para apuntado asistido y flechas teledirigidas).</summary>
        public static Component BestInCone(Vector3 origin, Vector3 dir, float range, float maxAngle)
        {
            Component best = null;
            float bestScore = float.MaxValue;
            foreach (var e in Alive())
            {
                Vector3 to = Center(e) - origin;
                float d = to.magnitude;
                if (d > range) continue;
                float ang = Vector3.Angle(dir, to);
                if (ang > maxAngle) continue;
                float score = ang * 2f + d * 0.3f;
                if (score < bestScore) { bestScore = score; best = e; }
            }
            return best;
        }
    }

    /// <summary>Base de las armas: cada una define su ataque normal, 2 habilidades y una definitiva.</summary>
    public abstract class Weapon
    {
        protected readonly PlayerCombat pc;
        public Transform Model { get; protected set; }

        protected Weapon(PlayerCombat pc) { this.pc = pc; }

        public abstract string Name { get; }
        public abstract Color Color { get; }
        /// <summary>[0] habilidad 1, [1] habilidad 2, [2] definitiva.</summary>
        public abstract string[] AbilityNames { get; }
        public abstract float[] Cooldowns { get; }

        public abstract void BuildModel(Transform parent);
        public abstract void Primary(bool pressedThisFrame, bool held);
        /// <summary>Devuelve true si la habilidad se usó (para empezar el enfriamiento).</summary>
        public abstract bool Ability(int index);
        public abstract bool Ultimate();
        public virtual void Tick(float dt) { }

        protected static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>Usa el modelo importado si hay uno en OasisAssetLibrary; si no, devuelve false.</summary>
        protected bool TryImported(Func<OasisAssetLibrary, GameObject> pick, Transform parent, float length = 1.1f)
        {
            var lib = OasisAssetLibrary.Instance;
            if (lib == null) return false;
            var prefab = pick(lib);
            if (prefab == null) return false;
            // Se ajusta solo: eje largo hacia arriba y 'length' metros, como el arma hecha por código
            var go = OasisAssetLibrary.Fit(prefab, parent, length * lib.weaponModelScale, OasisAssetLibrary.FitMode.LongestAxisUp);
            if (go == null) return false;
            go.transform.localPosition = lib.weaponModelOffset;
            go.transform.localEulerAngles = lib.weaponModelEuler;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }
    }

    /// <summary>Proyectil del jugador (orbes, flechas, ondas de espada, meteoros).</summary>
    public class PlayerProjectile : MonoBehaviour
    {
        public enum Look { Orb, Arrow, Wave, Meteor }

        PlayerCombat pc;
        Vector3 vel;
        float gravity, radius, damage, remaining;
        Color color;
        int pierce;
        Action<Vector3> onImpact;
        Component homing;
        float homingTurn;
        readonly HashSet<IDamageable> already = new HashSet<IDamageable>();
        readonly RaycastHit[] hits = new RaycastHit[12];

        public static PlayerProjectile Spawn(PlayerCombat pc, Vector3 pos, Vector3 velocity, float damage, Color color, Look look,
                                             float radius = 0.2f, float gravity = 0f, float range = 90f, int pierce = 0,
                                             Action<Vector3> onImpact = null, Component homingTarget = null, float homingTurn = 0f)
        {
            var go = new GameObject("Proyectil_" + look);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(velocity);
            var p = go.AddComponent<PlayerProjectile>();
            p.pc = pc;
            p.vel = velocity;
            p.damage = damage;
            p.color = color;
            p.radius = radius;
            p.gravity = gravity;
            p.remaining = range;
            p.pierce = pierce;
            p.onImpact = onImpact;
            p.homing = homingTarget;
            p.homingTurn = homingTurn;
            p.BuildLook(look);
            return p;
        }

        void BuildLook(Look look)
        {
            var glow = OasisMaterials.Glow(color, 3f);
            switch (look)
            {
                case Look.Orb:
                    FxUtil.Primitive(PrimitiveType.Sphere, transform.position, Vector3.one * 0.25f, glow, "Orbe").transform.SetParent(transform, true);
                    ParticleFx.Trail(transform, color, 0.22f, 40f);
                    break;
                case Look.Arrow:
                    {
                        var shaft = FxUtil.Primitive(PrimitiveType.Cube, transform.position, new Vector3(0.03f, 0.03f, 0.75f),
                            ProceduralTextures.Cached(ProceduralTextures.Kind.Wood, new Color(0.9f, 0.75f, 0.55f), 0.1f), "Asta");
                        shaft.transform.SetParent(transform, false);
                        shaft.transform.localPosition = new Vector3(0f, 0f, -0.35f);
                        var tip = FxUtil.Primitive(PrimitiveType.Cube, transform.position, new Vector3(0.07f, 0.07f, 0.12f), glow, "Punta");
                        tip.transform.SetParent(transform, false);
                        tip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                        ParticleFx.Trail(transform, color, 0.12f, 30f);
                        break;
                    }
                case Look.Wave:
                    {
                        var w = FxUtil.Primitive(PrimitiveType.Cube, transform.position, new Vector3(2.4f, 0.12f, 0.35f), glow, "Onda");
                        w.transform.SetParent(transform, false);
                        var w2 = FxUtil.Primitive(PrimitiveType.Cube, transform.position, new Vector3(1.6f, 0.08f, 0.25f), OasisMaterials.Glow(Color.white, 2f), "Nucleo");
                        w2.transform.SetParent(transform, false);
                        w2.transform.localPosition = new Vector3(0f, 0f, 0.08f);
                        ParticleFx.Trail(transform, color, 0.4f, 25f);
                        break;
                    }
                case Look.Meteor:
                    {
                        FxUtil.Primitive(PrimitiveType.Sphere, transform.position, Vector3.one * 2.2f, glow, "Meteoro").transform.SetParent(transform, true);
                        FxUtil.Primitive(PrimitiveType.Sphere, transform.position, Vector3.one * 1.4f, OasisMaterials.Glow(Color.white, 2.5f), "Nucleo").transform.SetParent(transform, true);
                        ParticleFx.Trail(transform, color, 1.2f, 12f);
                        var l = gameObject.AddComponent<Light>();
                        l.color = color;
                        l.range = 14f;
                        l.intensity = 4f;
                        break;
                    }
            }
            if (look != Look.Meteor)
            {
                var l = gameObject.AddComponent<Light>();
                l.color = color;
                l.range = 3.5f;
                l.intensity = 2f;
                l.shadows = LightShadows.None;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (homing != null)
            {
                bool dead = homing is Minion m ? m.IsDead : homing is GuardianBoss b && b.IsDead;
                if (!dead)
                {
                    Vector3 to = (EnemyRegistry.Center(homing) - transform.position).normalized * vel.magnitude;
                    vel = Vector3.RotateTowards(vel, to, homingTurn * Mathf.Deg2Rad * dt, 0f);
                }
            }
            vel.y -= gravity * dt;
            Vector3 step = vel * dt;
            float dist = step.magnitude;

            int n = Physics.SphereCastNonAlloc(transform.position, radius, step.normalized, hits, dist, ~(1 << 2), QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, n, Comparer.Instance);
            for (int i = 0; i < n; i++)
            {
                var col = hits[i].collider;
                if (pc != null && col.transform.IsChildOf(pc.transform)) continue;
                var target = col.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    if (already.Contains(target)) continue;
                    already.Add(target);
                    Vector3 point = hits[i].point == Vector3.zero ? transform.position : hits[i].point;
                    pc.Damage(target, damage, point, color);
                    if (pierce > 0 && !(target is Destructible)) { pierce--; continue; }
                    Impact(point);
                    return;
                }
                Impact(hits[i].point == Vector3.zero ? transform.position : hits[i].point);
                return;
            }

            transform.position += step;
            if (vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(vel);
            remaining -= dist;
            if (remaining <= 0f) Impact(transform.position);
        }

        void Impact(Vector3 point)
        {
            onImpact?.Invoke(point);
            if (!OasisAssetLibrary.Vfx(l => l.hitVfx, point, Quaternion.identity, 0.3f, 2f))
                ParticleFx.Burst(point, color, 14, 4f, 0.2f, 0.35f);
            Destroy(gameObject);
        }

        class Comparer : IComparer<RaycastHit>
        {
            public static readonly Comparer Instance = new Comparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }

    /// <summary>Rayo zigzag entre dos puntos que parpadea y desaparece.</summary>
    public class LightningBolt : MonoBehaviour
    {
        LineRenderer line;
        Vector3 a, b;
        float t, life;

        public static void Spawn(Vector3 from, Vector3 to, Color color, float life = 0.3f, float width = 0.12f)
        {
            var go = new GameObject("FX_Rayo");
            var bolt = go.AddComponent<LightningBolt>();
            bolt.a = from;
            bolt.b = to;
            bolt.life = life;
            bolt.line = go.AddComponent<LineRenderer>();
            bolt.line.sharedMaterial = ParticleFx.Additive;
            bolt.line.positionCount = 10;
            bolt.line.startWidth = width;
            bolt.line.endWidth = width * 0.6f;
            bolt.line.startColor = Color.Lerp(color, Color.white, 0.4f);
            bolt.line.endColor = color;
            bolt.line.shadowCastingMode = ShadowCastingMode.Off;
            bolt.Rebuild();
        }

        void Rebuild()
        {
            Vector3 dir = b - a;
            Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            Vector3 up = Vector3.Cross(side, dir.normalized);
            for (int i = 0; i < 10; i++)
            {
                float k = i / 9f;
                float j = (i == 0 || i == 9) ? 0f : 0.35f;
                line.SetPosition(i, a + dir * k + side * UnityEngine.Random.Range(-j, j) + up * UnityEngine.Random.Range(-j, j));
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            if (Mathf.Repeat(t, 0.05f) < Time.deltaTime) Rebuild();
            float k = 1f - t / life;
            line.widthMultiplier = Mathf.Max(0f, k);
            if (t >= life) Destroy(gameObject);
        }
    }

    /// <summary>Número de daño flotante que sube y se desvanece.</summary>
    public class DamageNumber : MonoBehaviour
    {
        TextMesh tm;
        float t;
        Color baseColor;
        Vector3 drift;

        public static void Spawn(Vector3 pos, float amount, Color color, bool big = false)
        {
            var go = new GameObject("NumeroDano");
            go.transform.position = pos + UnityEngine.Random.insideUnitSphere * 0.3f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.text = Mathf.RoundToInt(amount).ToString();
            tm.fontSize = 64;
            tm.characterSize = big ? 0.035f : 0.024f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontStyle = FontStyle.Bold;
            var dn = go.AddComponent<DamageNumber>();
            dn.tm = tm;
            dn.baseColor = Color.Lerp(color, Color.white, 0.55f);
            tm.color = dn.baseColor;
            dn.drift = new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), 1.4f, 0f);
            go.transform.localScale = Vector3.zero;
            Tween.Scale(go.transform, 0f, 1f, 0.18f, Ease.OutBack);
        }

        void LateUpdate()
        {
            t += Time.deltaTime;
            transform.position += drift * Time.deltaTime;
            drift *= 0.95f;
            var cam = Camera.main;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
            var c = baseColor;
            c.a = Mathf.Clamp01(1.2f - t * 1.4f);
            tm.color = c;
            if (t > 0.9f)
            {
                Tween.StopAll(onTarget: transform);
                Destroy(gameObject);
            }
        }
    }
}
