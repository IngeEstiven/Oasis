using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Bastón Arcano (magia):
    ///  Ataque: orbes arcanos rápidos.
    ///  H1 Cadena de rayos: rayo que salta entre 4 enemigos.
    ///  H2 Nova de escarcha: explosión helada a tu alrededor que ralentiza.
    ///  Definitiva Meteoro arcano: un meteoro cae donde apuntas.
    /// </summary>
    public class StaffWeapon : Weapon
    {
        static readonly Color Arcane = new Color(0.35f, 0.8f, 1f);
        static readonly Color Ice = new Color(0.6f, 0.9f, 1f);
        static readonly Color Purple = new Color(0.65f, 0.35f, 1f);

        float nextShot;
        Transform gem;

        public StaffWeapon(PlayerCombat pc) : base(pc) { }

        public override string Name => "Bastón Arcano";
        public override Color Color => Arcane;
        public override string[] AbilityNames => new[] { "Cadena de rayos", "Nova de escarcha", "Meteoro arcano" };
        public override float[] Cooldowns => new[] { 6f, 10f };

        public override void BuildModel(Transform parent)
        {
            Model = new GameObject("Baston").transform;
            Model.SetParent(parent, false);
            var holder = new GameObject("Modelo").transform;
            holder.SetParent(Model, false);
            holder.localRotation = Quaternion.Euler(-25f, -8f, -12f);
            if (TryImported(l => l.staffModel, holder, 1.0f)) return;

            var wood = ProceduralTextures.Cached(ProceduralTextures.Kind.Wood, new Color(0.8f, 0.6f, 0.45f), 0.25f, 1f);
            var gold = OasisMaterials.Glow(new Color(1f, 0.8f, 0.35f), 1.2f);
            Part(holder, PrimitiveType.Cylinder, new Vector3(0f, -0.1f, 0f), new Vector3(0.04f, 0.5f, 0.04f), Vector3.zero, wood);
            Part(holder, PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.07f, 0.02f, 0.07f), Vector3.zero, gold);
            for (int i = 0; i < 3; i++)
                Part(holder, PrimitiveType.Cube, new Vector3(Mathf.Cos(i * 2.1f) * 0.06f, 0.47f, Mathf.Sin(i * 2.1f) * 0.06f),
                    new Vector3(0.018f, 0.16f, 0.018f), new Vector3(Mathf.Sin(i * 2.1f) * 20f, 0f, -Mathf.Cos(i * 2.1f) * 20f), gold);
            gem = Part(holder, PrimitiveType.Sphere, new Vector3(0f, 0.5f, 0f), Vector3.one * 0.09f, Vector3.zero, OasisMaterials.Glow(Arcane, 3f));
            var l = gem.gameObject.AddComponent<Light>();
            l.color = Arcane;
            l.range = 1.5f;
            l.intensity = 1.2f;
        }

        public override void Tick(float dt)
        {
            if (gem != null) gem.localScale = Vector3.one * (0.09f + Mathf.Sin(Time.time * 6f) * 0.008f);
        }

        public override void Primary(bool pressed, bool held)
        {
            if (!held || Time.time < nextShot) return;
            nextShot = Time.time + 0.22f;
            Vector3 origin = gem != null ? gem.position : pc.HandPosition;
            Vector3 target = pc.AimPoint(90f, out _);
            PlayerProjectile.Spawn(pc, origin, (target - origin).normalized * 45f, 12f, Arcane, PlayerProjectile.Look.Orb, 0.2f);
            if (!OasisAssetLibrary.Vfx(l => l.muzzleVfx, origin, pc.Cam.rotation, 0.5f, 1f))
                ParticleFx.Burst(origin, Arcane, 6, 1.5f, 0.12f, 0.2f);
            SynthAudio.Play(SynthAudio.Sound.Shoot, 0.35f, Random.Range(0.95f, 1.1f));
            GamepadFeedback.Rumble(0f, 0.15f, 0.05f);
            pc.Kick(0.04f, -6f);
        }

        public override bool Ability(int index)
        {
            return index == 0 ? ChainLightning() : FrostNova();
        }

        bool ChainLightning()
        {
            Vector3 origin = gem != null ? gem.position : pc.HandPosition;
            var first = EnemyRegistry.BestInCone(pc.Cam.position, pc.Cam.forward, 35f, 25f);
            if (first == null)
            {
                OasisHUD.Notify("Sin objetivo", "Apunta a un enemigo para lanzar la cadena de rayos", NotifyKind.Danger);
                return false;
            }

            var hitList = new List<Component> { first };
            Vector3 from = origin;
            Component currentTarget = first;
            for (int i = 0; i < 4 && currentTarget != null; i++)
            {
                Vector3 to = EnemyRegistry.Center(currentTarget);
                if (!OasisAssetLibrary.Vfx(l => l.lightningVfx, to, Quaternion.identity, 1f, 1.5f))
                    ParticleFx.Burst(to, Purple, 18, 5f, 0.18f, 0.35f);
                LightningBolt.Spawn(from, to, Purple, 0.35f, 0.14f);
                pc.Damage(currentTarget as IDamageable, i == 0 ? 32f : 24f, to, Purple);
                currentTarget.GetComponent<IStatusTarget>()?.ApplySlow(0.7f, 1f);

                // Siguiente: el más cercano no golpeado
                Component next = null;
                float best = 10f;
                foreach (var e in EnemyRegistry.Alive())
                {
                    if (hitList.Contains(e)) continue;
                    float d = Vector3.Distance(EnemyRegistry.Center(e), to);
                    if (d < best) { best = d; next = e; }
                }
                if (next != null) hitList.Add(next);
                from = to;
                currentTarget = next;
            }
            SynthAudio.Play(SynthAudio.Sound.Zap, 0.8f);
            ImpactFrame.Play(0.15f, Purple);
            pc.Kick(0.08f, -12f);
            return true;
        }

        bool FrostNova()
        {
            Vector3 c = pc.transform.position;
            int n = pc.DamageArea(c + Vector3.up, 7f, 30f, Ice, 0.4f, 3.5f);
            if (!OasisAssetLibrary.Vfx(l => l.frostVfx, c, Quaternion.identity, 1f, 3f))
            {
                ParticleFx.Ring(c, 7f, Ice, 90, 0.55f);
                ParticleFx.Burst(c + Vector3.up, Color.white, 40, 9f, 0.3f, 0.6f);
            }
            FxUtil.Shockwave(c, 7f, Ice, 0.4f);
            SynthAudio.Play(SynthAudio.Sound.Frost, 0.9f);
            ImpactFrame.Play(n > 0 ? 0.3f : 0.15f, Ice);
            return true;
        }

        public override bool Ultimate()
        {
            Vector3 target = pc.GroundAim(45f);
            FxUtil.Telegraph(target, 8f, 1.1f, OasisMaterials.Glow(Purple, 1.2f));
            Vector3 from = target + new Vector3(Random.Range(-8f, 8f), 32f, Random.Range(-8f, 8f));
            Vector3 vel = (target - from) / 1.1f;
            PlayerProjectile.Spawn(pc, from, vel, 0f, Purple, PlayerProjectile.Look.Meteor, 1f, 0f, vel.magnitude * 1.3f, 0, p =>
            {
                pc.DamageArea(p, 8f, 160f, Purple, 0.5f, 2f, 6f);
                FxUtil.BreakDestructibles(p, 8f);
                if (!OasisAssetLibrary.Vfx(l => l.meteorVfx, p, Quaternion.identity, 1.5f, 5f))
                {
                    ParticleFx.Burst(p + Vector3.up, Purple, 80, 16f, 0.6f, 0.9f);
                    ParticleFx.Burst(p + Vector3.up, Color.white, 40, 10f, 0.4f, 0.6f);
                    ParticleFx.Ring(p, 10f, Purple, 120, 0.7f);
                    ParticleFx.Dust(p, 6f, 40);
                }
                FxUtil.Shockwave(p, 8f, Purple, 0.6f);
                FxUtil.Debris(p, 18, null, 10f);
                SynthAudio.Play(SynthAudio.Sound.Explosion, 1f);
                ImpactFrame.Play(0.85f, Purple);
            });
            pc.Kick(0.1f, -20f);
            return true;
        }
    }
}
