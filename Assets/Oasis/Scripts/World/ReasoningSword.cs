using System.Collections;
using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// Espada del Razonamiento: flota en algún punto del mapa con un rayo dorado que se ve de lejos.
    /// Al recogerla dura exactamente 60 s (constante); después reaparece en OTRO punto del mapa.
    /// Solo hay una a la vez.
    /// </summary>
    public class ReasoningSword : Interactable
    {
        public static ReasoningSword Current { get; private set; }
        static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

        Transform visual;
        float t;
        bool taken;

        public override string Prompt => "Tomar la Espada del Razonamiento (60 s)";
        public override bool CanInteract => base.CanInteract && !taken;

        // ------------------------------------------------------------------
        // Aparición automática al empezar la partida

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (Object.FindAnyObjectByType<PlayerCombat>() == null) return;
            new GameObject("[EspadaDelRazonamiento]").AddComponent<SwordSpawner>();
        }

        class SwordSpawner : MonoBehaviour
        {
            IEnumerator Start()
            {
                var nav = new NavSteer(false);
                float timeout = Time.time + 20f;
                while (!nav.Ready && Time.time < timeout) yield return new WaitForSeconds(0.5f);
                var p = PlayerHealth.Instance;
                RespawnElsewhere(p != null ? p.transform.position : Vector3.zero, 0f);
                Destroy(gameObject);
            }
        }

        /// <summary>Hace aparecer la espada en un sitio nuevo, lejos de 'avoid'.</summary>
        public static void RespawnElsewhere(Vector3 avoid, float delay = 4f)
        {
            if (Current != null && !Current.taken) return;
            var host = new GameObject("[EspadaReaparece]");
            host.AddComponent<DelayedSpawn>().Begin(avoid, delay);
        }

        class DelayedSpawn : MonoBehaviour
        {
            public void Begin(Vector3 avoid, float delay) => StartCoroutine(Run(avoid, delay));

            IEnumerator Run(Vector3 avoid, float delay)
            {
                if (delay > 0f) yield return new WaitForSeconds(delay);
                Vector3 pos = PickSpot(avoid);
                Spawn(pos);
                OasisHUD.Notify("La Espada del Razonamiento apareció", "Busca el rayo dorado", NotifyKind.Item);
                Destroy(gameObject);
            }
        }

        /// <summary>Punto al azar del mapa (en el NavMesh de la arena o en la biblioteca), a más de 15 m de 'avoid'.</summary>
        static Vector3 PickSpot(Vector3 avoid)
        {
            var nav = new NavSteer(false);
            var centers = new System.Collections.Generic.List<(Vector3 c, float r)>();
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            if (boss != null) centers.Add((boss.transform.position, 28f));
            else if (BossArena.Instance != null) centers.Add((BossArena.Instance.transform.position, 28f));
            var lib = Object.FindAnyObjectByType<LibraryChallenge>();
            var door = Object.FindAnyObjectByType<KeyLockedDoor>();
            if (lib != null && (door == null || door.Unlocked)) centers.Add((lib.transform.position, lib.autoRadius * 0.7f));
            if (centers.Count == 0) return avoid + Vector3.forward * 10f;

            Vector3 best = centers[0].c;
            float bestDist = -1f;
            for (int i = 0; i < 40; i++)
            {
                var (c, r) = centers[Random.Range(0, centers.Count)];
                Vector2 rnd = Random.insideUnitCircle * r;
                Vector3 p = c + new Vector3(rnd.x, 0f, rnd.y);
                if (nav.Ready)
                {
                    if (!nav.NearestPoint(p, 4f, out p)) continue;
                }
                else if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out var hit, 30f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    p = hit.point;
                else continue;
                float d = Vector3.Distance(p, avoid);
                if (d >= 15f) return p;
                if (d > bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        public static ReasoningSword Spawn(Vector3 ground)
        {
            var go = new GameObject("EspadaDelRazonamiento");
            go.transform.position = ground;
            var s = go.AddComponent<ReasoningSword>();
            s.proximityRadius = 2.4f;
            s.Build();
            Current = s;
            return s;
        }

        void Build()
        {
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.8f;
            col.center = Vector3.up * 1.2f;

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            visual.localPosition = Vector3.up * 1.2f;

            var metal = ProceduralTextures.Cached(ProceduralTextures.Kind.Metal, new Color(0.9f, 0.9f, 0.95f), 0.85f, 1f, 0.9f);
            var glow = OasisMaterials.Glow(Gold, 2.5f);
            var leather = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, new Color(0.35f, 0.18f, 0.1f), 0.2f, 2f);
            Part(visual, new Vector3(0f, 0.45f, 0f), new Vector3(0.09f, 1.1f, 0.02f), metal);
            Part(visual, new Vector3(0f, 0.45f, 0f), new Vector3(0.02f, 1.06f, 0.025f), glow);
            Part(visual, new Vector3(0f, -0.12f, 0f), new Vector3(0.32f, 0.05f, 0.07f), glow);
            Part(visual, new Vector3(0f, -0.3f, 0f), new Vector3(0.05f, 0.3f, 0.05f), leather);
            Part(visual, new Vector3(0f, -0.48f, 0f), new Vector3(0.08f, 0.08f, 0.08f), glow);

            // Rayo dorado que se ve de lejos
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.localPosition = Vector3.up * 12f;
            beam.transform.localScale = new Vector3(0.15f, 12f, 0.15f);
            var br = beam.GetComponent<Renderer>();
            br.sharedMaterial = OasisMaterials.Glow(Gold, 2f);
            br.shadowCastingMode = ShadowCastingMode.Off;

            var l = visual.gameObject.AddComponent<Light>();
            l.color = Gold;
            l.range = 6f;
            l.intensity = 2.5f;
            l.shadows = LightShadows.None;

            var sparks = ParticleFx.Trail(visual, Gold, 0.15f, 0f);
            var em = sparks.emission;
            em.rateOverTime = 20f;
            var sh = sparks.shape;
            sh.radius = 0.5f;

            ParticleFx.Pillar(transform.position, Gold, 6f, 80, 0.6f);
            Juice.PopIn(visual, 1f, 0.6f);
        }

        static void Part(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void Update()
        {
            if (taken) return;
            t += Time.deltaTime;
            visual.localPosition = Vector3.up * (1.2f + Mathf.Sin(t * 2f) * 0.12f);
            visual.localRotation = Quaternion.Euler(0f, t * 90f, 12f);
        }

        public override void Interact(PlayerInteractor who)
        {
            if (taken) return;
            var pc = who != null ? who.GetComponent<PlayerCombat>() : Object.FindAnyObjectByType<PlayerCombat>();
            if (pc == null) return;
            taken = true;
            pc.GrantSword();
            SynthAudio.Play(SynthAudio.Sound.Ultimate, 0.6f, 1.3f);
            ParticleFx.Burst(visual.position, Gold, 50, 6f, 0.25f, 0.7f);
            ImpactFrame.Play(0.3f, Gold);
            Tween.StopAll(onTarget: visual);
            Destroy(gameObject, 0.05f);
        }

        void OnDestroy()
        {
            if (visual != null) Tween.StopAll(onTarget: visual);
            if (Current == this && !taken) Current = null;
        }
    }
}
