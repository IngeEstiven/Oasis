using UnityEngine;
using UnityEngine.UI;

namespace Oasis
{
    /// <summary>
    /// HUD creado por código: vida del jugador, barra del jefe, avisos, mensajes y menú de pausa.
    /// No hace falta ponerlo en la escena: se crea solo la primera vez que se usa.
    /// </summary>
    public partial class OasisHUD : MonoBehaviour
    {
        static OasisHUD inst;
        public static OasisHUD Instance
        {
            get
            {
                if (inst == null)
                {
                    inst = FindAnyObjectByType<OasisHUD>();
                    if (inst == null) inst = new GameObject("OasisHUD").AddComponent<OasisHUD>();
                }
                return inst;
            }
        }

        static readonly Color bossRed = new Color(0.85f, 0.15f, 0.1f);
        static readonly Color lagColor = new Color(1f, 0.85f, 0.45f, 0.9f);

        Font font;
        RectTransform playerFill, playerLag, bossFill, bossLag;
        CanvasGroup bossGroup, bannerGroup, pauseGroup, promptGroup;
        Text bossName, bannerTitle, bannerSub, prompt, bossPhaseText, bossShieldText;
        Image bossFillImage;
        static readonly Color shieldBlue = new Color(0.55f, 0.8f, 1f);
        Image vignette;

        float playerValue = 1f, playerLagValue = 1f, bossValue = 1f, bossLagValue = 1f;
        float vignetteAlpha, bannerTimer, promptTimer;
        bool bossVisible;

        void Awake()
        {
            if (inst != null && inst != this) { Destroy(gameObject); return; }
            inst = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        // ---------- API pública ----------

        public void SetPlayerHealth(float normalized)
        {
            playerValue = Mathf.Clamp01(normalized);
            if (playerValue > playerLagValue) playerLagValue = playerValue;
            SetFill(playerFill, playerValue);
        }

        public void SetBossVisible(bool visible, string displayName = null)
        {
            bossVisible = visible;
            if (displayName != null) bossName.text = displayName.ToUpperInvariant();
        }

        public void SetBossHealth(float normalized)
        {
            bossValue = Mathf.Clamp01(normalized);
            if (bossValue > bossLagValue) bossLagValue = bossValue;
            SetFill(bossFill, bossValue);
        }

        /// <summary>Barra azul + texto mientras el jefe tiene escudo por sus esbirros.</summary>
        public void SetBossShield(bool shielded, int minions)
        {
            if (bossFillImage != null) bossFillImage.color = shielded ? shieldBlue : bossRed;
            bossShieldText.text = shielded ? $"ESCUDO ACTIVO — elimina a los esbirros ({minions})" : "";
        }

        public void SetBossPhase(string phaseName)
        {
            bossPhaseText.text = phaseName.ToUpperInvariant();
        }

        public void FlashDamage(float strength)
        {
            vignetteAlpha = Mathf.Max(vignetteAlpha, Mathf.Lerp(0.2f, 0.55f, strength));
        }

        public void ShowBanner(string title, string subtitle, float duration)
        {
            bannerTitle.text = title;
            bannerSub.text = subtitle ?? "";
            bannerTimer = duration;
        }

        /// <summary>Muestra un texto de interacción. Llamar cada frame mientras deba verse.</summary>
        public void ShowPrompt(string text)
        {
            if (prompt.text != text)
            {
                prompt.text = text;
                promptBg.sizeDelta = new Vector2(prompt.preferredWidth + 48f, 46f);
            }
            promptTimer = 0.12f;
        }

        public void SetPaused(bool paused)
        {
            pauseGroup.alpha = paused ? 1f : 0f;
        }

        // ---------- Bucle ----------

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            playerLagValue = Mathf.MoveTowards(playerLagValue, playerValue, 0.35f * dt);
            bossLagValue = Mathf.MoveTowards(bossLagValue, bossValue, 0.25f * dt);
            SetFill(playerLag, playerLagValue);
            SetFill(bossLag, bossLagValue);

            bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, bossVisible ? 1f : 0f, 2f * dt);

