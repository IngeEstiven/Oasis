using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using Random = UnityEngine.Random;

namespace Oasis
{
    /// <summary>
    /// Jefe guardián: golem de piedra que vigila la puerta. Tiene 3 fases.
    ///
    /// FASE I   (100%-66%): golpe sísmico, lanza rocas, salto devastador si no te alcanza.
    /// FASE II  (66%-33%):  invoca 3 brutos (escudo mientras vivan), púas de tierra en línea,
    ///                      anillo expansivo tras cada golpe, salta más seguido.
    /// FASE III (33%-0%):   invoca brutos + honderos, más rápido, lluvia de rocas, 3 líneas de púas,
    ///                      lanza 3 rocas y vuelve a invocar si quedan pocos esbirros.
    ///
    /// Anti-trabas: usa NavMesh para rodear edificios, atraviesa y rompe vallas/props, y si detecta
    /// que está atascado o que no puede llegar hasta ti, salta encima tuyo.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class GuardianBoss : MonoBehaviour, IDamageable, IStatusTarget
    {
        enum State { Dormant, Awakening, Chasing, Slam, Throw, Leap, Spikes, RockRain, Summon, PhaseShift, Returning, Dead }

        [Header("General")]
        public string bossName = "Golem Guardián del Templo";
        public float maxHealth = 800f;
        [Tooltip("Multiplicador de daño mientras tenga esbirros vivos (0.3 = recibe solo el 30%).")]
        public float shieldDamageMultiplier = 0.5f;

        [Header("Zona de guardia")]
        public float aggroRadius = 16f;
        public float leashRadius = 45f;

        [Header("Movimiento")]
        public float walkSpeed = 3.1f;
        public float phase3SpeedMultiplier = 1.35f;
        public float turnSpeed = 120f;

        [Header("Golpe sísmico")]
        public float slamRange = 5.5f;
        public float slamRadius = 7f;
        public float slamDamage = 24f;
        public float slamWindup = 1.2f;
        public float slamRecovery = 1.1f;
        public float slamCooldown = 3.2f;
        public float slamKnockback = 14f;

        [Header("Anillo expansivo (fase II+, salta para esquivarlo)")]
        public float ringSpeed = 10f;
        public float ringRadius = 22f;
        public float ringDamage = 14f;

        [Header("Lanzar rocas")]
        public float throwMinRange = 9f;
        public float throwMaxRange = 34f;
        public float throwDamage = 17f;
        public float throwWindup = 1.0f;
        public float throwCooldown = 5.5f;
        public float rockFlightTime = 1.1f;
        public float rockRadius = 3f;

        [Header("Salto devastador")]
        public float leapDamage = 28f;
        public float leapRadius = 7f;
        public float leapCooldown = 11f;
        public float leapMaxRange = 40f;

        [Header("Púas de tierra (fase II+)")]
        public float spikeDamage = 17f;
        public float spikeCooldown = 10f;
        public float spikeRange = 26f;

        [Header("Lluvia de rocas (fase III)")]
        public int rainCount = 12;
        public float rainDamage = 14f;
        public float rainCooldown = 20f;

        [Header("Esbirros")]
        public int phase2Brutos = 2;
        public int phase3Brutos = 2;
        public int phase3Honderos = 1;
        public float summonCooldown = 28f;

        [Header("Puertas y eventos")]
        [Tooltip("Puertas de Sun Temple que se bloquean mientras el jefe viva.")]
        public SunTemple.Door[] doorsToUnlock;
        public UnityEvent onAwaken;
        public UnityEvent onDefeated;

        [Header("Aspecto")]
        public Material stoneMaterial;
        public Material dangerMaterial;
        public Color calmGlow = new Color(0.25f, 0.8f, 1f);
        public Color rageGlow = new Color(1f, 0.3f, 0.05f);
        public Color shieldGlow = new Color(0.7f, 0.85f, 1f);

        public float Health { get; private set; }
        public bool IsDead => state == State.Dead;
        public int Phase => phase;
        public bool Shielded => phase >= 2 && minions.Count > 0;

        State state = State.Dormant;
        float stateTime, verticalVel;
        float slamCd, throwCd, leapCd, spikeCd, rainCd, summonCd, globalCd, lastLeapTime = -99f;
        bool actionFired, hasBeenAwake, invulnerable, lastShield;
        int phase = 1, pendingPhase = 1, stuckCount;
        float unreachableTime, stuckCheckTime;
        Vector3 stuckCheckPos;
        bool wantMove;
        Vector3 guardPoint, playerVel, lastPlayerPos, slamCenter;
        Vector3 leapFrom, leapTo;
        float leapDuration, leapPeak;
        float guardYaw;
        GameObject heldRock, dangerDisc;
        Action castAction;
        float castTime;

        readonly List<Minion> minions = new List<Minion>();
        CharacterController cc;
        GolemRig rig;
        NavSteer nav;
        PlayerHealth player;
        OasisPlayerController playerCtrl;

        float Speed => walkSpeed * (phase >= 3 ? phase3SpeedMultiplier : 1f);
        Color GlowColor => Shielded ? shieldGlow : (phase >= 3 ? rageGlow : calmGlow);
        Material DangerMat => dangerMaterial != null ? dangerMaterial : OasisMaterials.Glow(new Color(1f, 0.1f, 0.05f), 1.5f);

        // ------------------------------------------------------------------

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            rig = GetComponentInChildren<GolemRig>();
            guardPoint = transform.position;
            guardYaw = transform.eulerAngles.y;
            Health = maxHealth;
            nav = new NavSteer(true);
            if (GetComponent<BossArena>() == null) gameObject.AddComponent<BossArena>();
        }

