using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Espada Solar (cuerpo a cuerpo):
    ///  Ataque: combo de 3 tajos (el tercero pega más fuerte).
    ///  H1 Tajo de viento: onda que atraviesa enemigos.
    ///  H2 Embestida: carga hacia delante con invulnerabilidad, golpeando lo que atraviesas.
    ///  Definitiva Juicio del Sol: giros que golpean alrededor y un pilar de luz final.
    /// </summary>
    public class SwordWeapon : Weapon
    {
        static readonly Color Sun = new Color(1f, 0.75f, 0.25f);

        float nextSwing, comboResetAt;
        int combo;
        Transform holder;
        bool dashing;
        float dashEnd;
        readonly HashSet<IDamageable> dashHits = new HashSet<IDamageable>();

        public SwordWeapon(PlayerCombat pc) : base(pc) { }

        public override string Name => "Espada Solar";
        public override Color Color => Sun;
        public override string[] AbilityNames => new[] { "Tajo de viento", "Embestida", "Juicio del Sol" };
        public override float[] Cooldowns => new[] { 5f, 7f };

        public override void BuildModel(Transform parent)
        {
            Model = new GameObject("Espada").transform;
            Model.SetParent(parent, false);
            holder = new GameObject("Modelo").transform;
            holder.SetParent(Model, false);
            holder.localPosition = new Vector3(0.02f, -0.02f, 0f);
            holder.localRotation = Quaternion.Euler(-35f, 0f, -20f);
            if (TryImported(l => l.swordModel, holder)) return;

            var metal = ProceduralTextures.Cached(ProceduralTextures.Kind.Metal, new Color(0.85f, 0.87f, 0.92f), 0.85f, 1f, 0.9f);
            var leather = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, new Color(0.35f, 0.18f, 0.1f), 0.2f, 2f);
            var gold = OasisMaterials.Glow(Sun, 1.3f);
            Part(holder, PrimitiveType.Cube, new Vector3(0f, -0.1f, 0f), new Vector3(0.035f, 0.17f, 0.035f), Vector3.zero, leather);
            Part(holder, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.2f, 0.035f, 0.05f), Vector3.zero, gold);
            Part(holder, PrimitiveType.Sphere, new Vector3(0f, -0.2f, 0f), Vector3.one * 0.05f, Vector3.zero, gold);
            Part(holder, PrimitiveType.Cube, new Vector3(0f, 0.4f, 0f), new Vector3(0.06f, 0.75f, 0.012f), Vector3.zero, metal);
            Part(holder, PrimitiveType.Cube, new Vector3(0f, 0.4f, 0f), new Vector3(0.012f, 0.72f, 0.016f), Vector3.zero, OasisMaterials.Glow(Sun, 2f));
            Part(holder, PrimitiveType.Cube, new Vector3(0f, 0.8f, 0f), new Vector3(0.042f, 0.06f, 0.012f), new Vector3(0f, 0f, 45f), metal);
        }

        public override void Tick(float dt)
        {
            if (Time.time > comboResetAt) combo = 0;

            if (dashing)
            {
                Vector3 c = pc.transform.position + Vector3.up;
                foreach (var col in Physics.OverlapSphere(c, 2.2f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    if (col.transform.IsChildOf(pc.transform)) continue;
                    var d = col.GetComponentInParent<IDamageable>();
                    if (d == null || !dashHits.Add(d)) continue;
                    pc.Damage(d, 35f, col.bounds.center, Sun);
                    if (col.GetComponentInParent<Minion>() is Minion m) m.Knock(pc.transform.forward * 6f + Vector3.up * 5f);
                }
                if (Time.time > dashEnd) dashing = false;
            }
        }

        public override void Primary(bool pressed, bool held)
        {
            if (!held || Time.time < nextSwing) return;
            bool finisher = combo == 2;
            nextSwing = Time.time + (finisher ? 0.6f : 0.38f);
            comboResetAt = Time.time + 1.1f;

            int hits = pc.DamageCone(3.4f, 110f, finisher ? 38f : 22f, Sun, finisher ? 5f : 1.5f);
            SwingAnim(combo);
            SlashFx(combo);
            SynthAudio.Play(SynthAudio.Sound.Slash, 0.7f, finisher ? 0.8f : Random.Range(1f, 1.15f));
            if (hits > 0)
            {
                GameTime.Hitstop(finisher ? 0.08f : 0.04f, 0.05f);
                GamepadFeedback.Rumble(0.3f, 0.5f, 0.1f);
                if (finisher) CameraShake.ShakeMain(0.25f);
            }
            combo = (combo + 1) % 3;
        }

        void SwingAnim(int step)
        {
            float dir = step == 1 ? -1f : 1f;
            Tween.StopAll(onTarget: holder);
            Vector3 start = new Vector3(-35f, 0f, -20f);
            Vector3 wind = new Vector3(-60f, 30f * dir, 40f * dir);
            Vector3 end = new Vector3(20f, -40f * dir, -60f * dir);
            if (step == 2) { wind = new Vector3(-110f, 0f, 0f); end = new Vector3(40f, 0f, 0f); }
            holder.localRotation = Quaternion.Euler(wind);
            Tween.LocalRotation(holder, Quaternion.Euler(end), 0.12f, Ease.OutQuad);
            Tween.LocalRotation(holder, Quaternion.Euler(start), 0.25f, Ease.OutCubic, startDelay: 0.14f);
        }

        void SlashFx(int step)
        {
            Vector3 c = pc.Cam.position + pc.Cam.forward * 1.6f - Vector3.up * 0.2f;
            if (OasisAssetLibrary.Vfx(l => l.slashVfx, c, pc.Cam.rotation * Quaternion.Euler(0f, 0f, step == 1 ? 180f : 0f), 1f, 1f)) return;
            // Arco de chispas delante de la cámara
            var right = pc.Cam.right;
            var up = pc.Cam.up;
            var fwd = pc.Cam.forward;
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Lerp(-55f, 55f, i / 8f) * Mathf.Deg2Rad;
                float tilt = step == 2 ? 0f : (step == 1 ? -0.4f : 0.4f);
                Vector3 p = pc.Cam.position + fwd * (1.5f + Mathf.Cos(a) * 0.6f) + right * Mathf.Sin(a) * 1.6f + up * (Mathf.Sin(a) * tilt - 0.15f);
                if (step == 2) p = pc.Cam.position + fwd * (1.5f + Mathf.Cos(a) * 0.6f) + up * Mathf.Sin(a) * 1.2f;
                ParticleFx.Burst(p, Sun, 3, 0.6f, 0.22f, 0.22f);
            }
        }

        public override bool Ability(int index)
        {
            if (index == 0)
            {
                Vector3 origin = pc.Cam.position + pc.Cam.forward * 1f - Vector3.up * 0.3f;
                Vector3 dir = pc.Cam.forward;
                PlayerProjectile.Spawn(pc, origin, dir * 30f, 40f, Sun, PlayerProjectile.Look.Wave, 0.6f, 0f, 28f, 8);
                SwingAnim(2);
                SynthAudio.Play(SynthAudio.Sound.Whoosh, 0.9f);
                SynthAudio.Play(SynthAudio.Sound.Slash, 0.6f, 0.7f);
                ImpactFrame.Play(0.12f, Sun);
                return true;
            }

            // Embestida
            Vector3 fwd = pc.Cam.forward;
            fwd.y = 0f;
            pc.Controller.Dash(fwd, 10f, 0.3f);
            dashing = true;
            dashEnd = Time.time + 0.35f;
            dashHits.Clear();
            var trail = ParticleFx.Trail(pc.transform, Sun, 0.5f, 20f);
            Object.Destroy(trail.gameObject, 0.6f);
            if (pc.Health != null) pc.Health.SetInvulnerable(0.35f);
            SynthAudio.Play(SynthAudio.Sound.Dash, 0.9f);
            CameraShake.ShakeMain(0.2f);
            SwingAnim(0);
            return true;
        }

        public override bool Ultimate()
        {
            pc.StartCoroutine(Judgement());
            return true;
        }

        System.Collections.IEnumerator Judgement()
        {
            if (pc.Health != null) pc.Health.SetInvulnerable(2.2f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 c = pc.transform.position;
                pc.DamageArea(c + Vector3.up, 5.5f, 26f, Sun, 1f, 0f, 3f);
                ParticleFx.Ring(c, 5.5f, Sun, 50, 0.35f);
                SwingAnim(i % 2);
                SynthAudio.Play(SynthAudio.Sound.Slash, 0.7f, 1f + i * 0.06f);
                CameraShake.ShakeMain(0.15f);
                yield return new WaitForSeconds(0.22f);
            }
            Vector3 p = pc.transform.position;
            if (!OasisAssetLibrary.Vfx(l => l.explosionVfx, p, Quaternion.identity, 1.5f, 4f))
            {
                ParticleFx.Pillar(p, Sun, 10f, 120, 1.5f);
                ParticleFx.Burst(p + Vector3.up, Color.white, 60, 14f, 0.4f, 0.8f);
            }
            FxUtil.Shockwave(p, 7f, Sun, 0.5f);
            pc.DamageArea(p + Vector3.up, 7f, 90f, Sun, 1f, 0f, 7f);
            FxUtil.BreakDestructibles(p, 7f);
            SynthAudio.Play(SynthAudio.Sound.Explosion, 1f, 1.2f);
            ImpactFrame.Play(0.8f, Sun);
        }
    }
}