            bannerTimer -= dt;
            bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, bannerTimer > 0f ? 1f : 0f, 2.5f * dt);

            promptTimer -= dt;
            promptGroup.alpha = promptTimer > 0f ? 1f : 0f;

            vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, 0f, 1.2f * dt);
            var c = vignette.color; c.a = vignetteAlpha; vignette.color = c;

            UpdateExtras(dt);
            UpdateCombat(dt);
        }

        // ---------- Construcción ----------

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = GetComponent<RectTransform>();

            // Viñeta roja de daño
            vignette = Img("Daño", root, new Color(0.7f, 0f, 0f, 0f));
            Stretch(vignette.rectTransform);

            // Vida del jugador (abajo a la izquierda)
            var pbg = Img("VidaJugador", root, new Color(0f, 0f, 0f, 0.6f));
            Place(pbg.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 50), new Vector2(440, 24));
            playerLag = Fill(pbg.rectTransform, lagColor);
            playerFill = Fill(pbg.rectTransform, new Color(0.25f, 0.85f, 0.35f));
            var plabel = Txt("Etiqueta", pbg.rectTransform, "VIDA", 20, TextAnchor.LowerLeft);
            Place(plabel.rectTransform, new Vector2(0, 1), new Vector2(0, 0), new Vector2(2, 4), new Vector2(300, 26));

            // Barra del jefe (arriba al centro)
            var bossRoot = new GameObject("Jefe", typeof(RectTransform)).GetComponent<RectTransform>();
            bossRoot.SetParent(root, false);
            Place(bossRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(900, 110));
            bossGroup = bossRoot.gameObject.AddComponent<CanvasGroup>();
            bossGroup.alpha = 0f;
            bossName = Txt("Nombre", bossRoot, "GUARDIÁN", 30, TextAnchor.MiddleCenter);
            Place(bossName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900, 40));
            var bbg = Img("Barra", bossRoot, new Color(0f, 0f, 0f, 0.65f));
            Place(bbg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -46), new Vector2(900, 22));
            bossLag = Fill(bbg.rectTransform, lagColor);
            bossFill = Fill(bbg.rectTransform, bossRed);
            bossFillImage = bossFill.GetComponent<Image>();
            bossPhaseText = Txt("Fase", bossRoot, "", 20, TextAnchor.MiddleRight);
            Place(bossPhaseText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0, -4), new Vector2(300, 30));
            bossPhaseText.color = new Color(1f, 0.85f, 0.5f);
            bossShieldText = Txt("Escudo", bossRoot, "", 20, TextAnchor.MiddleCenter);
            Place(bossShieldText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -72), new Vector2(900, 28));
            bossShieldText.color = shieldBlue;

            // Mensaje grande central
            var banner = new GameObject("Mensaje", typeof(RectTransform)).GetComponent<RectTransform>();
            banner.SetParent(root, false);
            Place(banner, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 160));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerTitle = Txt("Titulo", banner, "", 64, TextAnchor.MiddleCenter);
            Place(bannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1400, 90));
            bannerSub = Txt("Sub", banner, "", 28, TextAnchor.MiddleCenter);
            Place(bannerSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1400, 50));

            // Texto de interacción
            var promptRoot = new GameObject("Interaccion", typeof(RectTransform)).GetComponent<RectTransform>();
            promptRoot.SetParent(root, false);
            Place(promptRoot, new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 40));
            promptGroup = promptRoot.gameObject.AddComponent<CanvasGroup>();
            promptGroup.alpha = 0f;
            var pbgImg = Img("Fondo", promptRoot, new Color(0f, 0f, 0f, 0.55f));
            promptBg = pbgImg.rectTransform;
            Place(promptBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 46));
            prompt = Txt("Texto", promptRoot, "", 26, TextAnchor.MiddleCenter);
            Stretch(prompt.rectTransform);

            // Pista de pausa
            var hint = Txt("Pista", root, "Options / Esc  —  Pausa y controles", 18, TextAnchor.LowerRight);
            Place(hint.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 20), new Vector2(600, 30));
            hint.color = new Color(1f, 1f, 1f, 0.6f);

            BuildExtras(root);
            BuildCombat(root);

            // Pausa
            var pause = Img("Pausa", root, new Color(0f, 0f, 0f, 0.75f));
            Stretch(pause.rectTransform);
            pauseGroup = pause.gameObject.AddComponent<CanvasGroup>();
            pauseGroup.alpha = 0f;
            pauseGroup.blocksRaycasts = false;
            var ptitle = Txt("Titulo", pause.rectTransform, "PAUSA", 72, TextAnchor.MiddleCenter);
            Place(ptitle.rectTransform, new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 100));

            var padText = Txt("Mando", pause.rectTransform,
                "<b>MANDO (DualSense / PS5)</b>\n\n" +
                "Stick izquierdo   —   Moverse\n" +
                "Stick derecho   —   Cámara\n" +
                "L3   —   Correr\n" +
                "X (Equis)   —   Saltar\n" +
                "Círculo   —   Esquivar\n" +
                "R2   —   Atacar\n" +
                "R1 / L2   —   Habilidades\n" +
                "Cuadrado   —   Definitiva\n" +
                "Cruceta arriba   —   Cambiar arma\n" +
                "L1   —   Beber poción  (◀ ▶ elegir)\n" +
                "Triángulo   —   Interactuar\n" +
                "Options   —   Pausa", 23, TextAnchor.UpperLeft);
            Place(padText.rectTransform, new Vector2(0.5f, 0.72f), new Vector2(1f, 1f), new Vector2(-60, 0), new Vector2(560, 480));

            var kbText = Txt("Teclado", pause.rectTransform,
                "<b>TECLADO Y RATÓN</b>\n\n" +
                "WASD   —   Moverse\n" +
                "Ratón   —   Cámara\n" +
                "Shift   —   Correr\n" +
                "Espacio   —   Saltar\n" +
                "Ctrl   —   Esquivar\n" +
                "Clic izquierdo   —   Atacar\n" +
                "Clic derecho / F   —   Habilidades\n" +
                "R   —   Definitiva\n" +
                "1 2 3 / Rueda   —   Cambiar arma\n" +
                "Q   —   Beber poción  (Tab elegir)\n" +
                "E   —   Interactuar\n" +
                "Esc   —   Pausa", 23, TextAnchor.UpperLeft);
            Place(kbText.rectTransform, new Vector2(0.5f, 0.72f), new Vector2(0f, 1f), new Vector2(60, 0), new Vector2(560, 480));

            var tip = Txt("Consejo", pause.rectTransform,
                "Consejo: bebe pociones antes del golem, usa la Nova de escarcha para frenarlo y guarda la definitiva para su última fase.", 22, TextAnchor.MiddleCenter);
            Place(tip.rectTransform, new Vector2(0.5f, 0.15f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 40));
            tip.color = new Color(1f, 0.85f, 0.5f);

            pauseStats = Txt("Progreso", pause.rectTransform, "", 24, TextAnchor.MiddleCenter);
            Place(pauseStats.rectTransform, new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 40));
            pauseStats.color = new Color(1f, 0.85f, 0.4f);

            BuildOverlay(root);
        }

        Image Img(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text Txt(string name, Transform parent, string text, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        RectTransform Fill(RectTransform parent, Color color)
        {
            var img = Img("Relleno", parent, color);
            var r = img.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(3, 3);
            r.offsetMax = new Vector2(-3, -3);
            return r;
        }

        static void SetFill(RectTransform r, float v)
        {
            if (r == null) return;
            r.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
            r.localScale = v <= 0.005f ? Vector3.zero : Vector3.one;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }
    }
}
