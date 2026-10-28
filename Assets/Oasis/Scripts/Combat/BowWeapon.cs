using PrimeTween;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Arco del Bosque (distancia):
    ///  Ataque: flechas potentes (cadencia lenta, mucho daño).
    ///  H1 Lluvia de flechas: zona donde caen flechas del cielo.
    ///  H2 Flecha explosiva.
    ///  Definitiva Tormenta de flechas: 3,5 s disparando flechas teledirigidas sin parar.
    /// </summary>
    public class BowWeapon : Weapon
    {
        static readonly Color Leaf = new Color(0.35f, 1f, 0.45f);
        static readonly Color Ember = new Color(1f, 0.45f, 0.1f);

        float nextShot, stormEnd, nextStormShot;
        Transform holder, nockedArrow;

        public BowWeapon(PlayerCombat pc) : base(pc) { }

        public override string Name => "Arco del Bosque";
        public override Color Color => Leaf;
        public override string[] AbilityNames => new[] { "Lluvia de flechas", "Flecha explosiva", "Tormenta de flechas" };
        public override float[] Cooldowns => new[] { 9f, 6f };

        public override void BuildModel(Transform parent)
        {
            Model = new GameObject("Arco").transform;
            Model.SetParent(parent, false);
            holder = new GameObject("Modelo").transform;
            holder.SetParent(Model, false);
            holder.localPosition = new Vector3(-0.2f, 0.05f, 0.05f);
            holder.localRotation = Quaternion.Euler(0f, -10f, 12f);
            if (TryImported(l => l.bowModel, holder, 0.95f)) return;

            var wood = ProceduralTextures.Cached(ProceduralTextures.Kind.Wood, new Color(0.75f, 0.55f, 0.35f), 0.3f, 1f);
            var leaf = OasisMaterials.Glow(Leaf, 1.4f);
            var stringMat = OasisMaterials.Lit(new Color(0.9f, 0.9f, 0.85f));
            const int segs = 11;
            Vector3 top = Vector3.zero, bottom = Vector3.zero;
            for (int i = 0; i < segs; i++)
            {
                float k = Mathf.Lerp(-1f, 1f, i / (float)(segs - 1));
                float y = k * 0.42f;
                float z = (1f - k * k) * 0.14f;
                float angle = Mathf.Atan2(-2f * k * 0.14f, 0.42f) * Mathf.Rad2Deg;
                Part(holder, PrimitiveType.Cube, new Vector3(0f, y, z), new Vector3(0.03f, 0.1f, 0.035f), new Vector3(angle, 0f, 0f),
                     i == segs / 2 ? leaf : wood);
                if (i == 0) bottom = new Vector3(0f, y, z);
                if (i == segs - 1) top = new Vector3(0f, y, z);
            }
            Part(holder, PrimitiveType.Cube, (top + bottom) * 0.5f - Vector3.forward * 0.02f, new Vector3(0.006f, 0.84f, 0.006f), Vector3.zero, stringMat);
            nockedArrow = Part(holder, PrimitiveType.Cube, new Vector3(0f, 0f, 0.15f), new Vector3(0.015f, 0.015f, 0.55f), Vector3.zero, wood);
            Part(nockedArrow, PrimitiveType.Cube, new Vector3(0f, 0f, 0.5f), new Vector3(2.5f, 2.5f, 0.15f), new Vector3(0f, 0f, 45f), leaf);
        }

        public override void Tick(float dt)
        {
            if (Time.time < stormEnd && Time.time >= nextStormShot)
            {
                nextStormShot = Time.time + 0.08f;
                var target = EnemyRegistry.BestInCone(pc.Cam.position, pc.Cam.forward, 45f, 70f);
                Vector3 origin = pc.HandPosition;
                Vector3 aim = target != null ? EnemyRegistry.Center(target) : pc.AimPoint(60f, out _);
                Vector3 dir = (aim - origin).normalized + Random.insideUnitSphere * 0.06f;
                PlayerProjectile.Spawn(pc, origin, dir.normalized * 55f, 12f, Leaf, PlayerProjectile.Look.Arrow, 0.15f, 2f, 70f, 0, null, target, 240f);
                SynthAudio.Play(SynthAudio.Sound.Arrow, 0.25f, Random.Range(1.1f, 1.3f));
                pc.Kick(0.02f, -3f);
            }
            if (nockedArrow != null) nockedArrow.gameObject.SetActive(Time.time >= nextShot - 0.2f);
        }

        public override void Primary(bool pressed, bool held)
        {
            if (!held || Time.time < nextShot || Time.time < stormEnd) return;
            nextShot = Time.time + 0.55f;
            Fire(30f, Leaf, null);
        }

        void Fire(float damage, Color color, System.Action<Vector3> onImpact)
        {
            Vector3 origin = pc.HandPosition;
            Vector3 target = pc.AimPoint(120f, out _);
            Vector3 dir = (target - origin).normalized;
            PlayerProjectile.Spawn(pc, origin, dir * 65f, damage, color, PlayerProjectile.Look.Arrow, 0.15f, 3f, 120f, 0, onImpact);
            SynthAudio.Play(SynthAudio.Sound.Arrow, 0.6f, Random.Range(0.95f, 1.05f));
            GamepadFeedback.Rumble(0f, 0.25f, 0.06f);
            pc.Kick(0.07f, -5f);
            if (holder != null)
            {
                Tween.StopAll(onTarget: holder);
                holder.localPosition = new Vector3(-0.2f, 0.05f, 0.0f);
                Tween.LocalPosition(holder, new Vector3(-0.2f, 0.05f, 0.05f), 0.3f, Ease.OutBack);
            }
        }

        public override bool Ability(int index)
        {
            if (index == 0)
            {
                Vector3 c = pc.GroundAim(40f);
                FxUtil.Telegraph(c, 6f, 0.5f, OasisMaterials.Glow(Leaf, 1f));
                pc.StartCoroutine(Rain(c));
                SynthAudio.Play(SynthAudio.Sound.Whoosh, 0.7f);
                pc.Kick(0.05f, -25f);
                return true;
            }
            Fire(25f, Ember, p =>
            {
                pc.DamageArea(p, 4.5f, 60f, Ember, 1f, 0f, 5f);
                FxUtil.BreakDestructibles(p, 4.5f);
                if (!OasisAssetLibrary.Vfx(l => l.explosionVfx, p, Quaternion.identity, 1f, 4f))
                {
                    ParticleFx.Burst(p, Ember, 50, 10f, 0.4f, 0.6f);
                    ParticleFx.Dust(p, 3f, 20);
                }
                FxUtil.Shockwave(p, 4.5f, Ember, 0.35f);
                SynthAudio.Play(SynthAudio.Sound.Explosion, 0.8f, 1.15f);
                ImpactFrame.Play(0.35f, Ember);
            });
            return true;
        }

        System.Collections.IEnumerator Rain(Vector3 center)
        {
            yield return new WaitForSeconds(0.45f);
            for (int i = 0; i < 20; i++)
            {
                Vector2 r = Random.insideUnitCircle * 6f;
                Vector3 target = center + new Vector3(r.x, 0f, r.y);
                Vector3 from = target + Vector3.up * 18f + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
                PlayerProjectile.Spawn(pc, from, (target - from).normalized * 45f, 14f, Leaf, PlayerProjectile.Look.Arrow, 0.25f, 0f, 30f);
                if (i % 3 == 0) SynthAudio.Play(SynthAudio.Sound.Arrow, 0.25f, 1.3f);
                yield return new WaitForSeconds(0.08f);
            }
        }

        public override bool Ultimate()
        {
            stormEnd = Time.time + 3.5f;
            nextStormShot = Time.time;
            ParticleFx.Pillar(pc.transform.position, Leaf, 4f, 60, 0.8f);
            ImpactFrame.Play(0.4f, Leaf);
            return true;
        }
    }
}
