using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// Libro flotante del reto. Tiene un color de tapa y una letra griega en la portada.
    /// Si no es el correcto, se convierte en un mímico. Si lo es, abre el ejercicio.
    /// </summary>
    public class ChallengeBook : Interactable
    {
        public string Title { get; private set; }
        public string ColorName { get; private set; }
        public Color CoverColor { get; private set; }
        public string Letter { get; private set; }
        public Color TierColor { get; private set; }
        public bool Legendary { get; private set; }

        LibraryChallenge owner;
        Transform visual, model;
        Light glowLight;
        float t, seed, evilUntil;
        bool gone;
        ParticleSystem evilAura;

        public override string Prompt => Legendary ? $"Tomar el {Title}" : $"Abrir «{Title}»";
        public override bool CanInteract => base.CanInteract && !gone && owner != null && owner.AcceptingBooks;

        public static ChallengeBook Create(LibraryChallenge owner, Vector3 pos, Quaternion facing,
                                           string title, string colorName, Color cover, string letter, float appearDelay,
                                           Color? tierColor = null, bool legendary = false)
        {
            var go = new GameObject("Libro_" + colorName + "_" + letter);
            go.transform.SetPositionAndRotation(pos, facing);
            var b = go.AddComponent<ChallengeBook>();
            b.owner = owner;
            b.Title = title;
            b.ColorName = colorName;
            b.CoverColor = cover;
            b.Letter = letter;
            b.TierColor = tierColor ?? Color.Lerp(cover, Color.white, 0.35f);
            b.Legendary = legendary;
            b.seed = Random.value * 10f;
            b.Build();
            Juice.PopIn(b.visual, 1f, 0.5f, appearDelay);
            return b;
        }

        void Build()
        {
            var col = gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.6f, 0.7f, 0.4f);

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            model = new GameObject("Modelo").transform;
            model.SetParent(visual, false);
            model.localScale = Vector3.one * (Legendary ? 1.8f : 1.15f);
            if (Legendary) col.size *= 1.6f;

            var coverMat = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, CoverColor, 0.3f);
            var paper = ProceduralTextures.Cached(ProceduralTextures.Kind.Pages, new Color(0.95f, 0.9f, 0.78f));
            var gold = OasisMaterials.Glow(new Color(1f, 0.8f, 0.35f), 1.6f);

            Part(PrimitiveType.Cube, new Vector3(0f, 0f, -0.045f), new Vector3(0.34f, 0.46f, 0.03f), coverMat);
            Part(PrimitiveType.Cube, new Vector3(0f, 0f, 0.045f), new Vector3(0.34f, 0.46f, 0.03f), coverMat);
            Part(PrimitiveType.Cube, new Vector3(-0.17f, 0f, 0f), new Vector3(0.035f, 0.46f, 0.12f), coverMat);
            Part(PrimitiveType.Cube, new Vector3(0.01f, 0f, 0f), new Vector3(0.31f, 0.43f, 0.065f), paper);
            // Esquinas doradas y placa de la letra
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                Part(PrimitiveType.Cube, new Vector3(c.x * 0.145f, c.y * 0.205f, 0.062f), new Vector3(0.05f, 0.05f, 0.008f), gold);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.062f), new Vector3(0.17f, 0.17f, 0.006f), gold);

            // Letra griega en la portada
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var textGo = new GameObject("Letra");
            textGo.transform.SetParent(model, false);
            textGo.transform.localPosition = new Vector3(0f, 0.02f, 0.067f);
            textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = textGo.AddComponent<TextMesh>();
            tm.text = Letter;
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = 0.022f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.12f, 0.06f, 0.02f);
            textGo.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);

            // Cinta marcapáginas con el color de la categoría
            var ribbon = OasisMaterials.Glow(TierColor, 2.2f);
            Part(PrimitiveType.Cube, new Vector3(0.06f, -0.27f, 0f), new Vector3(0.035f, 0.14f, 0.01f), ribbon);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.235f, 0f), new Vector3(0.3f, 0.012f, 0.07f), ribbon);

            glowLight = visual.gameObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = TierColor;
            glowLight.range = Legendary ? 6f : 2.5f;
            glowLight.intensity = Legendary ? 3f : 1.6f;
            if (Legendary)
            {
                var halo = ParticleFx.Trail(visual, TierColor, 0.25f, 0f);
                var em = halo.emission;
                em.rateOverTime = 25f;
                var sh = halo.shape;
                sh.radius = 0.6f;
            }
            glowLight.shadows = LightShadows.None;
        }

        void Part(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(model, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        void Update()
        {
            if (gone) return;
            t += Time.deltaTime;
            model.localPosition = Vector3.up * (Mathf.Sin(t * 1.6f + seed) * 0.06f);
            model.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f + seed) * 6f, Mathf.Sin(t * 0.7f + seed) * 25f, 0f);
            glowLight.intensity = 1.4f + Mathf.Sin(t * 2.5f + seed) * 0.4f;
            if (evilUntil > 0f)
            {
                if (Time.time < evilUntil)
                {
                    glowLight.color = new Color(1f, 0.1f, 0.1f);
                    glowLight.intensity = 3f + Mathf.Sin(t * 10f) * 1.2f;
                }
                else
                {
                    evilUntil = 0f;
                    glowLight.color = TierColor;
                    if (evilAura != null) Destroy(evilAura.gameObject);
                }
            }
        }

        /// <summary>Lámpara de la verdad: el libro malo brilla en rojo un rato.</summary>
        public void RevealEvil(float seconds)
        {
            if (gone) return;
            evilUntil = Time.time + seconds;
            if (evilAura == null)
            {
                evilAura = ParticleFx.Trail(visual, new Color(1f, 0.15f, 0.1f), 0.22f, 0f);
                var em = evilAura.emission;
                em.rateOverTime = 30f;
                var sh = evilAura.shape;
                sh.radius = 0.35f;
            }
        }

        /// <summary>Pista exacta: un rayo de luz encima del libro.</summary>
        public void ShowBeam(float seconds)
        {
            if (gone) return;
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "FX_RayoPista";
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.localPosition = Vector3.up * 5f;
            beam.transform.localScale = new Vector3(0.12f, 5f, 0.12f);
            var r = beam.GetComponent<Renderer>();
            r.sharedMaterial = OasisMaterials.Glow(new Color(1f, 0.85f, 0.35f), 3f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            var l = beam.AddComponent<Light>();
            l.color = new Color(1f, 0.85f, 0.35f);
            l.range = 6f;
            l.intensity = 3f;
            ParticleFx.Pillar(transform.position - Vector3.up * 1.2f, new Color(1f, 0.85f, 0.35f), 6f, 60, 0.4f);
            Destroy(beam, seconds);
        }

        public override void Interact(PlayerInteractor who)
        {
            if (!CanInteract) return;
            Juice.Punch(visual, 0.3f, 0.3f, false);
            owner.OnBookChosen(this);
        }

        /// <summary>Libro equivocado: estalla en páginas (el reto crea el mímico).</summary>
        public void Explode()
        {
            if (gone) return;
            gone = true;
            var paper = OasisMaterials.Lit(new Color(0.93f, 0.89f, 0.78f));
            for (int i = 0; i < 14; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "FX_Pagina";
                p.layer = 2;
                p.transform.position = visual.position + Random.insideUnitSphere * 0.2f;
                p.transform.rotation = Random.rotation;
                p.transform.localScale = new Vector3(0.22f, 0.005f, 0.3f);
                p.GetComponent<Renderer>().sharedMaterial = paper;
                var rb = p.AddComponent<Rigidbody>();
                rb.mass = 0.05f;
                rb.linearDamping = 2.5f;
                rb.linearVelocity = (Random.insideUnitSphere + Vector3.up) * 4f;
                rb.angularVelocity = Random.insideUnitSphere * 12f;
                Destroy(p, Random.Range(3f, 5f));
            }
            FxUtil.Burst(visual.position, new Color(0.35f, 0.1f, 0.5f), 1.6f, 0.3f);
            Tween.StopAll(onTarget: visual);
            Destroy(gameObject);
        }

        /// <summary>Libro correcto tras resolver el reto: sube, brilla y se "publica".</summary>
        public void Publish()
        {
            if (gone) return;
            gone = true;
            Tween.StopAll(onTarget: visual);
            var gold = new Color(1f, 0.85f, 0.35f);
            glowLight.color = gold;
            Tween.LocalPositionY(visual, 1.6f, 1.4f, Ease.OutCubic);
            Tween.Scale(visual, 1.7f, 1.4f, Ease.OutBack);
            Juice.Value(glowLight, 1.5f, 6f, 1.4f, (l, v) => l.intensity = v);
            Juice.Delay(1.5f, () =>
            {
                if (this == null) return;
                FxUtil.Burst(visual.position, gold, 3f, 0.4f);
                Tween.StopAll(onTarget: visual);
                Juice.PopOut(visual, 0.3f);
                Destroy(gameObject, 0.35f);
            });
        }

        /// <summary>Se desvanece (cuando el reto termina o se reordena).</summary>
        public void Dismiss()
        {
            if (gone) return;
            gone = true;
            Tween.StopAll(onTarget: visual);
            Juice.PopOut(visual, 0.3f);
            Destroy(gameObject, 0.35f);
        }

        void OnDestroy()
        {
            if (visual != null) Tween.StopAll(onTarget: visual);
            if (glowLight != null) Tween.StopAll(onTarget: glowLight);
        }
    }
}
