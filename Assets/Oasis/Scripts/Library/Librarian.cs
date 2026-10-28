using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// El bibliotecario: espíritu que cuida el Archivo. Dice en qué SECCIÓN está cada fragmento
    /// (nunca el título exacto) y vende ayudas: una pista exacta o la lámpara que revela los mímicos.
    /// </summary>
    public class Librarian : Interactable
    {
        LibraryChallenge owner;
        Transform visual, lantern;
        Light glow;
        float t;
        bool hasNews = true;
        Transform newsMark;

        public override string Prompt => "Hablar con el bibliotecario";
        public override bool CanInteract => base.CanInteract && !ChoiceUI.IsOpen && Time.unscaledTime - ChoiceUI.ClosedAt > 0.4f;

        public static Librarian Spawn(LibraryChallenge owner, Vector3 ground, Quaternion rot)
        {
            var go = new GameObject("Bibliotecario");
            go.transform.SetPositionAndRotation(ground, rot);
            var l = go.AddComponent<Librarian>();
            l.owner = owner;
            l.proximityRadius = 2.6f;
            l.Build();
            return l;
        }

        /// <summary>Muestra un "!" encima cuando tiene pistas nuevas (al empezar cada categoría).</summary>
        public void SetNews(bool news)
        {
            hasNews = news;
            if (newsMark != null) newsMark.gameObject.SetActive(news);
            if (news) Juice.Punch(visual, 0.2f, 0.4f, false);
        }

        void Build()
        {
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = Vector3.up * 1.1f;
            col.height = 2.2f;
            col.radius = 0.45f;
            col.isTrigger = true;

            var robe = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, new Color(0.12f, 0.3f, 0.35f), 0.2f, 2f);
            var robeDark = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, new Color(0.05f, 0.14f, 0.17f), 0.2f, 2f);
            var spirit = OasisMaterials.Glow(new Color(0.45f, 0.95f, 1f), 2.2f);
            var gold = OasisMaterials.Glow(new Color(1f, 0.8f, 0.35f), 1.3f);
            var paper = ProceduralTextures.Cached(ProceduralTextures.Kind.Pages, new Color(0.95f, 0.9f, 0.78f));
            var black = OasisMaterials.Lit(new Color(0.01f, 0.01f, 0.02f));

            visual = new GameObject("Cuerpo").transform;
            visual.SetParent(transform, false);
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(0.85f, 0.35f, 0.85f), robeDark);
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 0.9f, 0f), new Vector3(0.65f, 0.35f, 0.65f), robe);
            Part(visual, PrimitiveType.Sphere, new Vector3(0f, 1.35f, 0f), new Vector3(0.75f, 0.4f, 0.55f), robe);
            Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 0f), new Vector3(0.67f, 0.02f, 0.67f), gold);
            Part(visual, PrimitiveType.Sphere, new Vector3(0f, 1.7f, 0f), new Vector3(0.45f, 0.5f, 0.45f), robeDark);
            Part(visual, PrimitiveType.Sphere, new Vector3(0f, 1.68f, 0.1f), new Vector3(0.3f, 0.34f, 0.28f), black);
            Part(visual, PrimitiveType.Sphere, new Vector3(-0.06f, 1.72f, 0.22f), Vector3.one * 0.05f, spirit);
            Part(visual, PrimitiveType.Sphere, new Vector3(0.06f, 1.72f, 0.22f), Vector3.one * 0.05f, spirit);
            // Gafas redondas doradas
            var g1 = Part(visual, PrimitiveType.Cylinder, new Vector3(-0.07f, 1.72f, 0.24f), new Vector3(0.09f, 0.005f, 0.09f), gold);
            g1.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var g2 = Part(visual, PrimitiveType.Cylinder, new Vector3(0.07f, 1.72f, 0.24f), new Vector3(0.09f, 0.005f, 0.09f), gold);
            g2.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Libro abierto en las manos
            var book = new GameObject("Libro").transform;
            book.SetParent(visual, false);
            book.localPosition = new Vector3(0f, 1.15f, 0.42f);
            book.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            Part(book, PrimitiveType.Cube, new Vector3(-0.12f, 0f, 0f), new Vector3(0.24f, 0.02f, 0.32f), robeDark).localRotation = Quaternion.Euler(0f, 0f, 10f);
            Part(book, PrimitiveType.Cube, new Vector3(0.12f, 0f, 0f), new Vector3(0.24f, 0.02f, 0.32f), robeDark).localRotation = Quaternion.Euler(0f, 0f, -10f);
            Part(book, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.44f, 0.02f, 0.3f), paper);
            // Farol flotante
            lantern = new GameObject("Farol").transform;
            lantern.SetParent(visual, false);
            lantern.localPosition = new Vector3(0.6f, 1.6f, 0.2f);
            Part(lantern, PrimitiveType.Cube, Vector3.zero, new Vector3(0.16f, 0.22f, 0.16f), spirit);
            Part(lantern, PrimitiveType.Cube, new Vector3(0f, 0.13f, 0f), new Vector3(0.2f, 0.03f, 0.2f), gold);
            glow = lantern.gameObject.AddComponent<Light>();
            glow.color = new Color(0.45f, 0.95f, 1f);
            glow.range = 5f;
            glow.intensity = 2f;
            glow.shadows = LightShadows.None;

            // "!" cuando tiene pistas nuevas
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var mark = new GameObject("Aviso");
            mark.transform.SetParent(transform, false);
            mark.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            var tm = mark.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = "!";
            tm.fontSize = 90;
            tm.characterSize = 0.06f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(1f, 0.85f, 0.3f);
            mark.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);
            mark.AddComponent<FaceCamera>();
            newsMark = mark.transform;

            var nameGo = new GameObject("Nombre");
            nameGo.transform.SetParent(transform, false);
            nameGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var nm = nameGo.AddComponent<TextMesh>();
            nm.font = font;
            nm.text = "Bibliotecario";
            nm.fontSize = 48;
            nm.characterSize = 0.025f;
            nm.anchor = TextAnchor.MiddleCenter;
            nm.color = new Color(0.6f, 0.95f, 1f);
            nameGo.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);
            nameGo.AddComponent<FaceCamera>();

            var dust = ParticleFx.Trail(visual, new Color(0.45f, 0.95f, 1f), 0.15f, 0f);
            var em = dust.emission;
            em.rateOverTime = 8f;
            var sh = dust.shape;
            sh.radius = 0.5f;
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
            if (mat.IsKeywordEnabled("_EMISSION")) r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        void Update()
        {
            t += Time.deltaTime;
            visual.localPosition = Vector3.up * (0.15f + Mathf.Sin(t * 1.5f) * 0.08f);
            lantern.localPosition = new Vector3(0.6f, 1.6f + Mathf.Sin(t * 2.1f) * 0.06f, 0.2f);
            glow.intensity = 1.8f + Mathf.Sin(t * 3f) * 0.25f;
            if (newsMark != null && hasNews) newsMark.localPosition = new Vector3(0f, 2.55f + Mathf.Abs(Mathf.Sin(t * 3f)) * 0.12f, 0f);

            // Mira al jugador cuando está cerca
            var p = PlayerHealth.Instance;
            if (p != null)
            {
                Vector3 to = p.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude < 64f && to.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 120f * Time.deltaTime);
            }
        }

        public override void Interact(PlayerInteractor who)
        {
            if (!CanInteract || owner == null) return;
            Juice.Punch(visual, 0.15f, 0.3f, false);
            SynthAudio.Play(SynthAudio.Sound.Notify, 0.5f, 0.8f);
            OpenMenu();
        }

        void OpenMenu()
        {
            var info = owner.GetLibrarianInfo();
            var inv = PlayerInventory.Instance;
            int coins = inv != null ? inv.Coins : 0;

            string bodyText;
            var options = new List<ChoiceUI.Option>();
            var actions = new List<System.Action>();

            if (!info.active)
            {
                bodyText = info.message;
                options.Add(new ChoiceUI.Option("Adiós"));
                actions.Add(null);
            }
            else
            {
                owner.MarkBriefed();
                SetNews(false);
                bodyText = $"<color=#ffd166>Idea abandonada:</color> {info.ideaTitle}\n" +
                           $"<color=#ffd166>Avance:</color> {Bar(info.progress)} {info.progress}%\n\n" +
                           info.hints +
                           $"\n\n<size=19><color=#aaaaaa>Tienes {coins} monedas. Recuerda que también las necesitas para los cofres.</color></size>";

                options.Add(new ChoiceUI.Option("Gracias, voy a buscar"));
                actions.Add(null);
                options.Add(new ChoiceUI.Option($"Pista exacta: ilumina un fragmento — {info.hintPrice} monedas", info.canBuy && coins >= info.hintPrice));
                actions.Add(() => { if (owner.BuyExactHint()) Notify(); });
                options.Add(new ChoiceUI.Option($"Lámpara de la verdad: revela los mímicos 15 s — {info.lampPrice} monedas", info.canBuy && coins >= info.lampPrice));
                actions.Add(() => { if (owner.BuyTruthLamp()) Notify(); });
            }

            ChoiceUI.Instance.Show("EL BIBLIOTECARIO", bodyText, options.ToArray(), i =>
            {
                if (i >= 0 && i < actions.Count) actions[i]?.Invoke();
            });
        }

        void Notify()
        {
            SynthAudio.Play(SynthAudio.Sound.Coin, 0.7f);
            ParticleFx.Burst(lantern.position, new Color(0.45f, 0.95f, 1f), 30, 4f, 0.2f, 0.6f);
        }

        static string Bar(int pct)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(pct / 10f), 0, 10);
            return "<color=#4ade80>" + new string('|', filled * 2) + "</color><color=#444444>" + new string('|', (10 - filled) * 2) + "</color>";
        }
    }

    /// <summary>
    /// Vitrina del CRAI: aquí se "publican" las ideas que llegan al 100%.
    /// Muestra también las que ya restauraste en partidas anteriores.
    /// </summary>
    public class IdeaShowcase : MonoBehaviour
    {
        public static IdeaShowcase Instance { get; private set; }

        readonly Transform[] slots = new Transform[4];
        TextMesh plaque;
        readonly List<string> published = new List<string>();

        public static IdeaShowcase Spawn(Vector3 ground, Quaternion rot)
        {
            var go = new GameObject("Vitrina_CRAI");
            go.transform.SetPositionAndRotation(ground, rot);
            var s = go.AddComponent<IdeaShowcase>();
            s.Build();
            return s;
        }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Build()
        {
            var stone = ProceduralTextures.Cached(ProceduralTextures.Kind.Stone, new Color(0.7f, 0.66f, 0.6f), 0.15f);
            var wood = ProceduralTextures.Cached(ProceduralTextures.Kind.Wood, new Color(0.5f, 0.32f, 0.2f), 0.4f);
            var gold = OasisMaterials.Glow(new Color(1f, 0.8f, 0.35f), 1.3f);

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = new Vector3(1.8f, 1f, 1.8f);

            Part(transform, PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(1.7f, 0.45f, 1.7f), stone);
            Part(transform, PrimitiveType.Cylinder, new Vector3(0f, 0.92f, 0f), new Vector3(1.8f, 0.03f, 1.8f), wood);
            Part(transform, PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 0f), new Vector3(1.82f, 0.01f, 1.82f), gold);
            // Marco de "cristal": cuatro columnas doradas y un aro arriba
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Part(transform, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * 0.82f, 1.55f, Mathf.Sin(a) * 0.82f), new Vector3(0.05f, 0.6f, 0.05f), gold);
            }
            Part(transform, PrimitiveType.Cylinder, new Vector3(0f, 2.15f, 0f), new Vector3(1.75f, 0.02f, 1.75f), gold);

            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var slot = new GameObject("Hueco_" + i).transform;
                slot.SetParent(transform, false);
                slot.localPosition = new Vector3(Mathf.Cos(a) * 0.45f, 1.2f, Mathf.Sin(a) * 0.45f);
                slot.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
                slots[i] = slot;
                // Hueco vacío: pequeño soporte apagado
                Part(slot, PrimitiveType.Cube, new Vector3(0f, -0.22f, 0f), new Vector3(0.18f, 0.04f, 0.12f), stone);
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var pg = new GameObject("Placa");
            pg.transform.SetParent(transform, false);
            pg.transform.localPosition = new Vector3(0f, 2.9f, 0f);
            plaque = pg.AddComponent<TextMesh>();
            plaque.font = font;
            plaque.fontSize = 48;
            plaque.characterSize = 0.022f;
            plaque.anchor = TextAnchor.MiddleCenter;
            plaque.alignment = TextAlignment.Center;
            plaque.richText = true;
            pg.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);
            pg.AddComponent<FaceCamera>();

            // Lo ya restaurado en partidas anteriores
            var inv = PlayerInventory.Instance;
            if (inv != null)
                foreach (var t in BookTiers.All)
                    if (System.Linq.Enumerable.Contains(inv.PublishedBooks, ResearchIdeas.Title(t))) Place(t, false);
            RefreshPlaque();
        }

        /// <summary>Publica una idea (aparece su libro dorado en la vitrina).</summary>
        public void Publish(BookTier tier)
        {
            Place(tier, true);
            RefreshPlaque();
        }

        void Place(BookTier tier, bool animate)
        {
            string title = ResearchIdeas.Title(tier);
            if (published.Contains(title)) return;
            published.Add(title);
            var slot = slots[(int)tier];
            Color c = BookTiers.Tint(tier);
            var cover = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, Color.Lerp(c, new Color(1f, 0.8f, 0.3f), 0.4f), 0.45f);
            var paper = ProceduralTextures.Cached(ProceduralTextures.Kind.Pages, new Color(0.95f, 0.9f, 0.78f));
            var book = new GameObject("Idea_" + tier).transform;
            book.SetParent(slot, false);
            Part(book, PrimitiveType.Cube, Vector3.zero, new Vector3(0.26f, 0.34f, 0.06f), cover);
            Part(book, PrimitiveType.Cube, new Vector3(0.01f, 0f, 0f), new Vector3(0.24f, 0.32f, 0.065f), paper);
            Part(book, PrimitiveType.Cube, new Vector3(0f, 0f, 0.034f), new Vector3(0.12f, 0.12f, 0.004f), OasisMaterials.Glow(c, 2.5f));
            var l = book.gameObject.AddComponent<Light>();
            l.color = c;
            l.range = 1.6f;
            l.intensity = 1.5f;
            l.shadows = LightShadows.None;
            book.gameObject.AddComponent<Spinner>();
            if (animate)
            {
                book.localScale = Vector3.zero;
                Juice.PopIn(book, 1f, 0.7f, 0.2f);
                ParticleFx.Pillar(slot.position - Vector3.up * 0.3f, c, 2.5f, 60, 0.4f);
                ParticleFx.Burst(slot.position, new Color(1f, 0.85f, 0.4f), 40, 4f, 0.2f, 0.8f);
            }
        }

        void RefreshPlaque()
        {
            string txt = "<color=#ffd166>VITRINA DEL CRAI</color>\n<size=36>Ideas restauradas por los guardianes</size>";
            foreach (var t in BookTiers.All)
            {
                bool done = published.Contains(ResearchIdeas.Title(t));
                string hex = done ? BookTiers.Hex(t) : "#666666";
                txt += $"\n<size=34><color={hex}>{(done ? "●" : "○")} {ResearchIdeas.Short(t)}</color>{(done ? "  <color=#aaaaaa>· Guardián</color>" : "")}</size>";
            }
            plaque.text = txt;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }
    }

    /// <summary>Gira y flota suavemente (libros de la vitrina).</summary>
    public class Spinner : MonoBehaviour
    {
        float t, seed;
        void Awake() => seed = Random.value * 10f;
        void Update()
        {
            t += Time.deltaTime;
            transform.localRotation = Quaternion.Euler(0f, t * 35f, 0f);
            transform.localPosition = Vector3.up * Mathf.Sin(t * 1.4f + seed) * 0.04f;
        }
    }
}
