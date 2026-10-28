using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// El Archivista: guardián del Códice del Sol. Más débil que el golem, pero tramposo:
    ///  · Flota y se teletransporta por la sala (si te le pegas, golpea con su tomo y se va).
    ///  · Orbes de tinta teledirigidos, anillo de páginas (sáltalo), lluvia de libros.
    ///  · Fase 2 (50%): más rápido, invoca mímicos.
    /// Al morir suelta una bolsa de oro.
    /// </summary>
    public class ArchivistBoss : MonoBehaviour, IDamageable, IStatusTarget
    {
        public static ArchivistBoss Active { get; private set; }

        public float maxHealth = 480f;
        public bool IsDead { get; private set; }

        static readonly Color Ink = new Color(0.55f, 0.25f, 1f);
        static readonly Color Rage = new Color(1f, 0.25f, 0.55f);

        LibraryChallenge owner;
        Vector3 home;
        float roomRadius, floorY, health, actionTimer = 2.5f, teleportTimer = 7f, closeTimer, hitFlash, t, slowMul = 1f, slowUntil;
        int phase = 1;
        bool busy, intro = true, pendingSummon;
        Transform visual, staffGem;
        readonly List<Transform> orbitBooks = new List<Transform>();
        readonly List<Minion> summons = new List<Minion>();
        readonly List<Renderer> glowParts = new List<Renderer>();
        Light glowLight;
        Material paperMat, glowMat;
        PlayerHealth player;

        Color CurrentGlow => phase >= 2 ? Rage : Ink;

        public static ArchivistBoss Spawn(LibraryChallenge owner, Vector3 near, Vector3 roomCenter, float roomRadius)
        {
            var go = new GameObject("El_Archivista");
            var b = go.AddComponent<ArchivistBoss>();
            b.owner = owner;
            b.home = roomCenter;
            b.roomRadius = Mathf.Max(5f, roomRadius);
            b.floorY = roomCenter.y;
            if (Physics.Raycast(roomCenter + Vector3.up * 1.5f, Vector3.down, out var hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                b.floorY = hit.point.y;
            go.transform.position = new Vector3(near.x, b.floorY + 0.35f, near.z);
            b.Build();
            return b;
        }

        void Awake()
        {
            Active = this;
            health = maxHealth;
        }

        IEnumerator Start()
        {
            player = PlayerHealth.Instance;
            if (player != null) player.Died += OnPlayerDied;

            // Entrada: sube del suelo envuelto en páginas
            visual.localScale = Vector3.one * 0.01f;
            ParticleFx.Pillar(transform.position, Ink, 6f, 120, 1.4f);
            ParticleFx.Ring(transform.position, 6f, Ink, 80, 0.6f);
            SynthAudio.Play(SynthAudio.Sound.Ultimate, 0.9f, 0.6f);
            MusicPlayer.Play(l => l.archivistMusic != null ? l.archivistMusic : l.bossMusic);
            OasisAssetLibrary.Vfx(l => l.summonVfx, transform.position, Quaternion.identity, 1.4f, 3f);
            CameraShake.ShakeMain(0.4f);
            Juice.PopIn(visual, 1f, 1.2f);
            OasisHUD.Instance.ShowBanner("EL ARCHIVISTA", "Guardián del Códice del Sol", 2.5f);
            OasisHUD.Instance.SetBossVisible(true, "EL ARCHIVISTA");
            OasisHUD.Instance.SetBossHealth(1f);
            OasisHUD.Instance.SetBossPhase("Fase 1");
            OasisHUD.Instance.SetBossShield(false, 0);
            yield return new WaitForSeconds(1.8f);
            intro = false;
        }

        void OnDestroy()
        {
            MusicPlayer.Stop(3f);
            if (Active == this) Active = null;
            if (player != null) player.Died -= OnPlayerDied;
        }

        // ------------------------------------------------------------------

        void Update()
        {
            if (IsDead) return;
            float dt = Time.deltaTime;
            t += dt;

            // Flota, mira al jugador y hace girar sus libros
            float hover = Mathf.Sin(t * 1.7f) * 0.15f;
            visual.localPosition = Vector3.up * (0.2f + hover);
            if (player != null)
            {
                Vector3 to = player.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 220f * dt);
            }
            for (int i = 0; i < orbitBooks.Count; i++)
            {
                float a = t * (phase >= 2 ? 1.8f : 1.1f) + i * Mathf.PI * 2f / orbitBooks.Count;
                orbitBooks[i].localPosition = new Vector3(Mathf.Cos(a) * 1.5f, 1.5f + Mathf.Sin(a * 2f + i) * 0.25f, Mathf.Sin(a) * 1.5f);
                orbitBooks[i].localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 20f);
            }
            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 4f);
            glowLight.intensity = 2f + hitFlash * 4f + Mathf.Sin(t * 3f) * 0.3f;
            staffGem.localScale = Vector3.one * (0.22f + Mathf.Sin(t * 5f) * 0.02f);

            if (intro || busy || player == null || player.IsDead) return;

            float speed = (phase >= 2 ? 1.35f : 1f) * (Time.time < slowUntil ? slowMul : 1f);
            actionTimer -= dt * speed;
            teleportTimer -= dt * speed;

            float dist = Flat(player.transform.position - transform.position).magnitude;
            closeTimer = dist < 3.6f ? closeTimer + dt : 0f;

            if (pendingSummon) { pendingSummon = false; StartCoroutine(Summon(2)); return; }
            if (closeTimer > 1.1f) { StartCoroutine(TomeSlam()); return; }
            if (teleportTimer <= 0f) { StartCoroutine(Blink(Random.value < 0.3f)); return; }
            if (actionTimer > 0f) return;

            summons.RemoveAll(m => m == null || m.IsDead);
            float r = Random.value;
            if (phase >= 2 && summons.Count < 2 && r < 0.2f) StartCoroutine(Summon(2));
            else if (r < 0.55f) StartCoroutine(InkOrbs());
            else if (r < 0.8f) StartCoroutine(BookRain());
            else StartCoroutine(PageRing());
        }

        // ------------------------------------------------------------------
        // Habilidades

        IEnumerator InkOrbs()
        {
            busy = true;
            int count = phase >= 2 ? 5 : 3;
            ParticleFx.Burst(staffGem.position, CurrentGlow, 20, 2f, 0.25f, 0.5f);
            SynthAudio.Play(SynthAudio.Sound.Whoosh, 0.6f, 0.7f);
            yield return new WaitForSeconds(0.45f);
            for (int i = 0; i < count; i++)
            {
                if (IsDead) yield break;
                float spread = (i - (count - 1) * 0.5f) * 18f;
                Vector3 dir = Quaternion.Euler(-15f, spread, 0f) * transform.forward;
                ArchivistOrb.Spawn(staffGem.position, dir, CurrentGlow, 12f, phase >= 2 ? 10f : 8f);
                SynthAudio.Play(SynthAudio.Sound.Shoot, 0.4f, 0.6f);
                yield return new WaitForSeconds(0.12f);
            }
            actionTimer = Random.Range(2.2f, 3f);
            busy = false;
        }

        IEnumerator PageRing()
        {
            busy = true;
            visual.localScale = Vector3.one;
            Juice.Punch(visual, 0.3f, 0.6f, false);
            ParticleFx.Ring(Ground(transform.position), 2f, CurrentGlow, 40, 0.6f);
            SynthAudio.Play(SynthAudio.Sound.Whoosh, 0.8f, 0.5f);
            yield return new WaitForSeconds(0.7f);
            if (IsDead) yield break;
            ShockRing.Spawn(Ground(transform.position), phase >= 2 ? 11f : 9f, roomRadius * 1.1f, 15f, CurrentGlow);
            if (phase >= 2)
            {
                yield return new WaitForSeconds(0.8f);
                if (!IsDead) ShockRing.Spawn(Ground(transform.position), 11f, roomRadius * 1.1f, 15f, CurrentGlow);
            }
            CameraShake.ShakeMain(0.2f);
            actionTimer = Random.Range(2.4f, 3.2f);
            busy = false;
        }

        IEnumerator BookRain()
        {
            busy = true;
            int count = phase >= 2 ? 7 : 5;
            var spots = new List<Vector3>();
            Vector3 pp = player.transform.position;
            spots.Add(Ground(pp));
            for (int i = 1; i < count; i++)
            {
                Vector2 rnd = Random.insideUnitCircle * 5f;
                spots.Add(Ground(pp + new Vector3(rnd.x, 0f, rnd.y)));
            }
            var warn = OasisMaterials.Glow(CurrentGlow, 1.4f);
            foreach (var s in spots) FxUtil.Telegraph(s, 1.8f, 1.1f, warn);
            SynthAudio.Play(SynthAudio.Sound.Notify, 0.5f, 0.6f);
            yield return new WaitForSeconds(0.35f);
            busy = false; // puede seguir moviéndose mientras caen
            actionTimer = Random.Range(2.6f, 3.4f);
            foreach (var s in spots) StartCoroutine(FallingBook(s, 0.75f));
        }

        IEnumerator FallingBook(Vector3 ground, float delay)
        {
            yield return new WaitForSeconds(delay);
            var book = new GameObject("LibroCayendo").transform;
            book.position = ground + Vector3.up * 9f;
            book.rotation = Random.rotation;
            var mat = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, Color.Lerp(CurrentGlow, Color.black, 0.5f), 0.3f);
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cover.GetComponent<Collider>());
            cover.transform.SetParent(book, false);
            cover.transform.localScale = new Vector3(0.9f, 0.25f, 1.2f);
            cover.GetComponent<Renderer>().sharedMaterial = mat;
            var pages = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(pages.GetComponent<Collider>());
            pages.transform.SetParent(book, false);
            pages.transform.localPosition = new Vector3(0.03f, 0f, 0f);
            pages.transform.localScale = new Vector3(0.86f, 0.2f, 1.22f);
            pages.GetComponent<Renderer>().sharedMaterial = paperMat;

            float y = 9f;
            float v = 0f;
            while (y > 0.15f)
            {
                v += 40f * Time.deltaTime;
                y -= v * Time.deltaTime;
                book.position = ground + Vector3.up * Mathf.Max(0.15f, y);
                book.Rotate(200f * Time.deltaTime, 90f * Time.deltaTime, 0f);
                yield return null;
            }
            ParticleFx.Dust(ground, 1.6f, 14);
            ParticleFx.Burst(ground + Vector3.up * 0.3f, paperMat.color, 14, 5f, 0.18f, 0.6f, 6f, false);
            SynthAudio.Play(SynthAudio.Sound.Thud, 0.5f, Random.Range(1.1f, 1.4f));
            if (player != null && !player.IsDead)
            {
                Vector3 pp = player.transform.position;
                if (Flat(pp - ground).magnitude < 1.8f && pp.y - ground.y < 2f)
                    player.TakeDamage(phase >= 2 ? 22f : 18f, pp, gameObject);
            }
            Destroy(book.gameObject, 0.05f);
        }

        IEnumerator TomeSlam()
        {
            busy = true;
            closeTimer = 0f;
            Vector3 g = Ground(transform.position);
            FxUtil.Telegraph(g, 3.4f, 0.75f, OasisMaterials.Glow(CurrentGlow, 1.4f));
            SynthAudio.Play(SynthAudio.Sound.Whoosh, 0.7f, 0.6f);
            yield return new WaitForSeconds(0.75f);
            if (IsDead) yield break;
            FxUtil.Shockwave(g, 3.4f, CurrentGlow, 0.35f);
            ParticleFx.Ring(g, 3.4f, CurrentGlow, 50, 0.4f);
            ParticleFx.Dust(g, 2.5f, 20);
            SynthAudio.Play(SynthAudio.Sound.Thud, 0.9f, 0.8f);
            CameraShake.ShakeMain(0.3f);
            if (player != null && !player.IsDead)
            {
                Vector3 pp = player.transform.position;
                Vector3 flat = Flat(pp - g);
                if (flat.magnitude < 3.4f && pp.y - g.y < 1.2f)
                {
                    player.TakeDamage(18f, pp, gameObject);
                    var ctrl = player.GetComponent<OasisPlayerController>();
                    if (ctrl != null) ctrl.AddKnockback(flat.normalized * 10f + Vector3.up * 5f);
                }
            }
            yield return new WaitForSeconds(0.35f);
            busy = false;
            StartCoroutine(Blink(false));
        }

        IEnumerator Summon(int count)
        {
            busy = true;
            SynthAudio.Play(SynthAudio.Sound.Ultimate, 0.5f, 0.7f);
            ParticleFx.Pillar(transform.position, CurrentGlow, 4f, 60, 1f);
            yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < count; i++)
            {
                if (IsDead) yield break;
                Vector3 p = Ground(transform.position + Quaternion.Euler(0f, i * 360f / count + 30f, 0f) * transform.forward * 2.5f);
                var look = player != null ? Flat(player.transform.position - p) : Vector3.forward;
                var m = Minion.Spawn(Minion.Kind.Mimico, p, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward), paperMat);
                summons.Add(m);
                ParticleFx.Burst(p + Vector3.up, CurrentGlow, 25, 4f, 0.25f, 0.5f);
            }
            actionTimer = Random.Range(3f, 4f);
            busy = false;
        }

        IEnumerator Blink(bool behindPlayer)
        {
            busy = true;
            teleportTimer = Random.Range(6f, 8.5f) / (phase >= 2 ? 1.3f : 1f);
            Vector3 target = PickSpot(behindPlayer);
            ParticleFx.Burst(transform.position + Vector3.up * 1.5f, CurrentGlow, 40, 6f, 0.3f, 0.5f);
            OasisAssetLibrary.Vfx(l => l.teleportVfx, Ground(transform.position), Quaternion.identity, 1f, 2.5f);
            SynthAudio.Play(SynthAudio.Sound.Dash, 0.7f, 0.7f);
            Juice.Value(visual, 1f, 0.05f, 0.18f, (v, k) => v.localScale = Vector3.one * k);
            yield return new WaitForSeconds(0.2f);
            if (IsDead) yield break;
            transform.position = target;
            ParticleFx.Burst(transform.position + Vector3.up * 1.5f, CurrentGlow, 40, 6f, 0.3f, 0.5f);
            Juice.PopIn(visual, 1f, 0.3f);
            yield return new WaitForSeconds(0.35f);
            actionTimer = Mathf.Min(actionTimer, 0.6f);
            busy = false;
        }

        Vector3 PickSpot(bool behindPlayer)
        {
            int mask = ~(1 << 2);
            Vector3 eye = new Vector3(home.x, floorY + 1.4f, home.z);
            for (int i = 0; i < 25; i++)
            {
                Vector3 p;
                if (behindPlayer && player != null && i < 10)
                {
                    var back = -player.transform.forward;
                    back.y = 0f;
                    p = player.transform.position + Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * back.normalized * 3f;
                }
                else
                {
                    Vector2 r = Random.insideUnitCircle * roomRadius * 0.7f;
                    p = new Vector3(home.x + r.x, floorY, home.z + r.y);
                }
                Vector3 at = new Vector3(p.x, eye.y, p.z);
                if (Physics.Linecast(eye, at, mask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(at, Vector3.down, out var hit, 3f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * 0.8f, hit.point + Vector3.up * 2.6f, 0.6f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (player != null && Flat(hit.point - player.transform.position).magnitude < 2.2f) continue;
                return hit.point + Vector3.up * 0.35f;
            }
            return new Vector3(home.x, floorY + 0.35f, home.z);
        }

        // ------------------------------------------------------------------
        // Daño

        public void TakeDamage(float amount, Vector3 hitPoint, GameObject source)
        {
            if (IsDead || intro) return;
            health -= amount;
            hitFlash = 1f;
            OasisHUD.Instance.SetBossHealth(Mathf.Clamp01(health / maxHealth));
            if (phase == 1 && health <= maxHealth * 0.5f) EnterPhase2();
            if (health <= 0f) StartCoroutine(Die());
        }

        public void ApplySlow(float speedMultiplier, float duration)
        {
            slowMul = 1f - (1f - speedMultiplier) * 0.5f;
            slowUntil = Time.time + duration * 0.6f;
        }

        void EnterPhase2()
        {
            phase = 2;
            OasisHUD.Instance.SetBossPhase("Fase 2");
            OasisHUD.Instance.ShowBanner("¡EL ARCHIVISTA SE ENFURECE!", "Ahora invoca mímicos", 2f);
            foreach (var r in glowParts) r.sharedMaterial = OasisMaterials.Glow(Rage, 3f);
            glowLight.color = Rage;
            ImpactFrame.Play(0.5f, Rage);
            pendingSummon = true;
        }

        IEnumerator Die()
        {
            IsDead = true;
            StopCoroutines();
            foreach (var m in summons) if (m != null && !m.IsDead) m.Kill();
            OasisHUD.Instance.SetBossHealth(0f);
            GameTime.Hitstop(0.18f, 0.05f);
            ImpactFrame.Play(1f, Ink);
            SynthAudio.Play(SynthAudio.Sound.Explosion, 1f, 0.8f);
            CameraShake.ShakeMain(0.6f);

            Vector3 center = transform.position + Vector3.up * 1.5f;
            ParticleFx.Burst(center, Ink, 90, 12f, 0.4f, 1f);
            ParticleFx.Burst(center, paperMat.color, 50, 9f, 0.22f, 1.4f, 3f, false);
            ParticleFx.Ring(Ground(transform.position), 7f, Ink, 100, 0.7f);
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
            {
                var tr = r.transform;
                tr.SetParent(null, true);
                tr.gameObject.layer = 2;
                tr.gameObject.AddComponent<BoxCollider>();
                var rb = tr.gameObject.AddComponent<Rigidbody>();
                rb.mass = 2f;
                rb.AddExplosionForce(25f, center, 3f, 0.6f, ForceMode.Impulse);
                Destroy(tr.gameObject, Random.Range(3f, 5f));
            }
            foreach (var c in GetComponents<Collider>()) c.enabled = false;

            yield return new WaitForSeconds(1.2f);
            OasisHUD.Instance.SetBossVisible(false);
            if (owner != null) owner.OnArchivistDefeated(Ground(transform.position));
            Destroy(gameObject, 0.1f);
        }

        void StopCoroutines()
        {
            // Solo paramos las habilidades; Die sigue con su propia corrutina
            busy = true;
        }

        void OnPlayerDied()
        {
            if (IsDead) return;
            IsDead = true;
            foreach (var m in summons) if (m != null && !m.IsDead) m.Kill();
            OasisHUD.Instance.SetBossVisible(false);
            ParticleFx.Burst(transform.position + Vector3.up * 1.5f, Ink, 40, 6f, 0.3f, 0.5f);
            if (owner != null) owner.OnArchivistReset();
            Destroy(gameObject);
        }

        // ------------------------------------------------------------------
        // Cuerpo hecho con primitivas

        void Build()
        {
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.5f, 0f);
            col.height = 3f;
            col.radius = 0.75f;

            paperMat = ProceduralTextures.Cached(ProceduralTextures.Kind.Pages, new Color(0.95f, 0.9f, 0.78f));
            var robe = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, new Color(0.22f, 0.12f, 0.32f), 0.2f, 2f);
            var robeDark = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, new Color(0.1f, 0.06f, 0.14f), 0.2f, 2f);
            var wood = ProceduralTextures.Cached(ProceduralTextures.Kind.Wood, new Color(0.45f, 0.3f, 0.2f), 0.25f);
            var gold = OasisMaterials.Glow(new Color(1f, 0.78f, 0.3f), 1.4f);
            var black = OasisMaterials.Lit(new Color(0.01f, 0.01f, 0.02f));
            glowMat = OasisMaterials.Glow(Ink, 3f);

            visual = new GameObject("Cuerpo").transform;
            visual.SetParent(transform, false);

            // Túnica (de abajo arriba, cada vez más estrecha)
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(1.25f, 0.35f, 1.25f), robeDark);
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 0f), new Vector3(1.0f, 0.4f, 1.0f), robe);
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 1.55f, 0f), new Vector3(0.8f, 0.35f, 0.8f), robe);
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 1.05f, 0f), new Vector3(1.03f, 0.03f, 1.03f), gold);
            Part(visual, PrimitiveType.Sphere, new Vector3(0f, 2.0f, 0f), new Vector3(1.15f, 0.55f, 0.75f), robe);
            // Capucha y cara vacía con ojos brillantes
            Part(visual, PrimitiveType.Sphere, new Vector3(0f, 2.45f, -0.02f), new Vector3(0.68f, 0.75f, 0.7f), robeDark);
            Part(visual, PrimitiveType.Sphere, new Vector3(0f, 2.42f, 0.16f), new Vector3(0.45f, 0.5f, 0.42f), black);
            glowParts.Add(Part(visual, PrimitiveType.Sphere, new Vector3(-0.1f, 2.47f, 0.34f), Vector3.one * 0.08f, glowMat).GetComponent<Renderer>());
            glowParts.Add(Part(visual, PrimitiveType.Sphere, new Vector3(0.1f, 2.47f, 0.34f), Vector3.one * 0.08f, glowMat).GetComponent<Renderer>());
            // Cuello dorado y runas
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 2.15f, 0f), new Vector3(0.75f, 0.03f, 0.75f), gold);
            glowParts.Add(Part(visual, PrimitiveType.Cube, new Vector3(0f, 1.55f, 0.41f), new Vector3(0.08f, 0.5f, 0.02f), glowMat).GetComponent<Renderer>());
            // Brazos
            var armL = Part(visual, PrimitiveType.Cube, new Vector3(-0.62f, 1.75f, 0.15f), new Vector3(0.28f, 0.75f, 0.28f), robe);
            armL.localRotation = Quaternion.Euler(-35f, 0f, 15f);
            var armR = Part(visual, PrimitiveType.Cube, new Vector3(0.62f, 1.7f, 0.2f), new Vector3(0.28f, 0.75f, 0.28f), robe);
            armR.localRotation = Quaternion.Euler(-50f, 0f, -12f);
            // Bastón con gema
            var staff = new GameObject("Baston").transform;
            staff.SetParent(visual, false);
            staff.localPosition = new Vector3(0.8f, 1.5f, 0.55f);
            staff.localRotation = Quaternion.Euler(8f, 0f, -6f);
            Part(staff, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.09f, 1.3f, 0.09f), wood);
            Part(staff, PrimitiveType.Cylinder, new Vector3(0f, 1.2f, 0f), new Vector3(0.2f, 0.04f, 0.2f), gold);
            staffGem = Part(staff, PrimitiveType.Sphere, new Vector3(0f, 1.42f, 0f), Vector3.one * 0.22f, glowMat);
            glowParts.Add(staffGem.GetComponent<Renderer>());
            // Libro abierto en la otra mano
            var tome = new GameObject("Tomo").transform;
            tome.SetParent(visual, false);
            tome.localPosition = new Vector3(-0.7f, 1.45f, 0.55f);
            tome.localRotation = Quaternion.Euler(-30f, 20f, 0f);
            Part(tome, PrimitiveType.Cube, new Vector3(-0.16f, 0f, 0f), new Vector3(0.32f, 0.03f, 0.42f), robeDark).localRotation = Quaternion.Euler(0f, 0f, 12f);
            Part(tome, PrimitiveType.Cube, new Vector3(0.16f, 0f, 0f), new Vector3(0.32f, 0.03f, 0.42f), robeDark).localRotation = Quaternion.Euler(0f, 0f, -12f);
            Part(tome, PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(0.58f, 0.03f, 0.38f), paperMat);

            // Libros que orbitan (escudo)
            var tierCols = new[] { BookTiers.Tint(BookTier.Aprendiz), BookTiers.Tint(BookTier.Erudito), BookTiers.Tint(BookTier.Maestro) };
            for (int i = 0; i < 6; i++)
            {
                var b = new GameObject("LibroOrbital").transform;
                b.SetParent(transform, false);
                var c = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, Color.Lerp(tierCols[i % 3], Color.black, 0.45f), 0.3f);
                Part(b, PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.38f, 0.08f), c);
                Part(b, PrimitiveType.Cube, new Vector3(0.012f, 0f, 0f), new Vector3(0.26f, 0.35f, 0.085f), paperMat);
                orbitBooks.Add(b);
            }

            glowLight = visual.gameObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = Ink;
            glowLight.range = 7f;
            glowLight.intensity = 2f;
            glowLight.shadows = LightShadows.None;
            glowLight.transform.localPosition = Vector3.up * 1.6f;

            var hem = ParticleFx.Trail(visual, Ink, 0.35f, 0f);
            var em = hem.emission;
            em.rateOverTime = 18f;
            var sh = hem.shape;
            sh.radius = 0.6f;
            hem.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (mat != null && mat.IsKeywordEnabled("_EMISSION")) r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, floorY + 2f, p.z), Vector3.down, out var hit, 5f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                return hit.point;
            return new Vector3(p.x, floorY, p.z);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }

    /// <summary>Orbe de tinta del Archivista: persigue al jugador un rato. Se puede esquivar (o romper con un ataque).</summary>
    public class ArchivistOrb : MonoBehaviour, IDamageable
    {
        Vector3 vel;
        float damage, life = 6f, turn = 75f;
        Color color;

        public static void Spawn(Vector3 pos, Vector3 dir, Color color, float damage, float speed)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "OrbeDeTinta";
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.45f;
            var col = go.GetComponent<SphereCollider>();
            col.isTrigger = false;
            go.layer = 0;
            go.GetComponent<Renderer>().sharedMaterial = OasisMaterials.Glow(color, 3f);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var o = go.AddComponent<ArchivistOrb>();
            o.vel = dir.normalized * speed;
            o.damage = damage;
            o.color = color;
            ParticleFx.Trail(go.transform, color, 0.25f, 30f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            var player = PlayerHealth.Instance;
            if (player != null && !player.IsDead && life > 1.5f)
            {
                Vector3 to = player.transform.position + Vector3.up * 1.1f - transform.position;
                vel = Vector3.RotateTowards(vel, to.normalized * vel.magnitude, turn * Mathf.Deg2Rad * dt, 0f);
            }
            Vector3 step = vel * dt;
            transform.position += step;

            if (player != null && !player.IsDead && Vector3.Distance(transform.position, player.transform.position + Vector3.up * 1.1f) < 0.8f)
            {
                player.TakeDamage(damage, transform.position, gameObject);
                Pop();
                return;
            }
            foreach (var c in Physics.OverlapSphere(transform.position, 0.2f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (c.gameObject == gameObject) continue;
                if (c.GetComponentInParent<ArchivistBoss>() != null || c.GetComponentInParent<PlayerHealth>() != null) continue;
                Pop();
                return;
            }
            if (life <= 0f) Pop();
        }

        public void TakeDamage(float amount, Vector3 hitPoint, GameObject source) => Pop();

        void Pop()
        {
            ParticleFx.Burst(transform.position, color, 14, 3f, 0.2f, 0.4f);
            Destroy(gameObject);
        }
    }
}