        void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                player = p.GetComponent<PlayerHealth>();
                if (player == null) player = p.AddComponent<PlayerHealth>();
                playerCtrl = p.GetComponent<OasisPlayerController>();
                player.Died += OnPlayerDied;
                lastPlayerPos = p.transform.position;
            }
            else Debug.LogWarning("GuardianBoss: no hay ningún objeto con la etiqueta Player en la escena.", this);

            if (doorsToUnlock != null)
                foreach (var d in doorsToUnlock)
                    if (d != null) d.IsLocked = true;

            rig.SetGlow(calmGlow, 0.6f);
            rig.Footstep += OnFootstep;

            dangerDisc = FxUtil.Primitive(PrimitiveType.Cylinder, transform.position, Vector3.zero, DangerMat, "ZonaDePeligro");
            dangerDisc.SetActive(false);
        }

        void OnDestroy()
        {
            if (player != null) player.Died -= OnPlayerDied;
            if (dangerDisc != null) Destroy(dangerDisc);
        }

        // ------------------------------------------------------------------

        void Update()
        {
            if (state == State.Dead) return;

            float dt = Time.deltaTime;
            stateTime += dt;
            slamCd -= dt; throwCd -= dt; leapCd -= dt; spikeCd -= dt; rainCd -= dt; summonCd -= dt; globalCd -= dt;

            minions.RemoveAll(m => m == null || m.IsDead);
            RefreshShield();

            bool playerOk = player != null && !player.IsDead;
            Vector3 toPlayer = Vector3.zero;
            float dist = float.MaxValue;
            if (player != null)
            {
                Vector3 pp = player.transform.position;
                if (dt > 0f) playerVel = Vector3.Lerp(playerVel, (pp - lastPlayerPos) / dt, 0.15f);
                lastPlayerPos = pp;
                toPlayer = Flat(pp - transform.position);
                dist = toPlayer.magnitude;
            }

            switch (state)
            {
                case State.Dormant:
                    rig.walk = 0f;
                    TurnTowardsYaw(guardYaw, dt);
                    if (playerOk && dist < aggroRadius) Enter(hasBeenAwake ? State.Chasing : State.Awakening);
                    break;

                case State.Awakening:
                    rig.walk = 0f;
                    TurnTowards(toPlayer, dt);
                    if (stateTime >= 2.2f) Enter(State.Chasing);
                    break;

                case State.Chasing: ChaseUpdate(playerOk, toPlayer, dist, dt); break;
                case State.Slam: SlamUpdate(toPlayer, dt); break;
                case State.Throw: ThrowUpdate(toPlayer, dt); break;
                case State.Leap: LeapUpdate(dt); break;
                case State.Spikes:
                case State.RockRain:
                case State.Summon: CastUpdate(toPlayer, dt); break;
                case State.PhaseShift: PhaseShiftUpdate(); break;
                case State.Returning: ReturnUpdate(playerOk, dist, dt); break;
            }

            if (state != State.Leap) ApplyGravity(dt);
        }

        // ------------------------------------------------------------------
        // Persecución y elección de habilidades

        void ChaseUpdate(bool playerOk, Vector3 toPlayer, float dist, float dt)
        {
            if (!playerOk || PlayerBeyondLeash()) { Enter(State.Returning); return; }
            if (pendingPhase > phase) { Enter(State.PhaseShift); return; }

            Vector3 steer = nav.Steer(transform.position, player.transform.position);
            bool reachable = nav.Status == NavMeshPathStatus.PathComplete;
            unreachableTime = reachable ? 0f : unreachableTime + dt;

            // ¿Está atascado? (quiere moverse pero casi no avanza)
            if (Time.time - stuckCheckTime > 1.5f)
            {
                float moved = Flat(transform.position - stuckCheckPos).magnitude;
                stuckCount = wantMove && moved < 1f ? stuckCount + 1 : 0;
                stuckCheckPos = transform.position;
                stuckCheckTime = Time.time;
            }

            if (globalCd <= 0f && ChooseAbility(dist)) return;

            bool close = dist <= slamRange * 0.7f;
            TurnTowards(close || dist < 8f ? toPlayer : steer, dt);
            if (!close)
            {
                MoveDir(steer, Speed, dt);
                wantMove = true;
            }
            else
            {
                rig.walk = 0f;
                wantMove = false;
            }
        }

        bool ChooseAbility(float dist)
        {
            bool blocked = stuckCount >= 1 || unreachableTime > 1.5f;
            if (blocked)
            {
                bool forced = stuckCount >= 2 || unreachableTime > 4f;
                if ((leapCd <= 0f || forced) && Time.time - lastLeapTime > 3f && TryStartLeap()) return true;
                if (throwCd <= 0f) { Enter(State.Throw); return true; }
                if (phase >= 2 && spikeCd <= 0f) { StartCast(State.Spikes, 0.75f, () => StartCoroutine(SpikeLines())); return true; }
            }

            if (dist <= slamRange && slamCd <= 0f) { Enter(State.Slam); return true; }
            if (phase >= 3 && rainCd <= 0f && dist <= 35f) { StartCast(State.RockRain, 1.2f, () => StartCoroutine(RockRain())); return true; }
            if (phase >= 3 && summonCd <= 0f && minions.Count < 3) { StartCast(State.Summon, 1.0f, () => SummonWave(2, 1)); return true; }
            if (phase >= 2 && spikeCd <= 0f && dist >= 6f && dist <= spikeRange) { StartCast(State.Spikes, 0.75f, () => StartCoroutine(SpikeLines())); return true; }
            if (phase >= 2 && leapCd <= 0f && dist >= 12f && dist <= leapMaxRange && TryStartLeap()) return true;
            if (dist >= throwMinRange && dist <= throwMaxRange && throwCd <= 0f) { Enter(State.Throw); return true; }
            return false;
        }

        void EndAbility()
        {
            globalCd = phase >= 3 ? 0.3f : 0.7f;
            Enter(State.Chasing);
        }

        // ------------------------------------------------------------------
        // Cambio de estado

        void Enter(State next)
        {
            if (state == State.Slam || state == State.Throw)
            {
                dangerDisc.SetActive(false);
                if (heldRock != null) Destroy(heldRock);
            }
            if (state == State.Leap && !cc.enabled) cc.enabled = true;
            invulnerable = false;

            state = next;
            stateTime = 0f;
            actionFired = false;

            switch (next)
            {
                case State.Dormant:
                    rig.SetPose(0f, 0f, 0f);
                    rig.SetGlow(calmGlow, 0.6f);
                    OasisHUD.Instance.SetBossVisible(false);
                    break;

                case State.Awakening:
                    hasBeenAwake = true;
                    rig.SetPose(-150f, -150f, -14f, 4f);
                    rig.SetGlow(GlowColor, 4f);
                    ShowBossHud();
                    OasisHUD.Instance.ShowBanner("EL GUARDIÁN DESPIERTA", bossName, 2.5f);
                    CameraShake.ShakeMain(0.5f);
                    GamepadFeedback.Rumble(0.8f, 0.4f, 1.2f);
                    onAwaken?.Invoke();
                    MusicPlayer.Play(l => l.bossMusic);
                    break;

                case State.Chasing:
                    MusicPlayer.Play(l => l.bossMusic);
                    rig.SetPose(0f, 0f, 6f);
                    rig.SetGlow(GlowColor, phase >= 3 ? 4f : 2.5f);
                    stuckCheckPos = transform.position;
                    stuckCheckTime = Time.time;
                    ShowBossHud();
                    break;

                case State.Slam:
                    rig.walk = 0f;
                    rig.SetPose(-165f, -165f, -12f, 5f);
                    rig.SetGlow(rageGlow, 5f);
                    slamCenter = transform.position + transform.forward * 2.5f;
                    dangerDisc.SetActive(true);
                    dangerDisc.transform.position = GroundPoint(slamCenter) + Vector3.up * 0.06f;
                    dangerDisc.transform.localScale = new Vector3(0.1f, 0.02f, 0.1f);
                    break;

                case State.Throw:
                    rig.walk = 0f;
                    rig.SetPose(0f, -170f, -8f, 6f);
                    throwCd = throwCooldown * (phase >= 3 ? 0.6f : 1f);
                    if (rig.rockSocket != null)
                    {
                        heldRock = FxUtil.Primitive(PrimitiveType.Cube, rig.rockSocket.position, new Vector3(1.2f, 1f, 1.1f),
                            stoneMaterial != null ? stoneMaterial : OasisMaterials.Lit(new Color(0.42f, 0.4f, 0.37f)), "RocaEnMano");
                        heldRock.transform.SetParent(rig.rockSocket, true);
                    }
                    break;

                case State.Leap:
                    rig.walk = 0f;
                    rig.SetPose(35f, 35f, 28f, 8f); // se agacha
                    rig.SetGlow(rageGlow, 5f);
                    lastLeapTime = Time.time;
                    leapCd = leapCooldown * (phase >= 3 ? 0.7f : 1f);
                    stuckCount = 0;
                    unreachableTime = 0f;
                    FxUtil.Telegraph(leapTo, leapRadius, 0.55f + EstimateLeapTime(), DangerMat);
                    break;

                case State.Spikes:
                case State.RockRain:
                case State.Summon:
                    rig.walk = 0f;
                    rig.SetPose(-160f, -160f, -14f, 5f);
                    rig.SetGlow(rageGlow, 4f);
                    break;

                case State.PhaseShift:
                    rig.walk = 0f;
                    ImpactFrame.Play(0.5f, new Color(1f, 0.5f, 0.3f));
                    invulnerable = true;
                    phase = pendingPhase;
                    rig.SetPose(-140f, -140f, -20f, 4f);
                    rig.SetGlow(rageGlow, 6f);
                    CameraShake.ShakeMain(0.7f);
                    GamepadFeedback.Rumble(1f, 0.6f, 1.5f);
                    if (phase == 2)
                        OasisHUD.Instance.ShowBanner("FASE II", "El guardián llama a sus esbirros", 2.5f);
                    else
                        OasisHUD.Instance.ShowBanner("FASE III", "¡El guardián se enfurece!", 2.5f);
                    ShowBossHud();
                    break;

                case State.Returning:
                    rig.SetPose(0f, 0f, 0f);
                    MusicPlayer.Stop();
                    ResetFight();
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Golpe sísmico

        void SlamUpdate(Vector3 toPlayer, float dt)
        {
            float windup = slamWindup * (phase >= 3 ? 0.7f : 1f);

            if (!actionFired)
            {
                TurnTowards(toPlayer, dt, 0.35f);
                slamCenter = transform.position + transform.forward * 2.5f;
                float t = Mathf.Clamp01(stateTime / windup);
                float d = slamRadius * 2f * Mathf.Lerp(0.3f, 1f, t) * (1f + Mathf.Sin(stateTime * 25f) * 0.04f);
                dangerDisc.transform.position = GroundPoint(slamCenter) + Vector3.up * 0.06f;
                dangerDisc.transform.localScale = new Vector3(d, 0.02f, d);

                if (stateTime >= windup)
                {
                    actionFired = true;
                    dangerDisc.SetActive(false);
                    rig.SetPose(-75f, -75f, 32f, 30f);
                    GroundImpact(GroundPoint(slamCenter), slamRadius, slamDamage, slamKnockback);
                    if (phase >= 2) ShockRing.Spawn(GroundPoint(slamCenter), ringSpeed, ringRadius, ringDamage, rageGlow);
                }
            }
            else if (stateTime >= windup + 0.35f)
            {
                rig.SetPose(-40f, -40f, 18f, 3f); // ventana para castigarlo
                if (stateTime >= windup + slamRecovery * (phase >= 3 ? 0.7f : 1f))
                {
                    slamCd = slamCooldown * (phase >= 3 ? 0.6f : 1f);
                    EndAbility();
                }
            }
        }

        void GroundImpact(Vector3 ground, float radius, float damage, float knockback)
        {
            FxUtil.Shockwave(ground, radius, rageGlow, 0.5f);
            FxUtil.Debris(ground, 14, stoneMaterial, 9f);
            if (!OasisAssetLibrary.Vfx(l => l.bossSlamVfx, ground, Quaternion.identity, radius / 4f, 4f))
            {
                ParticleFx.Dust(ground, radius, 45);
                ParticleFx.Ring(ground, radius, rageGlow, 70, 0.5f);
            }
            FxUtil.BreakDestructibles(ground, radius);

            if (player != null && !player.IsDead)
            {
                Vector3 pp = player.transform.position;
                float horiz = Flat(pp - ground).magnitude;
                bool onGround = pp.y - ground.y < 0.9f; // si saltas a tiempo, la onda pasa por debajo
                if (horiz <= radius && onGround)
                {
                    bool wasDodging = playerCtrl != null && playerCtrl.IsDodging;
                    player.TakeDamage(damage, pp, gameObject);
                    if (!wasDodging) ImpactFrame.Play(0.35f, new Color(1f, 0.6f, 0.5f));
                    if (!wasDodging && playerCtrl != null)
                        playerCtrl.AddKnockback(Flat(pp - ground).normalized * knockback + Vector3.up * 6f);
                }
            }
            ShakeByDistance(ground, 1f, 30f);
        }

        // ------------------------------------------------------------------
        // Rocas

        void ThrowUpdate(Vector3 toPlayer, float dt)
        {
            if (!actionFired)
            {
                TurnTowards(toPlayer, dt, 0.8f);
                if (stateTime >= throwWindup * (phase >= 3 ? 0.75f : 1f))
                {
                    actionFired = true;
                    rig.SetPose(0f, -35f, 12f, 25f);
                    ReleaseRocks();
                }
            }
            else if (stateTime >= throwWindup + 0.6f)
            {
                EndAbility();
            }
        }

        void ReleaseRocks()
        {
            Vector3 from = heldRock != null ? heldRock.transform.position : transform.position + Vector3.up * 6f;
            if (heldRock != null) Destroy(heldRock);
            if (player == null) return;

            Vector3 predicted = GroundPoint(player.transform.position + Flat(playerVel) * rockFlightTime);
            BossRock.Launch(from, predicted, rockFlightTime, throwDamage, rockRadius, transform, stoneMaterial, GlowColor);
            if (phase >= 3)
            {
                Vector3 side = Vector3.Cross(Vector3.up, (predicted - transform.position).normalized) * 5f;
                BossRock.Launch(from, GroundPoint(predicted + side), rockFlightTime * 1.1f, throwDamage, rockRadius, transform, stoneMaterial, GlowColor);
                BossRock.Launch(from, GroundPoint(predicted - side), rockFlightTime * 1.1f, throwDamage, rockRadius, transform, stoneMaterial, GlowColor);
            }
        }

        // ------------------------------------------------------------------
        // Salto devastador (también es la solución cuando se atasca)

        bool TryStartLeap()
        {
            if (player == null) return false;
            Vector3 target = player.transform.position;

            if (nav.Ready)
            {
                if (!nav.NearestPoint(target, 3f, out var p) && !nav.NearestPoint(target, 14f, out p))
                    p = GroundPoint(target);
                target = p;
            }
            else target = GroundPoint(target);

            Vector3 flat = Flat(target - transform.position);
            if (flat.magnitude > leapMaxRange)
                target = GroundPoint(transform.position + flat.normalized * leapMaxRange);
            if (flat.magnitude < 3f) return false;

            leapTo = target;
            Enter(State.Leap);
            return true;
        }

        float EstimateLeapTime() => Mathf.Clamp(Flat(leapTo - transform.position).magnitude / 16f, 0.7f, 1.3f);

        void LeapUpdate(float dt)
        {
            const float windup = 0.55f;
            if (stateTime < windup)
            {
                TurnTowards(Flat(leapTo - transform.position), dt, 2f);
                return;
            }

            if (!actionFired)
            {
                actionFired = true;
                leapFrom = transform.position;
                float d = Flat(leapTo - leapFrom).magnitude;
                leapDuration = Mathf.Clamp(d / 16f, 0.7f, 1.3f);
                leapPeak = 6f + d * 0.2f;
                cc.enabled = false;
                rig.SetPose(-165f, -165f, -10f, 10f);
                ShakeByDistance(leapFrom, 0.4f, 25f);
                FxUtil.Debris(leapFrom, 8, stoneMaterial, 6f);
            }

            float u = (stateTime - windup) / leapDuration;
            if (u < 1f)
            {
                Vector3 pos = Vector3.Lerp(leapFrom, leapTo, u) + Vector3.up * (leapPeak * 4f * u * (1f - u));
                transform.position = pos;
                return;
            }

            if (!cc.enabled)
            {
                transform.position = leapTo + Vector3.up * 0.1f;
                cc.enabled = true;
                verticalVel = 0f;
                rig.SetPose(-75f, -75f, 32f, 30f);
                GroundImpact(leapTo, leapRadius, leapDamage, slamKnockback);
                if (phase >= 2) ShockRing.Spawn(leapTo, ringSpeed, ringRadius * 0.7f, ringDamage, rageGlow);
            }

            if (stateTime >= windup + leapDuration + 1.0f) EndAbility();
        }

        // ------------------------------------------------------------------
        // Habilidades lanzadas (púas, lluvia, invocar)

        void StartCast(State s, float time, Action action)
        {
            castTime = time;
            castAction = action;
            if (s == State.Spikes) spikeCd = spikeCooldown * (phase >= 3 ? 0.7f : 1f);
            if (s == State.RockRain) rainCd = rainCooldown;
            if (s == State.Summon) summonCd = summonCooldown;
            Enter(s);
        }

        void CastUpdate(Vector3 toPlayer, float dt)
        {
            TurnTowards(toPlayer, dt, 0.6f);
            if (!actionFired && stateTime >= castTime)
            {
                actionFired = true;
                rig.SetPose(-70f, -70f, 28f, 28f);
                FxUtil.Shockwave(GroundPoint(transform.position + transform.forward * 2.5f), 3f, rageGlow, 0.3f);
                ShakeByDistance(transform.position, 0.6f, 25f);
                castAction?.Invoke();
            }
            if (stateTime >= castTime + 0.6f) EndAbility();
        }

        IEnumerator SpikeLines()
        {
            if (player == null) yield break;
            Vector3 start = transform.position + transform.forward * 2.5f;
            Vector3 target = player.transform.position + Flat(playerVel) * 0.4f;
            Vector3 dir = Flat(target - start).normalized;
            float len = Mathf.Min(spikeRange + 4f, Flat(target - start).magnitude + 6f);
            int n = Mathf.CeilToInt(len / 1.7f);
            int lines = phase >= 3 ? 3 : 1;

            for (int i = 0; i < n; i++)
            {
                if (state == State.Dead) yield break;
                for (int l = 0; l < lines; l++)
                {
                    Vector3 d = lines == 1 ? dir : Quaternion.Euler(0f, (l - 1) * 25f, 0f) * dir;
                    EarthSpike.Erupt(GroundPoint(start + d * (i * 1.7f)), 0.6f, spikeDamage, stoneMaterial, DangerMat);
                }
                yield return new WaitForSeconds(0.06f);
            }
        }

        IEnumerator RockRain()
        {
            OasisHUD.Instance.ShowBanner("", "¡Lluvia de rocas!", 1.5f);
            for (int i = 0; i < rainCount; i++)
            {
                if (player == null || state == State.Dead || state == State.Returning) yield break;
                Vector3 center = player.transform.position + Flat(playerVel) * 0.8f;
                Vector3 target = (i % 3 == 0) ? center : center + new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f));
                target = GroundPoint(target);
                Vector3 from = target + new Vector3(Random.Range(-4f, 4f), 28f, Random.Range(-4f, 4f));
                BossRock.Launch(from, target, 1.2f, rainDamage, 2.5f, transform, stoneMaterial, rageGlow, 2.5f, DangerMat);
                yield return new WaitForSeconds(0.22f);
            }
        }

        void SummonWave(int brutos, int honderos)
        {
            int total = brutos + honderos;
            var smallNav = new NavSteer(false);
            for (int i = 0; i < total; i++)
            {
                float angle = (i / (float)total) * 360f + Random.Range(-20f, 20f);
                Vector3 pos = transform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Random.Range(5f, 7f);
                if (!smallNav.NearestPoint(pos, 4f, out var p)) p = GroundPoint(pos);
                var kind = i < brutos ? Minion.Kind.Bruto : Minion.Kind.Hondero;
                var rot = Quaternion.LookRotation(Flat(pos - transform.position).normalized + Vector3.forward * 0.001f);
                var m = Minion.Spawn(kind, p, rot, stoneMaterial);
                minions.Add(m);
                FxUtil.Debris(p, 5, stoneMaterial, 5f);
                FxUtil.Shockwave(p, 1.5f, rageGlow, 0.3f);
                if (!OasisAssetLibrary.Vfx(l => l.summonVfx, p, Quaternion.identity, 1f, 3f))
                {
                    ParticleFx.Pillar(p, rageGlow, 3f, 40, 0.8f);
                    ParticleFx.Dust(p, 2f, 15);
                }
            }
            summonCd = summonCooldown;
        }

        // ------------------------------------------------------------------
        // Cambio de fase

        void PhaseShiftUpdate()
        {
            if (!actionFired && stateTime >= 1.2f)
            {
                actionFired = true;
                rig.SetPose(-70f, -70f, 30f, 28f);
                GroundImpact(GroundPoint(transform.position + transform.forward * 2.5f), 5f, 10f, 10f);
                if (phase == 2) SummonWave(phase2Brutos, 0);
                else SummonWave(phase3Brutos, phase3Honderos);
                // Ayuda al jugador: una poción de vida cae del golem al cambiar de fase
                PotionPickup.Spawn(PotionType.Vida, GroundPoint(transform.position - transform.forward * 4f), true);
            }
            if (stateTime >= 2.2f) EndAbility();
        }

        void RefreshShield()
        {
            bool s = Shielded;
            if (s == lastShield) return;
            lastShield = s;
            OasisHUD.Instance.SetBossShield(s, minions.Count);
            if (state == State.Chasing) rig.SetGlow(GlowColor, phase >= 3 ? 4f : 2.5f);
            if (!s && phase >= 2 && state != State.Dead && state != State.Returning && state != State.Dormant)
                OasisHUD.Instance.ShowBanner("", "¡El escudo del guardián se rompió!", 1.5f);
        }

        void ShowBossHud()
        {
            OasisHUD.Instance.SetBossVisible(true, bossName);
            OasisHUD.Instance.SetBossHealth(Health / maxHealth);
            OasisHUD.Instance.SetBossPhase(phase == 1 ? "Fase I" : phase == 2 ? "Fase II" : "Fase III");
            OasisHUD.Instance.SetBossShield(Shielded, minions.Count);
        }

        // ------------------------------------------------------------------
        // Volver a la puerta / reiniciar

        void ReturnUpdate(bool playerOk, float distToPlayer, float dt)
        {
            Vector3 toGuard = Flat(guardPoint - transform.position);

            if (Health < maxHealth)
            {
                Health = Mathf.Min(maxHealth, Health + maxHealth * 0.15f * dt);
                OasisHUD.Instance.SetBossHealth(Health / maxHealth);
            }

            if (playerOk && distToPlayer < aggroRadius && !PlayerBeyondLeash() && stateTime > 1f)
            {
                Enter(State.Chasing);
                return;
            }

            if (toGuard.magnitude < 1f)
            {
                Health = maxHealth;
                Enter(State.Dormant);
                return;
            }

            // Si lleva mucho rato sin llegar, salta a su sitio
            if (stateTime > 12f)
            {
                leapTo = guardPoint;
                Enter(State.Leap);
                return;
            }

            Vector3 steer = nav.Steer(transform.position, guardPoint);
            TurnTowards(steer, dt);
            MoveDir(steer, walkSpeed, dt);
        }

        void ResetFight()
        {
            foreach (var m in minions) if (m != null) m.Kill();
            minions.Clear();
            phase = 1;
            pendingPhase = 1;
            slamCd = throwCd = leapCd = spikeCd = rainCd = summonCd = globalCd = 0f;
            rig.SetGlow(calmGlow, 1f);
            OasisHUD.Instance.SetBossShield(false, 0);
            OasisHUD.Instance.SetBossPhase("Fase I");
        }

        void OnPlayerDied()
        {
            if (state != State.Dead) Enter(State.Returning);
        }

        // ------------------------------------------------------------------
        // Daño y muerte

        public void TakeDamage(float amount, Vector3 hitPoint, GameObject source)
        {
            if (state == State.Dead) return;
            if (invulnerable)
            {
                FxUtil.Burst(hitPoint, shieldGlow, 0.8f, 0.15f);
                return;
            }

            if (Shielded)
            {
                amount *= shieldDamageMultiplier;
                FxUtil.Burst(hitPoint, shieldGlow, 1.2f, 0.15f);
            }

            Health = Mathf.Max(0f, Health - amount);
            rig.Flash();
            OasisHUD.Instance.SetBossHealth(Health / maxHealth);

            if (Health <= 0f) { Die(); return; }

            float hp = Health / maxHealth;
            if (hp <= 0.33f) pendingPhase = Mathf.Max(pendingPhase, 3);
            else if (hp <= 0.66f) pendingPhase = Mathf.Max(pendingPhase, 2);

            if (state == State.Dormant) Enter(hasBeenAwake ? State.Chasing : State.Awakening);
            else if (state == State.Returning && player != null && !PlayerBeyondLeash()) Enter(State.Chasing);
        }

        void Die()
        {
            Enter(State.Dead);
            MusicPlayer.Stop(4f);
            foreach (var m in minions) if (m != null) m.Kill();
            minions.Clear();
            OasisHUD.Instance.SetBossShield(false, 0);
            OasisHUD.Instance.ShowBanner("GUARDIÁN DERROTADO", "Ha soltado la Llave del Archivo", 4f);
            ImpactFrame.Play(1f, new Color(1f, 0.9f, 0.6f));
            SynthAudio.Play(SynthAudio.Sound.Thud, 1f, 0.7f);

            // Las puertas siguen cerradas: ahora solo se abren con la llave que suelta el golem.
            if (doorsToUnlock != null)
                foreach (var d in doorsToUnlock)
                    if (d != null && d.GetComponent<KeyLockedDoor>() == null) d.gameObject.AddComponent<KeyLockedDoor>();

            onDefeated?.Invoke();
            StartCoroutine(Crumble());
        }

        IEnumerator Crumble()
        {
            cc.enabled = false;
            rig.SetGlow(Color.black, 0f);
            yield return new WaitForSeconds(0.4f);

            Vector3 center = transform.position + Vector3.up * 3f;
            foreach (var r in rig.GetComponentsInChildren<Renderer>())
            {
                var t = r.transform;
                t.SetParent(null, true);
                t.gameObject.AddComponent<BoxCollider>();
                t.gameObject.layer = 2;
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = 40f;
                rb.AddExplosionForce(900f, center, 8f, 0.6f, ForceMode.Impulse);
                Destroy(t.gameObject, Random.Range(8f, 11f));
            }
            FxUtil.Debris(center, 20, stoneMaterial, 10f);
            FxUtil.Burst(center, calmGlow, 6f, 0.5f);

            yield return new WaitForSeconds(1.2f);
            KeyPickup.Spawn(GroundPoint(transform.position + transform.forward * 1.5f), center);
            OasisHUD.Instance.SetObjective("Recoge la llave", "El golem soltó la <color=#ffd166>Llave del Archivo</color>. Busca el haz de luz dorado.");

            yield return new WaitForSeconds(2f);
            OasisHUD.Instance.SetBossVisible(false);
            Destroy(rig.gameObject);
        }

        // ------------------------------------------------------------------
        // Utilidades

        /// <summary>Al chocar con un objeto destructible lo rompe en vez de quedarse trabado.</summary>
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (state == State.Dormant || state == State.Dead) return;
            var d = hit.collider.GetComponentInParent<Destructible>();
            if (d != null) d.Break(transform.position);
        }

        void OnFootstep() => ShakeByDistance(transform.position, 0.18f, 22f);

        void ShakeByDistance(Vector3 point, float strength, float maxDist)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float k = Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, point) / maxDist);
            if (k <= 0.01f) return;
            CameraShake.ShakeMain(strength * k);
            GamepadFeedback.Rumble(0.9f * strength * k, 0.4f * strength * k, 0.15f + 0.25f * strength);
        }

        bool PlayerBeyondLeash()
        {
            if (player == null) return true;
            return Flat(player.transform.position - guardPoint).magnitude > leashRadius;
        }

        // Ralentización (al jefe solo le afecta la mitad)
        float slowMul = 1f, slowUntil;
        public void ApplySlow(float speedMultiplier, float duration)
        {
            float m = 1f - (1f - speedMultiplier) * 0.5f;
            slowMul = Mathf.Min(Time.time < slowUntil ? slowMul : 1f, m);
            slowUntil = Mathf.Max(slowUntil, Time.time + duration * 0.6f);
        }

        void MoveDir(Vector3 dir, float speed, float dt)
        {
            if (Time.time < slowUntil) speed *= slowMul;
            rig.walk = speed / walkSpeed;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            cc.Move(dir * speed * dt);
        }

        void ApplyGravity(float dt)
        {
            if (!cc.enabled) return;
            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel += -25f * dt;
            cc.Move(Vector3.up * verticalVel * dt);
        }

        void TurnTowards(Vector3 dir, float dt, float speedFactor = 1f)
        {
            if (dir.sqrMagnitude < 0.01f) return;
            TurnTowardsYaw(Quaternion.LookRotation(dir).eulerAngles.y, dt, speedFactor);
        }

        void TurnTowardsYaw(float yaw, float dt, float speedFactor = 1f)
        {
            Quaternion target = Quaternion.Euler(0f, yaw, 0f);
            float speed = turnSpeed * speedFactor * (phase >= 3 ? 1.3f : 1f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, speed * dt);
        }

        Vector3 GroundPoint(Vector3 p)
        {
            Vector3 origin = new Vector3(p.x, p.y + 6f, p.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (player != null && hit.collider.transform.IsChildOf(player.transform)) continue;
                if (hit.collider.gameObject.layer == 2) continue;
                if (FxUtil.IsEnemy(hit.collider)) continue;
                return hit.point;
            }
            return new Vector3(p.x, transform.position.y, p.z);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ------------------------------------------------------------------
        // Debug (menú Oasis en Play)

        public void DebugTeleportPlayer()
        {
            if (!Application.isPlaying || playerCtrl == null) return;
            Vector3 front = Quaternion.Euler(0f, guardYaw, 0f) * Vector3.forward;
            Vector3 pos = GroundPoint(guardPoint + front * (aggroRadius + 4f)) + Vector3.up * 0.3f;
            playerCtrl.Teleport(pos, Quaternion.LookRotation(Flat(guardPoint - pos)));
        }

        public void DebugDamagePercent(float percent)
        {
            if (!Application.isPlaying || state == State.Dead) return;
            bool wasInvulnerable = invulnerable;
            invulnerable = false;
            float shieldMul = Shielded ? shieldDamageMultiplier : 1f;
            TakeDamage(maxHealth * percent / shieldMul, transform.position + Vector3.up * 3f, null);
            if (state != State.Dead) invulnerable = wasInvulnerable;
        }

        void OnDrawGizmosSelected()
        {
            Vector3 c = Application.isPlaying ? guardPoint : transform.position;
            Gizmos.color = new Color(1f, 0.8f, 0f, 0.6f);
            Gizmos.DrawWireSphere(c, aggroRadius);
            Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.4f);
            Gizmos.DrawWireSphere(c, leashRadius);
        }
    }
}
