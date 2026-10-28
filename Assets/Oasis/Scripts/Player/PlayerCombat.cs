using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Sistema de armas del jugador. Cada arma tiene ataque normal, 2 habilidades y una definitiva.
    ///
    ///                    TECLADO / RATÓN        DUALSENSE
    ///  Ataque            Clic izquierdo         R2
    ///  Habilidad 1       Clic derecho           R1
    ///  Habilidad 2       F                      L2
    ///  Definitiva        R                      Cuadrado
    ///  Cambiar arma      1 / 2 / 3, rueda       Cruceta arriba
    ///
    /// La definitiva se carga haciendo daño.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [Tooltip("Daño necesario para cargar la definitiva.")]
        public float ultimateChargeDamage = 300f;

        public Weapon Current => weapons[current];
        public IReadOnlyList<Weapon> Weapons => weapons;
        public int CurrentIndex => current;
        public float UltimateCharge { get; private set; } // 0..1
        public Transform Cam => cam;
        public OasisPlayerController Controller => ctrl;
        public PlayerHealth Health => health;
        public OasisInput Input => input;

        /// <summary>Índice de la Espada del Razonamiento (se desbloquea solo 60 s al recogerla).</summary>
        public const int SwordIndex = 1;
        public const float SwordLifetime = 60f;
        public float SwordTimeLeft { get; private set; }
        public bool IsUnlocked(int i) => i != SwordIndex || SwordTimeLeft > 0f;

        Transform cam, viewRoot, sway;
        OasisInput input;
        OasisPlayerController ctrl;
        PlayerHealth health;
        Weapon[] weapons;
        float[][] cooldowns;
        int current;
        float bobT;
        Vector3 swayBase = new Vector3(0.3f, -0.32f, 0.55f);

        void Awake()
        {
            input = GetComponent<OasisInput>();
            ctrl = GetComponent<OasisPlayerController>();
            health = GetComponent<PlayerHealth>();
        }

        void Start()
        {
            cam = ctrl != null && ctrl.cameraPivot != null ? ctrl.cameraPivot : Camera.main.transform;

            viewRoot = new GameObject("Armas_1aPersona").transform;
            viewRoot.SetParent(cam, false);
            sway = new GameObject("Balanceo").transform;
            sway.SetParent(viewRoot, false);
            sway.localPosition = swayBase;

            weapons = new Weapon[] { new StaffWeapon(this), new SwordWeapon(this), new BowWeapon(this) };
            cooldowns = new float[weapons.Length][];
            for (int i = 0; i < weapons.Length; i++)
            {
                cooldowns[i] = new float[2];
                weapons[i].BuildModel(sway);
                weapons[i].Model.gameObject.SetActive(i == current);
            }
            OasisHUD.Instance.SetWeapon(this);
            if (PlayerUpgrades.GoldenWeapons) ApplyGoldenSkin();
        }

        void Update()
        {
            if (weapons == null) return;
            float dt = Time.deltaTime;
            float cdSpeed = PlayerBuffs.Cooldown;
            foreach (var cds in cooldowns)
                for (int k = 0; k < cds.Length; k++) cds[k] = Mathf.Max(0f, cds[k] - dt * cdSpeed);

            Bob(dt);
            OasisHUD.Instance.UpdateAbilities(this);

            if (GameTime.Frozen) return;
            if (ctrl != null && (ctrl.Paused || ctrl.ControlsLocked)) return;
            if (health != null && health.IsDead) return;

            // Espada del Razonamiento: dura exactamente 60 s (constante) y luego reaparece en otro sitio
            if (SwordTimeLeft > 0f)
            {
                SwordTimeLeft -= dt;
                if (SwordTimeLeft <= 0f) SwordExpired();
            }

            // Cambio de arma
            if (input.Weapon1.WasPressedThisFrame()) Equip(0);
            if (input.Weapon2.WasPressedThisFrame()) Equip(1);
            if (input.Weapon3.WasPressedThisFrame()) Equip(2);
            if (input.NextWeapon.WasPressedThisFrame()) Equip(NextUnlocked(1));
            float scroll = input.WeaponScroll.ReadValue<float>();
            if (scroll > 0.5f) Equip(NextUnlocked(1));
            else if (scroll < -0.5f) Equip(NextUnlocked(-1));

            // Pociones
            var inv = PlayerInventory.Instance;
            if (inv != null)
            {
                if (input.UsePotion.WasPressedThisFrame()) inv.UseSelectedPotion();
                if (input.NextPotion.WasPressedThisFrame()) inv.CyclePotion(1);
                if (input.PrevPotion.WasPressedThisFrame()) inv.CyclePotion(-1);
            }

            var w = Current;
            w.Tick(dt);
            w.Primary(input.Attack.WasPressedThisFrame(), input.Attack.IsPressed());

            if (input.Ability1.WasPressedThisFrame()) TryAbility(0);
            if (input.Ability2.WasPressedThisFrame()) TryAbility(1);
            if (input.Ultimate.WasPressedThisFrame())
            {
                if (UltimateCharge >= 1f)
                {
                    if (w.Ultimate())
                    {
                        UltimateCharge = 0f;
                        SynthAudio.Play(SynthAudio.Sound.Ultimate, 1f);
                        OasisHUD.Instance.ShowBanner(w.AbilityNames[2].ToUpperInvariant(), "", 1.2f);
                    }
                }
                else OasisHUD.Notify("Definitiva no lista", $"Carga: {Mathf.RoundToInt(UltimateCharge * 100f)}% — haz daño para cargarla", NotifyKind.Danger);
            }
        }

        void TryAbility(int i)
        {
            float cd = cooldowns[current][i];
            if (cd > 0f)
            {
                SynthAudio.Play(SynthAudio.Sound.Error, 0.25f, 1.6f);
                return;
            }
            if (Current.Ability(i)) cooldowns[current][i] = Current.Cooldowns[i];
        }

        public float CooldownRemaining(int weapon, int ability) => cooldowns[weapon][ability];

        /// <summary>Premio de cofre: definitiva lista al instante.</summary>
        public void FillUltimate() => UltimateCharge = 1f;

        /// <summary>Reliquia "Armas doradas": todas las armas pasan a ser de oro brillante.</summary>
        public void ApplyGoldenSkin()
        {
            if (weapons == null) return;
            var gold = OasisMaterials.CreateLit(new Color(1f, 0.78f, 0.3f), 0.9f);
            gold.SetFloat("_Metallic", 1f);
            var glow = OasisMaterials.Glow(new Color(1f, 0.85f, 0.4f), 2f);
            foreach (var w in weapons)
            {
                if (w.Model == null) continue;
                foreach (var r in w.Model.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = mats[i] != null && mats[i].IsKeywordEnabled("_EMISSION") ? glow : gold;
                    r.sharedMaterials = mats;
                }
            }
        }

        int NextUnlocked(int dir)
        {
            for (int k = 1; k <= weapons.Length; k++)
            {
                int i = ((current + dir * k) % weapons.Length + weapons.Length) % weapons.Length;
                if (IsUnlocked(i)) return i;
            }
            return current;
        }

        /// <summary>Al recoger la Espada del Razonamiento.</summary>
        public void GrantSword()
        {
            bool wasActive = SwordTimeLeft > 0f;
            SwordTimeLeft = SwordLifetime;
            if (!wasActive || current != SwordIndex) Equip(SwordIndex, true);
            OasisHUD.Notify("¡Espada del Razonamiento!", $"Dura exactamente {SwordLifetime:0} segundos", NotifyKind.Item);
        }

        void SwordExpired()
        {
            SwordTimeLeft = 0f;
            if (current == SwordIndex) Equip(0, true);
            OasisHUD.Notify("La espada se desvaneció", "Reaparecerá en otro punto del mapa (busca el rayo dorado)", NotifyKind.Info);
            ReasoningSword.RespawnElsewhere(transform.position);
        }

        public void Equip(int index) => Equip(index, false);

        void Equip(int index, bool force)
        {
            if (index < 0 || index >= weapons.Length) return;
            if (!IsUnlocked(index))
            {
                OasisHUD.Notify("Espada bloqueada", "Recoge la Espada del Razonamiento (rayo dorado) para usarla 60 s", NotifyKind.Danger);
                return;
            }
            if (index == current && !force) return;
            if (index == current) { OasisHUD.Instance.SetWeapon(this); return; }
            weapons[current].Model.gameObject.SetActive(false);
            current = index;
            var m = weapons[current].Model;
            m.gameObject.SetActive(true);
            Juice.PopIn(m, 1f, 0.3f);
            SynthAudio.Play(SynthAudio.Sound.Switch, 0.6f);
            OasisHUD.Instance.SetWeapon(this);
        }

        void Bob(float dt)
        {
            if (sway == null) return;
            float speed = ctrl != null ? new Vector2(ctrl.Velocity.x, ctrl.Velocity.z).magnitude : 0f;
            float k = Mathf.Clamp01(speed / 7f);
            bobT += dt * Mathf.Lerp(2f, 11f, k);
            Vector3 target = swayBase + new Vector3(Mathf.Cos(bobT * 0.5f) * 0.012f * k, Mathf.Abs(Mathf.Sin(bobT)) * -0.018f * k, 0f);
            sway.localPosition = Vector3.Lerp(sway.localPosition, target, 1f - Mathf.Exp(-12f * dt));
        }

        // ------------------------------------------------------------------
        // Herramientas para las armas

        public Vector3 HandPosition => cam.position + cam.forward * 0.7f + cam.right * 0.28f - cam.up * 0.22f;

        /// <summary>Punto al que apunta la mira (pared, enemigo o lejos).</summary>
        public Vector3 AimPoint(float range, out bool hitSomething)
        {
            if (Physics.Raycast(cam.position, cam.forward, out var hit, range, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
            {
                hitSomething = true;
                return hit.point;
            }
            hitSomething = false;
            return cam.position + cam.forward * range;
        }

        /// <summary>Punto en el suelo donde apuntas (para meteoros, lluvia de flechas...).</summary>
        public Vector3 GroundAim(float range)
        {
            Vector3 p = AimPoint(range, out _);
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var g, 30f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return g.point;
            return p;
        }

        /// <summary>Aplica daño con los potenciadores, número flotante y carga de definitiva.</summary>
        public void Damage(IDamageable target, float amount, Vector3 point, Color color, bool big = false)
        {
            if (target == null || ReferenceEquals(target, health)) return;
            amount *= PlayerBuffs.Damage;
            target.TakeDamage(amount, point, gameObject);
            if (!(target is Destructible))
            {
                UltimateCharge = Mathf.Clamp01(UltimateCharge + amount / ultimateChargeDamage);
                DamageNumber.Spawn(point, amount, color, big || amount >= 50f);
                OasisHUD.Instance.HitMarker();
                SynthAudio.Play(SynthAudio.Sound.Hit, 0.35f, Random.Range(0.9f, 1.15f));
            }
        }

        /// <summary>Daño en área. Devuelve cuántos enemigos golpeó.</summary>
        public int DamageArea(Vector3 center, float radius, float amount, Color color, float slow = 1f, float slowTime = 0f, float knockUp = 0f)
        {
            var done = new HashSet<IDamageable>();
            int count = 0;
            foreach (var col in Physics.OverlapSphere(center, radius, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (col.transform.IsChildOf(transform)) continue;
                var d = col.GetComponentInParent<IDamageable>();
                if (d == null || !done.Add(d)) continue;
                Damage(d, amount, col.bounds.center, color);
                if (!(d is Destructible)) count++;
                if (slowTime > 0f && col.GetComponentInParent<IStatusTarget>() is IStatusTarget st) st.ApplySlow(slow, slowTime);
                if (knockUp > 0f && col.GetComponentInParent<Minion>() is Minion m) m.Knock((col.transform.position - center).normalized * 4f + Vector3.up * knockUp);
            }
            return count;
        }

        /// <summary>Daño en cono delante del jugador (espadazos).</summary>
        public int DamageCone(float range, float angle, float amount, Color color, float knock = 0f)
        {
            var done = new HashSet<IDamageable>();
            int count = 0;
            Vector3 origin = transform.position + Vector3.up * 1f;
            Vector3 fwd = cam.forward;
            foreach (var col in Physics.OverlapSphere(origin + fwd * range * 0.5f, range, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (col.transform.IsChildOf(transform)) continue;
                var d = col.GetComponentInParent<IDamageable>();
                if (d == null || !done.Add(d)) continue;
                Vector3 c = col.ClosestPoint(origin);
                Vector3 to = c - origin;
                if (to.magnitude > range + 0.5f) continue;
                if (to.sqrMagnitude > 0.25f && Vector3.Angle(fwd, to) > angle * 0.5f) continue;
                Damage(d, amount, c + Vector3.up * 0.3f, color);
                if (!(d is Destructible)) count++;
                if (knock > 0f && col.GetComponentInParent<Minion>() is Minion m) m.Knock(fwd * knock + Vector3.up * 2f);
            }
            return count;
        }

        /// <summary>Retroceso del modelo del arma (sensación de disparo/golpe).</summary>
        public void Kick(float back = 0.06f, float pitch = -8f)
        {
            if (sway == null) return;
            sway.localPosition += new Vector3(0f, 0.01f, -back);
            Current.Model.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            Juice.Value(Current.Model, 1f, 0f, 0.25f, (m, v) => m.localRotation = Quaternion.Euler(pitch * v, 0f, 0f));
        }
    }
}
