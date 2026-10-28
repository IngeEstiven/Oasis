using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// Bóveda de cofres: un cofre por categoría (azul, morado, rosa, dorado).
    /// Las categorías que aún no alcanzas salen grises y con candado.
    /// Se monta sola al empezar la partida, en fila a lo largo del eje X local de este objeto
    /// (los cofres miran hacia su +Z).
    /// </summary>
    public class ChestVault : MonoBehaviour
    {
        public float spacing = 2.7f;
        public string signText = "BÓVEDA DE COFRES";
        [Tooltip("Si hay un golem vivo, la bóveda aparece (sube del suelo) cuando lo derrotas.")]
        public bool appearAfterBoss = true;

        System.Collections.IEnumerator Start()
        {
            var boss = appearAfterBoss ? FindAnyObjectByType<GuardianBoss>() : null;
            if (boss != null && !boss.IsDead)
            {
                while (boss != null && !boss.IsDead) yield return new WaitForSeconds(0.5f);
                yield return new WaitForSeconds(4f);
                Build();
                foreach (Transform c in transform)
                {
                    Vector3 end = c.localPosition;
                    c.localPosition = end - Vector3.up * 2.5f;
                    Tween.LocalPosition(c, end, 2.2f, Ease.OutCubic);
                }
                ParticleFx.Dust(transform.position, spacing * 2f, 60);
                CameraShake.ShakeMain(0.25f);
                SynthAudio.Play(SynthAudio.Sound.Unlock, 0.9f, 0.7f);
                OasisHUD.Notify("¡Apareció la bóveda de cofres!", "Gasta ahí las monedas de los libros", NotifyKind.Item);
                yield break;
            }
            Build();
        }

        void Build()
        {
            int n = BookTiers.All.Length;
            for (int i = 0; i < n; i++)
            {
                // Vistos de frente: Aprendiz a la izquierda → Sol a la derecha
                float x = ((n - 1) * 0.5f - i) * spacing;
                Vector3 local = new Vector3(x, 0f, 0f);
                Vector3 world = transform.TransformPoint(local);
                // Apoya cada cofre en el suelo
                if (Physics.Raycast(world + Vector3.up * 2f, Vector3.down, out var hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    world = hit.point;
                ChestStation.Create(BookTiers.All[i], world, transform.rotation, transform);
            }
            BuildSign();
        }

        void BuildSign()
        {
            var stone = ProceduralTextures.Cached(ProceduralTextures.Kind.Stone, new Color(0.55f, 0.5f, 0.45f), 0.1f);
            var gold = OasisMaterials.Glow(new Color(1f, 0.8f, 0.35f), 1.4f);
            float width = spacing * BookTiers.All.Length;

            var sign = new GameObject("Letrero").transform;
            sign.SetParent(transform, false);
            sign.localPosition = new Vector3(0f, 3.4f, -0.6f);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(board.GetComponent<Collider>());
            board.transform.SetParent(sign, false);
            board.transform.localScale = new Vector3(Mathf.Min(width, 7f), 0.8f, 0.15f);
            board.GetComponent<Renderer>().sharedMaterial = stone;
            var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(trim.GetComponent<Collider>());
            trim.transform.SetParent(sign, false);
            trim.transform.localPosition = new Vector3(0f, -0.43f, 0f);
            trim.transform.localScale = new Vector3(Mathf.Min(width, 7f) + 0.1f, 0.06f, 0.18f);
            trim.GetComponent<Renderer>().sharedMaterial = gold;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var tgo = new GameObject("Texto");
            tgo.transform.SetParent(sign, false);
            tgo.transform.localPosition = new Vector3(0f, 0f, 0.09f);
            tgo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = tgo.AddComponent<TextMesh>();
            tm.text = signText;
            tm.font = font;
            tm.fontSize = 80;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.85f, 0.45f);
            tgo.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);
        }

        void OnDrawGizmos()
        {
            int n = BookTiers.All.Length;
            for (int i = 0; i < n; i++)
            {
                Gizmos.color = BookTiers.Tint(BookTiers.All[i]);
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawWireCube(new Vector3(((n - 1) * 0.5f - i) * spacing, 0.9f, 0f), new Vector3(1.3f, 1.2f, 0.9f));
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }

    /// <summary>Un cofre de la bóveda. E / Triángulo para comprarlo y abrirlo.</summary>
    public class ChestStation : Interactable
    {
        BookTier tier;
        Transform caseRoot, lid, padlock;
        TextMesh label;
        Light glow;
        Renderer[] bands;
        Material bandOn, bandOff, body, bodyLocked;
        Renderer[] bodyParts;
        float t, seed;
        bool opening;

        bool Unlocked => LibraryProgress.IsUnlocked(tier);
        int Price => BookTiers.ChestPrice(tier);

        public override string Prompt
        {
            get
            {
                if (!Unlocked) return tier == BookTier.Sol ? "Bloqueado · vence al Archivista" : $"Bloqueado · llega a la categoría {BookTiers.Name(tier)}";
                return $"Abrir {BookTiers.ChestName(tier)} · {Price} monedas";
            }
        }

        public override bool CanInteract => base.CanInteract && !opening && !CaseOpeningUI.IsOpen && Time.unscaledTime - CaseOpeningUI.ClosedAt > 0.5f;

        public static ChestStation Create(BookTier tier, Vector3 ground, Quaternion rot, Transform parent)
        {
            var go = new GameObject("Cofre_" + tier);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(ground, rot);
            var c = go.AddComponent<ChestStation>();
            c.tier = tier;
            c.proximityRadius = 1.9f;
            c.seed = Random.value * 10f;
            c.Build();
            return c;
        }


        protected override void OnEnable()
        {
            base.OnEnable();
            LibraryProgress.Changed += Refresh;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            LibraryProgress.Changed -= Refresh;
        }

        void Build()
        {
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.size = new Vector3(1.4f, 1.8f, 1.1f);

            Color tc = BookTiers.Tint(tier);
            var stone = ProceduralTextures.Cached(ProceduralTextures.Kind.Stone, new Color(0.6f, 0.56f, 0.5f), 0.1f);
            body = ProceduralTextures.Cached(ProceduralTextures.Kind.Metal, Color.Lerp(new Color(0.16f, 0.17f, 0.2f), tc, 0.15f), 0.6f, 1f, 0.7f);
            bodyLocked = ProceduralTextures.Cached(ProceduralTextures.Kind.Metal, new Color(0.25f, 0.25f, 0.26f), 0.3f, 1f, 0.3f);
            bandOn = OasisMaterials.Glow(tc, 2.2f);
            bandOff = OasisMaterials.Lit(new Color(0.35f, 0.35f, 0.37f));
            var gold = OasisMaterials.Glow(new Color(1f, 0.78f, 0.3f), 1.2f);

            // Pedestal
            Part(transform, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(1.5f, 0.2f, 1.2f), stone);
            Part(transform, PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 0f), new Vector3(1.3f, 0.03f, 1.05f), bandOn);

            // Maletín estilo CS
            caseRoot = new GameObject("Maletin").transform;
            caseRoot.SetParent(transform, false);
            caseRoot.localPosition = new Vector3(0f, 0.75f, 0f);

            var b1 = Part(caseRoot, PrimitiveType.Cube, Vector3.zero, new Vector3(1.2f, 0.42f, 0.78f), body);
            var bandA = Part(caseRoot, PrimitiveType.Cube, new Vector3(-0.36f, 0f, 0f), new Vector3(0.09f, 0.44f, 0.8f), bandOn);
            var bandB = Part(caseRoot, PrimitiveType.Cube, new Vector3(0.36f, 0f, 0f), new Vector3(0.09f, 0.44f, 0.8f), bandOn);
            var seam = Part(caseRoot, PrimitiveType.Cube, new Vector3(0f, 0.21f, 0f), new Vector3(1.22f, 0.025f, 0.8f), bandOn);
            Part(caseRoot, PrimitiveType.Cube, new Vector3(-0.2f, 0.17f, 0.4f), new Vector3(0.1f, 0.09f, 0.03f), gold);
            Part(caseRoot, PrimitiveType.Cube, new Vector3(0.2f, 0.17f, 0.4f), new Vector3(0.1f, 0.09f, 0.03f), gold);

            // Tapa con bisagra atrás
            lid = new GameObject("Tapa").transform;
            lid.SetParent(caseRoot, false);
            lid.localPosition = new Vector3(0f, 0.21f, -0.39f);
            var b2 = Part(lid, PrimitiveType.Cube, new Vector3(0f, 0.09f, 0.39f), new Vector3(1.2f, 0.18f, 0.78f), body);
            var bandC = Part(lid, PrimitiveType.Cube, new Vector3(-0.36f, 0.09f, 0.39f), new Vector3(0.09f, 0.19f, 0.8f), bandOn);
            var bandD = Part(lid, PrimitiveType.Cube, new Vector3(0.36f, 0.09f, 0.39f), new Vector3(0.09f, 0.19f, 0.8f), bandOn);
            // Asa
            Part(lid, PrimitiveType.Cube, new Vector3(-0.16f, 0.24f, 0.39f), new Vector3(0.05f, 0.12f, 0.05f), body);
            Part(lid, PrimitiveType.Cube, new Vector3(0.16f, 0.24f, 0.39f), new Vector3(0.05f, 0.12f, 0.05f), body);
            Part(lid, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0.39f), new Vector3(0.38f, 0.05f, 0.06f), body);

            // Emblema con el número de la categoría
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var eg = new GameObject("Emblema");
            eg.transform.SetParent(caseRoot, false);
            eg.transform.localPosition = new Vector3(0f, -0.03f, 0.4f);
            eg.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var em = eg.AddComponent<TextMesh>();
            em.text = tier == BookTier.Sol ? "IV" : new string('I', (int)tier + 1);
            em.font = font;
            em.fontSize = 64;
            em.characterSize = 0.03f;
            em.anchor = TextAnchor.MiddleCenter;
            em.color = Color.Lerp(tc, Color.white, 0.4f);
            eg.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);

            // Candado
            padlock = new GameObject("Candado").transform;
            padlock.SetParent(caseRoot, false);
            padlock.localPosition = new Vector3(0f, 0.05f, 0.47f);
            var lockMat = OasisMaterials.Shiny(new Color(0.75f, 0.6f, 0.25f), 0.8f, 0.9f);
            Part(padlock, PrimitiveType.Cube, Vector3.zero, new Vector3(0.22f, 0.2f, 0.08f), lockMat);
            var shackle = Part(padlock, PrimitiveType.Cylinder, new Vector3(0f, 0.14f, 0f), new Vector3(0.14f, 0.012f, 0.14f), lockMat);
            shackle.localRotation = Quaternion.Euler(90f, 0f, 0f);

            bands = new[] { bandA.GetComponent<Renderer>(), bandB.GetComponent<Renderer>(), seam.GetComponent<Renderer>(),
                            bandC.GetComponent<Renderer>(), bandD.GetComponent<Renderer>() };
            bodyParts = new[] { b1.GetComponent<Renderer>(), b2.GetComponent<Renderer>() };

            // Etiqueta flotante
            var lg = new GameObject("Etiqueta");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0f, 2.05f, 0f);
            label = lg.AddComponent<TextMesh>();
            label.font = font;
            label.fontSize = 56;
            label.characterSize = 0.03f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            lg.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);

            glow = caseRoot.gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = tc;
            glow.range = 3.5f;
            glow.intensity = 1.8f;
            glow.shadows = LightShadows.None;

            Refresh();
        }

        void Refresh()
        {
            if (label == null) return;
            bool on = Unlocked;
            foreach (var r in bands) r.sharedMaterial = on ? bandOn : bandOff;
            foreach (var r in bodyParts) r.sharedMaterial = on ? body : bodyLocked;
            padlock.gameObject.SetActive(!on);
            glow.enabled = on;
            label.text = on ? $"{BookTiers.ChestName(tier)}\n{Price} monedas" : $"{BookTiers.ChestName(tier)}\nBLOQUEADO";
            label.color = on ? Color.Lerp(BookTiers.Tint(tier), Color.white, 0.35f) : new Color(0.6f, 0.6f, 0.6f);
            if (on && Time.timeSinceLevelLoad > 1f)
            {
                ParticleFx.Burst(caseRoot.position, BookTiers.Tint(tier), 30, 4f, 0.25f, 0.6f);
                Juice.Punch(caseRoot, 0.25f, 0.5f, false);
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            if (!opening)
            {
                caseRoot.localPosition = new Vector3(0f, 0.8f + Mathf.Sin(t * 1.5f + seed) * 0.05f, 0f);
                caseRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.6f + seed) * 12f, 0f);
            }
            // La etiqueta siempre mira a la cámara
            var cam = Camera.main;
            if (cam != null && label != null)
                label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
        }

        public override void Interact(PlayerInteractor who)
        {
            if (!CanInteract) return;
            if (!Unlocked)
            {
                string why = tier == BookTier.Sol
                    ? "Encuentra el Códice del Sol y vence al Archivista"
                    : $"Lee los libros de la categoría anterior para llegar a {BookTiers.Name(tier)}";
                OasisHUD.Notify("Cofre bloqueado", why, NotifyKind.Danger);
                Juice.Punch(caseRoot, 0.1f, 0.3f, false);
                return;
            }
            var inv = PlayerInventory.Instance;
            if (inv == null || !inv.SpendCoins(Price))
            {
                int have = inv != null ? inv.Coins : 0;
                OasisHUD.Notify("Monedas insuficientes", $"Te faltan {Price - have} · consigue más libros", NotifyKind.Danger);
                return;
            }

            opening = true;
            SynthAudio.Play(SynthAudio.Sound.Coin, 0.7f);
            Tween.StopAll(onTarget: lid);
            Tween.LocalRotation(lid, Quaternion.Euler(-105f, 0f, 0f), 0.45f, Ease.OutBack);
            ParticleFx.Burst(caseRoot.position + Vector3.up * 0.4f, BookTiers.Tint(tier), 45, 5f, 0.25f, 0.8f);
            ParticleFx.Pillar(caseRoot.position, BookTiers.Tint(tier), 2.5f, 40, 0.5f);
            Juice.Delay(0.5f, () =>
            {
                if (this == null) return;
                CaseOpeningUI.Open(tier, () =>
                {
                    if (this == null) return;
                    Tween.LocalRotation(lid, Quaternion.identity, 0.35f, Ease.InQuad);
                    opening = false;
                });
            });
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
            return go.transform;
        }

        void OnDestroy()
        {
            if (lid != null) Tween.StopAll(onTarget: lid);
            if (caseRoot != null) Tween.StopAll(onTarget: caseRoot);
        }
    }
}
