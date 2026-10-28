using System;
using System.Collections;
using UnityEngine;

namespace Oasis
{
    /// <summary>Vida del jugador, muerte y reaparición.</summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        public float maxHealth = 100f;
        [Tooltip("Segundos sin recibir daño antes de empezar a regenerar.")]
        public float regenDelay = 6f;
        public float regenPerSecond = 8f;
        public float respawnDelay = 3.5f;

        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public float Normalized => Current / maxHealth;

        public event Action Died;
        public event Action Respawned;

        static readonly Color healthy = new Color(0.1f, 0.9f, 0.35f);
        static readonly Color critical = new Color(1f, 0.05f, 0.05f);

        OasisPlayerController ctrl;
        Vector3 spawnPos;
        Quaternion spawnRot;
        float lastHitTime = -999f;

        /// <summary>El jugador de la escena (para que enemigos y efectos lo encuentren rápido).</summary>
        public static PlayerHealth Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            ctrl = GetComponent<OasisPlayerController>();
            Current = maxHealth;
        }

        void Start()
        {
            spawnPos = transform.position;
            spawnRot = transform.rotation;
            RefreshFeedback();
        }

        void Update()
        {
            if (IsDead || Current >= maxHealth) return;
            if (Time.time - lastHitTime > regenDelay)
            {
                Current = Mathf.Min(maxHealth, Current + regenPerSecond * Time.deltaTime);
                RefreshFeedback();
            }
        }

        float invulnerableUntil;

        /// <summary>No recibe daño durante unos segundos (definitivas, embestida...).</summary>
        public void SetInvulnerable(float seconds)
        {
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
        }

        public bool Invulnerable => Time.time < invulnerableUntil;

        /// <summary>Mejora de cofre: más vida máxima (y te cura esa cantidad).</summary>
        public void AddMaxHealth(float amount)
        {
            maxHealth += amount;
            if (!IsDead) Current = Mathf.Min(maxHealth, Current + amount);
            RefreshFeedback();
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            RefreshFeedback();
        }

        /// <summary>Cambia el sitio donde reapareces al morir (por ejemplo al entrar a la biblioteca).</summary>
        public void SetCheckpoint(Vector3 position, Quaternion rotation)
        {
            spawnPos = position;
            spawnRot = rotation;
        }

        public void TakeDamage(float amount, Vector3 hitPoint, GameObject source)
        {
            if (IsDead) return;
            if (ctrl != null && ctrl.IsDodging) return; // la esquiva da invulnerabilidad
            if (Invulnerable) return;

            amount *= PlayerBuffs.DamageTaken;
            Current = Mathf.Max(0f, Current - amount);
            lastHitTime = Time.time;

            OasisHUD.Instance.FlashDamage(Mathf.Clamp01(amount / 35f));
            CameraShake.ShakeMain(0.25f + amount / 80f);
            GamepadFeedback.Rumble(0.7f, 1f, 0.3f);
            RefreshFeedback();

            if (Current <= 0f) StartCoroutine(DieRoutine());
        }

        IEnumerator DieRoutine()
        {
            IsDead = true;
            if (ctrl != null) ctrl.ControlsLocked = true;
            OasisHUD.Instance.ShowBanner("HAS CAÍDO", "Vuelves al último punto seguro...", respawnDelay);
            GamepadFeedback.Rumble(1f, 0.6f, 0.8f);
            Died?.Invoke();

            yield return new WaitForSeconds(respawnDelay);

            if (ctrl != null) ctrl.Teleport(spawnPos, spawnRot);
            else transform.SetPositionAndRotation(spawnPos, spawnRot);
            Current = maxHealth;
            IsDead = false;
            if (ctrl != null) ctrl.ControlsLocked = false;
            RefreshFeedback();
            Respawned?.Invoke();
        }

        void RefreshFeedback()
        {
            OasisHUD.Instance.SetPlayerHealth(Normalized);
            GamepadFeedback.SetLightBar(Color.Lerp(critical, healthy, Normalized));
        }
    }
}
