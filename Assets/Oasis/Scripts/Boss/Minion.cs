using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// Esbirro invocado por el golem. Dos tipos:
    ///  - Bruto: cuerpo a cuerpo, rápido, te persigue y golpea.
    ///  - Hondero: se queda a distancia y te lanza piedras pequeñas.
    /// Mientras haya esbirros vivos el jefe tiene escudo (recibe mucho menos daño).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Minion : MonoBehaviour, IDamageable, IStatusTarget
    {
        public enum Kind { Bruto, Hondero, Mimico }

        public static readonly List<Minion> All = new List<Minion>();

        public Kind Type { get; private set; }
        public bool IsDead { get; private set; }

        // Ajustes
        float maxHealth, speed, damage, attackRange, windupTime, attackCooldown;
        const float RiseTime = 0.9f;

        CharacterController cc;
        NavSteer nav;
        Material stone;
        Color glow;
        Transform visual, armL, armR, legL, legR;
        Animator anim;          // solo si hay un modelo importado (Asset Store) para este tipo
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DieId = Animator.StringToHash("Die");
        float health, t, attackCd, windup = -1f, verticalVel, walkPhase, hitPunch, strafeSign = 1f, strafeTimer;

        public static Minion Spawn(Kind kind, Vector3 groundPos, Quaternion rotation, Material stone)
        {
            var go = new GameObject(kind == Kind.Bruto ? "Esbirro_Bruto" : kind == Kind.Hondero ? "Esbirro_Hondero" : "Mimico_de_Libros");
            go.transform.SetPositionAndRotation(groundPos + Vector3.up * 0.05f, rotation);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.45f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.stepOffset = 0.5f;
            cc.slopeLimit = 50f;

            var m = go.AddComponent<Minion>();
            m.Setup(kind, stone);
            return m;
        }

        void Setup(Kind kind, Material stoneMat)
        {
            Type = kind;
            stone = stoneMat != null ? stoneMat : OasisMaterials.Lit(new Color(0.42f, 0.4f, 0.37f));
            if (kind == Kind.Bruto)
            {
                maxHealth = 45f; speed = 5.3f; damage = 10f; attackRange = 1.9f; windupTime = 0.45f; attackCooldown = 1.1f;
                glow = new Color(1f, 0.45f, 0.1f);
            }
            else if (kind == Kind.Mimico)
            {
                maxHealth = 55f; speed = 5.6f; damage = 12f; attackRange = 1.9f; windupTime = 0.4f; attackCooldown = 1.0f;
                glow = new Color(0.3f, 1f, 0.55f);
            }
            else
            {
                maxHealth = 32f; speed = 4.2f; damage = 10f; attackRange = 22f; windupTime = 0.6f; attackCooldown = 2.8f;
                glow = new Color(0.75f, 0.35f, 1f);
            }
            health = maxHealth;
            attackCd = Random.Range(0.3f, 1.2f);
            Build();
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            nav = new NavSteer(false);
            All.Add(this);
        }

        void OnDestroy() => All.Remove(this);

        // Estados (ralentizado por hielo, empujado por golpes)
        float slowMul = 1f, slowUntil;
        Vector3 knockVel;

        public void ApplySlow(float speedMultiplier, float duration)
        {
            if (IsDead) return;
            slowMul = Mathf.Min(Time.time < slowUntil ? slowMul : 1f, speedMultiplier);
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
            if (speedMultiplier < 0.8f) ParticleFx.Burst(transform.position + Vector3.up, new Color(0.6f, 0.9f, 1f), 10, 2f, 0.2f, 0.4f);
        }

        public void Knock(Vector3 impulse)
        {
            if (IsDead) return;
            float resist = Type == Kind.Bruto ? 0.6f : 1f;
            knockVel += new Vector3(impulse.x, 0f, impulse.z) * resist;
            if (impulse.y > 0f) verticalVel = Mathf.Max(verticalVel, impulse.y * resist);
        }

        float SlowFactor => Time.time < slowUntil ? slowMul : 1f;

        // ------------------------------------------------------------------

        void Update()
        {
            if (IsDead) return;
            float dt = Time.deltaTime;
            t += dt;

            hitPunch = Mathf.MoveTowards(hitPunch, 0f, dt * 6f);
            visual.localScale = Vector3.one * (1f + hitPunch * 0.18f);

            // Sale del suelo
            if (t < RiseTime)
            {
                float k = 1f - Mathf.Pow(1f - t / RiseTime, 3f);
                visual.localPosition = Vector3.up * Mathf.Lerp(-1.9f, 0f, k);
                return;
            }
            visual.localPosition = Vector3.zero;

            var player = PlayerHealth.Instance;
            float moveAmount = 0f;
            if (player != null && !player.IsDead)
            {
                Vector3 to = Flat(player.transform.position - transform.position);
                float dist = to.magnitude;
                attackCd -= dt;
                moveAmount = Type == Kind.Hondero ? HonderoUpdate(player, to, dist, dt) : BrutoUpdate(player, to, dist, dt);
            }
            if (IsDead) return; // el golpe pudo matar al jugador y el jefe recoge a sus esbirros en el mismo frame

            ApplyGravity(dt);
            Animate(dt, moveAmount);
        }

        float BrutoUpdate(PlayerHealth player, Vector3 to, float dist, float dt)
        {
            Face(to, dt, 540f);

            if (windup >= 0f)
            {
                windup += dt;
                if (windup >= windupTime)
                {
                    windup = -1f;
                    attackCd = attackCooldown;
                    Vector3 fwd = transform.forward;
                    if (dist < attackRange + 0.6f && Vector3.Angle(fwd, to) < 70f)
                    {
                        player.TakeDamage(damage, player.transform.position, gameObject);
                        var ctrl = player.GetComponent<OasisPlayerController>();
                        if (ctrl != null) ctrl.AddKnockback(to.normalized * 5f);
                    }
                }
                return 0f;
            }

            if (dist <= attackRange && attackCd <= 0f)
            {
                StartWindup();
                return 0f;
            }

            if (dist > attackRange * 0.8f)
            {
                Vector3 dir = nav.Steer(transform.position, player.transform.position);
                Move(dir + Separation(), speed, dt);
                return 1f;
            }
            return 0f;
        }

        float HonderoUpdate(PlayerHealth player, Vector3 to, float dist, float dt)
        {
            Face(to, dt, 360f);

            if (windup >= 0f)
            {
                windup += dt;
                if (windup >= windupTime)
                {
                    windup = -1f;
                    attackCd = attackCooldown + Random.Range(-0.4f, 0.6f);
                    Vector3 from = armR.position + armR.up * -0.9f;
                    var pc = player.GetComponent<OasisPlayerController>();
                    Vector3 vel = pc != null ? pc.Velocity : Vector3.zero;
                    Vector3 target = player.transform.position + Flat(vel) * 0.9f;
                    BossRock.Launch(from, target, 0.9f, damage, 1.6f, transform, stone, glow, 1.6f, null, 0.45f);
                }
                return 0f;
            }

            if (dist <= attackRange && attackCd <= 0f)
            {
                StartWindup();
                return 0f;
            }

            // Mantiene distancia: se aleja si estás cerca, se acerca si estás lejos, si no da vueltas.
            strafeTimer -= dt;
            if (strafeTimer <= 0f) { strafeTimer = Random.Range(1.5f, 3f); strafeSign = Random.value < 0.5f ? -1f : 1f; }

            Vector3 dir;
            if (dist < 8f) dir = -to.normalized;
            else if (dist > 16f) dir = nav.Steer(transform.position, player.transform.position);
            else dir = Vector3.Cross(Vector3.up, to.normalized) * strafeSign * 0.6f;

            Move(dir + Separation(), speed, dt);
            return dir.magnitude;
        }

        void StartWindup()
        {
            windup = 0f;
            if (anim != null) anim.SetTrigger(AttackId);
        }

        Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            foreach (var m in All)
            {
                if (m == this || m == null || m.IsDead) continue;
                Vector3 d = Flat(transform.position - m.transform.position);
                float mag = d.magnitude;
                if (mag < 1.3f && mag > 0.001f) push += d / mag * (1.3f - mag);
            }
            return push;
        }

        void Move(Vector3 dir, float spd, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            cc.Move(dir * spd * SlowFactor * dt);
        }

        void ApplyGravity(float dt)
        {
            if (knockVel.sqrMagnitude > 0.01f)
            {
                cc.Move(knockVel * dt);
                knockVel = Vector3.MoveTowards(knockVel, Vector3.zero, 18f * dt);
            }
            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel -= 25f * dt;
            cc.Move(Vector3.up * verticalVel * dt);
        }

        void Face(Vector3 dir, float dt, float degPerSec)
        {
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degPerSec * dt);
        }

        void Animate(float dt, float moveAmount)
        {
            if (anim != null)
            {
                anim.SetFloat(SpeedId, Mathf.Clamp01(moveAmount), 0.1f, dt);
                return;
            }
            walkPhase += dt * 9f * Mathf.Clamp01(moveAmount);
            float s = Mathf.Sin(walkPhase) * Mathf.Clamp01(moveAmount);
            legL.localRotation = Quaternion.Euler(s * 30f, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-s * 30f, 0f, 0f);

            float attackPose = 0f;
            if (windup >= 0f) attackPose = Mathf.Clamp01(windup / windupTime);
            float swing = -s * 25f;
            if (Type == Kind.Mimico)
            {
                // armL = tapa de arriba, armR = tapa de abajo: la boca se abre y se cierra
                float chomp = Mathf.Abs(Mathf.Sin(t * 9f)) * 25f;
                float open = windup >= 0f ? 25f + attackPose * 55f : chomp + 8f;
                armL.localRotation = Quaternion.Euler(-open, 0f, 0f);
                armR.localRotation = Quaternion.Euler(open * 0.3f, 0f, 0f);
                visual.localPosition += Vector3.up * (Mathf.Abs(Mathf.Sin(walkPhase * 0.8f)) * 0.25f * Mathf.Clamp01(moveAmount));
                return;
            }
            if (Type == Kind.Bruto)
            {
                armL.localRotation = Quaternion.Euler(swing - attackPose * 150f, 0f, -6f);
                armR.localRotation = Quaternion.Euler(-swing - attackPose * 150f, 0f, 6f);
            }
            else
            {
                armL.localRotation = Quaternion.Euler(swing, 0f, -6f);
                armR.localRotation = Quaternion.Euler(-swing - attackPose * 170f, 0f, 6f);
            }
            visual.localPosition += Vector3.up * (Mathf.Abs(s) * 0.08f);
        }

        // ------------------------------------------------------------------

        public void TakeDamage(float amount, Vector3 hitPoint, GameObject source)
        {
            if (IsDead) return;
            health -= amount;
            hitPunch = 1f;
            if (anim != null && health > 0f && windup < 0f) anim.SetTrigger(HitId);
            if (health <= 0f) Die();
        }

        /// <summary>Lo usa el jefe para eliminar a sus esbirros (al morir o al reiniciarse).</summary>
        public void Kill() => Die();

        void Die()
        {
            if (IsDead) return;
            IsDead = true;
            All.Remove(this);
            cc.enabled = false;

            Vector3 center = transform.position + Vector3.up;
            if (anim != null)
            {
                // Modelo importado: animación de muerte y se desvanece hundiéndose
                anim.SetTrigger(DieId);
                ParticleFx.Burst(center, glow, 25, 6f, 0.25f, 0.5f);
                ParticleFx.Dust(transform.position, 1.5f, 12);
                if (!OasisAssetLibrary.Vfx(l => l.hitVfx, center, Quaternion.identity, 1.2f, 2f)) FxUtil.Burst(center, glow, 1.8f, 0.25f);
                float pc = Type == Kind.Mimico ? 0.35f : 0.22f;
                if (Random.value < pc) PotionPickup.Spawn(PotionInfo.Random(), transform.position, true);
                StartCoroutine(SinkAway());
                return;
            }
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
            {
                var tr = r.transform;
                tr.SetParent(null, true);
                tr.gameObject.layer = 2;
                tr.gameObject.AddComponent<BoxCollider>();
                var rb = tr.gameObject.AddComponent<Rigidbody>();
                rb.mass = 4f;
                rb.AddExplosionForce(60f, center, 3f, 0.5f, ForceMode.Impulse);
                Destroy(tr.gameObject, Random.Range(3f, 5f));
            }
            FxUtil.Burst(center, glow, 1.8f, 0.25f);
            FxUtil.Debris(center, 5, stone, 5f);
            ParticleFx.Burst(center, glow, 25, 6f, 0.25f, 0.5f);
            ParticleFx.Dust(transform.position, 1.5f, 12);

            // Botín: a veces sueltan una poción
            float chance = Type == Kind.Mimico ? 0.35f : 0.22f;
            if (Random.value < chance) PotionPickup.Spawn(PotionInfo.Random(), transform.position, true);
            Destroy(gameObject, 0.1f);
        }

        System.Collections.IEnumerator SinkAway()
        {
            yield return new WaitForSeconds(1.3f);
            float t0 = 0f;
            Vector3 start = visual.localPosition;
            while (t0 < 0.8f)
            {
                t0 += Time.deltaTime;
                float k = t0 / 0.8f;
                visual.localPosition = start + Vector3.down * (k * k * 2f);
                visual.localScale = Vector3.one * (1f - k * 0.6f);
                yield return null;
            }
            Destroy(gameObject);
        }

        /// <summary>Usa el modelo importado (con su Animator) si la biblioteca tiene uno para este tipo.</summary>
        bool TryBuildImported()
        {
            var lib = OasisAssetLibrary.Instance;
            if (lib == null || Type == Kind.Mimico) return false;
            var prefab = Type == Kind.Bruto ? lib.brutoModel : lib.honderoModel;
            var ctrl = Type == Kind.Bruto ? lib.brutoAnimator : lib.honderoAnimator;
            if (prefab == null) return false;
            float height = (Type == Kind.Bruto ? 1.9f : 2.0f) * lib.minionModelScale;
            var model = OasisAssetLibrary.Fit(prefab, visual, height, OasisAssetLibrary.FitMode.Height);
            if (model == null) return false;

            anim = model.GetComponentInChildren<Animator>();
            if (anim == null && ctrl != null) anim = model.transform.GetChild(0).gameObject.AddComponent<Animator>();
            if (anim != null)
            {
                if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                if (anim.runtimeAnimatorController == null) anim = null;
            }

            // Puntos de referencia invisibles (el resto del código lanza piedras desde la "mano")
            Transform Dummy(string n, Vector3 pos)
            {
                var d = new GameObject(n).transform;
                d.SetParent(visual, false);
                d.localPosition = pos;
                return d;
            }
            legL = Dummy("Pierna_I", new Vector3(-0.25f, 0.62f, 0f));
            legR = Dummy("Pierna_D", new Vector3(0.25f, 0.62f, 0f));
            armL = Dummy("Mano_I", new Vector3(-0.45f, 2.3f, 0.3f));
            armR = Dummy("Mano_D", new Vector3(0.45f, 2.3f, 0.3f));

            // Un brillo del color del tipo para distinguirlos de lejos
            var l = new GameObject("Brillo").AddComponent<Light>();
            l.transform.SetParent(visual, false);
            l.transform.localPosition = new Vector3(0f, 1.2f, 0.6f);
            l.color = glow;
            l.range = 3.5f;
            l.intensity = 1.6f;
            l.shadows = LightShadows.None;
            ParticleFx.Trail(visual, glow, 0.2f, 4f).transform.localPosition = Vector3.up * 1.1f;
            return true;
        }

        // ------------------------------------------------------------------
        // Cuerpo hecho con primitivas (cámbialo por un modelo cuando tengas uno)

        int rockSeed;

        void Build()
        {
            var glowMat = OasisMaterials.Glow(glow, 2.5f);
            visual = new GameObject("Cuerpo").transform;
            visual.SetParent(transform, false);

            Transform Pivot(string n, Transform parent, Vector3 pos)
            {
                var p = new GameObject(n).transform;
                p.SetParent(parent, false);
                p.localPosition = pos;
                return p;
            }

            void Part(string n, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material m)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = n;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localEulerAngles = euler;
                go.transform.localScale = scale;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = m;
                if (m == glowMat) r.shadowCastingMode = ShadowCastingMode.Off;
                else if (Type != Kind.Mimico) go.GetComponent<MeshFilter>().sharedMesh = RockMesh.Get(200 + (rockSeed++ % 5), 0.15f, 0.55f);
            }

            if (Type == Kind.Mimico)
            {
                BuildMimic(Pivot, Part, glowMat);
                return;
            }
            if (TryBuildImported()) return;

            legL = Pivot("Pierna_I", visual, new Vector3(-0.25f, 0.62f, 0f));
            legR = Pivot("Pierna_D", visual, new Vector3(0.25f, 0.62f, 0f));
            foreach (var leg in new[] { legL, legR })
                Part("Pierna", leg, new Vector3(0f, -0.31f, 0f), new Vector3(0.34f, 0.62f, 0.4f), Vector3.zero, stone);

            if (Type == Kind.Bruto)
            {
                Part("Torso", visual, new Vector3(0f, 1.05f, 0f), new Vector3(1.0f, 0.85f, 0.7f), new Vector3(15f, 0f, 0f), stone);
                Part("Cabeza", visual, new Vector3(0f, 1.55f, 0.28f), new Vector3(0.5f, 0.42f, 0.5f), Vector3.zero, stone);
                Part("Ojo_I", visual, new Vector3(-0.12f, 1.58f, 0.54f), new Vector3(0.12f, 0.06f, 0.03f), Vector3.zero, glowMat);
                Part("Ojo_D", visual, new Vector3(0.12f, 1.58f, 0.54f), new Vector3(0.12f, 0.06f, 0.03f), Vector3.zero, glowMat);
                Part("Grieta", visual, new Vector3(0f, 1.1f, 0.37f), new Vector3(0.12f, 0.45f, 0.03f), new Vector3(0f, 0f, 15f), glowMat);
                armL = Pivot("Brazo_I", visual, new Vector3(-0.62f, 1.35f, 0.05f));
                armR = Pivot("Brazo_D", visual, new Vector3(0.62f, 1.35f, 0.05f));
                foreach (var arm in new[] { armL, armR })
                {
                    Part("Brazo", arm, new Vector3(0f, -0.35f, 0f), new Vector3(0.36f, 0.7f, 0.36f), Vector3.zero, stone);
                    Part("Puño", arm, new Vector3(0f, -0.85f, 0.05f), new Vector3(0.55f, 0.5f, 0.55f), Vector3.zero, stone);
                }
            }
            else
            {
                Part("Torso", visual, new Vector3(0f, 1.1f, 0f), new Vector3(0.7f, 0.9f, 0.5f), new Vector3(5f, 0f, 0f), stone);
                Part("Nucleo", visual, new Vector3(0f, 1.15f, 0.26f), new Vector3(0.22f, 0.22f, 0.05f), new Vector3(0f, 0f, 45f), glowMat);
                Part("Cabeza", visual, new Vector3(0f, 1.75f, 0.05f), new Vector3(0.42f, 0.45f, 0.42f), Vector3.zero, stone);
                Part("Ojo", visual, new Vector3(0f, 1.78f, 0.27f), new Vector3(0.22f, 0.07f, 0.03f), Vector3.zero, glowMat);
                Part("Cristal_1", visual, new Vector3(-0.15f, 1.6f, -0.3f), new Vector3(0.15f, 0.5f, 0.15f), new Vector3(-25f, 0f, 15f), glowMat);
                Part("Cristal_2", visual, new Vector3(0.18f, 1.5f, -0.3f), new Vector3(0.12f, 0.4f, 0.12f), new Vector3(-30f, 0f, -20f), glowMat);
                armL = Pivot("Brazo_I", visual, new Vector3(-0.45f, 1.45f, 0f));
                armR = Pivot("Brazo_D", visual, new Vector3(0.45f, 1.45f, 0f));
                Part("Brazo", armL, new Vector3(0f, -0.4f, 0f), new Vector3(0.22f, 0.8f, 0.22f), Vector3.zero, stone);
                Part("Brazo", armR, new Vector3(0f, -0.45f, 0f), new Vector3(0.26f, 0.9f, 0.26f), Vector3.zero, stone);
                Part("Piedra", armR, new Vector3(0f, -0.95f, 0.05f), new Vector3(0.35f, 0.3f, 0.35f), new Vector3(20f, 30f, 0f), stone);
            }
        }

        /// <summary>Mímico: un montón de libros con una gran boca de libro abierto, dientes y ojos de tinta.</summary>
        void BuildMimic(System.Func<string, Transform, Vector3, Transform> Pivot,
                        System.Action<string, Transform, Vector3, Vector3, Vector3, Material> Part, Material glowMat)
        {
            Color[] covers = { new Color(0.62f, 0.07f, 0.09f), new Color(0.1f, 0.2f, 0.62f), new Color(0.42f, 0.14f, 0.58f),
                               new Color(0.05f, 0.45f, 0.22f), new Color(0.85f, 0.48f, 0.05f) };
            Material Cover() => ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, covers[Random.Range(0, covers.Length)], 0.25f);
            var teethMat = ProceduralTextures.Cached(ProceduralTextures.Kind.Stone, new Color(1f, 0.97f, 0.88f), 0.3f, 2f);
            var pages = ProceduralTextures.Cached(ProceduralTextures.Kind.Pages, new Color(0.95f, 0.9f, 0.78f));

            // Patas: libros cerrados
            legL = Pivot("Pata_I", visual, new Vector3(-0.22f, 0.5f, 0f));
            legR = Pivot("Pata_D", visual, new Vector3(0.22f, 0.5f, 0f));
            Part("Libro", legL, new Vector3(0f, -0.25f, 0f), new Vector3(0.18f, 0.5f, 0.32f), Vector3.zero, Cover());
            Part("Libro", legR, new Vector3(0f, -0.25f, 0f), new Vector3(0.18f, 0.5f, 0.32f), Vector3.zero, Cover());

            // Cuerpo: pila de libros
            for (int i = 0; i < 3; i++)
            {
                var y = 0.58f + i * 0.17f;
                Part("Pila", visual, new Vector3(Random.Range(-0.04f, 0.04f), y, 0f),
                    new Vector3(0.75f - i * 0.06f, 0.16f, 0.5f), new Vector3(0f, Random.Range(-12f, 12f), 0f), Cover());
                // Canto de páginas asomando
                Part("Canto", visual, new Vector3(0.02f, y, 0.02f), new Vector3(0.7f - i * 0.06f, 0.12f, 0.47f), Vector3.zero, pages);
            }
            // Libros sueltos pegados al cuerpo (brazos de libros)
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                Part("LibroSuelto", visual, new Vector3(side * (0.42f + Random.Range(0f, 0.08f)), 0.55f + (i / 2) * 0.18f, Random.Range(-0.15f, 0.15f)),
                    new Vector3(0.08f, Random.Range(0.22f, 0.3f), Random.Range(0.17f, 0.22f)),
                    new Vector3(Random.Range(-25f, 25f), Random.Range(-20f, 20f), side * Random.Range(5f, 25f)), Cover());
            }

            // Boca: libro gigante abierto (bisagra atrás)
            var mouthCover = Cover();
            armR = Pivot("Mandibula", visual, new Vector3(0f, 1.08f, -0.25f));
            Part("TapaInferior", armR, new Vector3(0f, 0f, 0.3f), new Vector3(0.8f, 0.05f, 0.62f), Vector3.zero, mouthCover);
            Part("Paginas", armR, new Vector3(0f, 0.05f, 0.3f), new Vector3(0.72f, 0.06f, 0.56f), Vector3.zero, pages);
            armL = Pivot("TapaSuperior", visual, new Vector3(0f, 1.14f, -0.25f));
            Part("TapaSuperior", armL, new Vector3(0f, 0.04f, 0.3f), new Vector3(0.8f, 0.05f, 0.62f), Vector3.zero, mouthCover);
            Part("Paginas", armL, new Vector3(0f, -0.01f, 0.3f), new Vector3(0.72f, 0.05f, 0.56f), Vector3.zero, pages);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.28f + i * 0.14f;
                Part("Diente", armR, new Vector3(x, 0.11f, 0.56f), new Vector3(0.06f, 0.1f, 0.06f), new Vector3(0f, 45f, 0f), teethMat);
                Part("Diente", armL, new Vector3(x + 0.07f, -0.07f, 0.56f), new Vector3(0.06f, 0.1f, 0.06f), new Vector3(0f, 45f, 0f), teethMat);
            }
            Part("Ojo_I", armL, new Vector3(-0.18f, 0.1f, 0.42f), new Vector3(0.12f, 0.08f, 0.08f), Vector3.zero, glowMat);
            Part("Ojo_D", armL, new Vector3(0.18f, 0.1f, 0.42f), new Vector3(0.12f, 0.08f, 0.08f), Vector3.zero, glowMat);
            Part("Lengua", armR, new Vector3(0f, 0.09f, 0.25f), new Vector3(0.25f, 0.03f, 0.35f), new Vector3(-5f, 0f, 0f), glowMat);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
