using UnityEngine;

namespace Oasis
{
    /// <summary>Efectos temporales de las pociones sobre el jugador.</summary>
    public class PlayerBuffs : MonoBehaviour
    {
        public static PlayerBuffs Instance { get; private set; }

        readonly float[] until = new float[PotionInfo.All.Length];

        public float DamageMultiplier => Active(PotionType.Fuerza) ? 1.5f : 1f;
        public float SpeedMultiplier => Active(PotionType.Velocidad) ? 1.35f : 1f;
        public float DamageTakenMultiplier => Active(PotionType.Escudo) ? 0.5f : 1f;
        public float CooldownSpeed => Active(PotionType.Enfoque) ? 2f : 1f;

        public static float Damage => (Instance != null ? Instance.DamageMultiplier : 1f) * PlayerUpgrades.DamageMult;
        public static float Speed => Instance != null ? Instance.SpeedMultiplier : 1f;
        public static float DamageTaken => Instance != null ? Instance.DamageTakenMultiplier : 1f;
        public static float Cooldown => (Instance != null ? Instance.CooldownSpeed : 1f) * PlayerUpgrades.CooldownSpeed;

        void Awake() => Instance = this;

        public bool Active(PotionType t) => Time.time < until[(int)t];
        public float Remaining(PotionType t) => Mathf.Max(0f, until[(int)t] - Time.time);

        public void Drink(PotionType t)
        {
            var hp = GetComponent<PlayerHealth>();
            Color c = PotionInfo.Tint(t);
            if (t == PotionType.Vida)
            {
                if (hp != null) hp.Heal(60f);
                SynthAudio.Play(SynthAudio.Sound.Heal, 0.8f);
            }
            else
            {
                until[(int)t] = Time.time + PotionInfo.Duration(t);
                SynthAudio.Play(SynthAudio.Sound.Buff, 0.7f);
            }
            SynthAudio.Play(SynthAudio.Sound.Drink, 0.6f);

            int ti = (int)t;
            OasisAssetLibrary.Vfx(l => l.potionVfx != null && ti < l.potionVfx.Length ? l.potionVfx[ti] : null, transform.position, Quaternion.identity, 0.5f, 3f);
            if (!OasisAssetLibrary.VfxOn(l => t == PotionType.Vida ? l.healVfx : l.buffVfx, transform, 1f, 3f))
                ParticleFx.Pillar(transform.position, c, 3f, 50, 0.7f);
            OasisHUD.Instance.ImpactFlash(0.25f, c);
            OasisHUD.Notify(PotionInfo.Name(t), PotionInfo.Effect(t), NotifyKind.Item);
            GamepadFeedback.Rumble(0.2f, 0.4f, 0.25f);
        }

        void Update()
        {
            OasisHUD.Instance.SetBuffs(this);
        }
    }
}
