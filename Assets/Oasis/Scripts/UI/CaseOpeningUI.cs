using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Oasis
{
    /// <summary>
    /// Apertura de cofre estilo CS: una ruleta horizontal de premios que frena poco a poco
    /// hasta caer en uno. Puede salir "Nada". E / Triángulo / clic para saltar o continuar.
    /// </summary>
    public class CaseOpeningUI : MonoBehaviour
    {
        static CaseOpeningUI inst;
        public static bool IsOpen => inst != null && inst.open;
        /// <summary>Momento en que se cerró (para que el mismo botón no vuelva a abrir el cofre).</summary>
        public static float ClosedAt { get; private set; } = -10f;

        const int CardCount = 62;
        const int WinIndex = 52;
        const float Spacing = 204f;
        const float CardW = 192f, CardH = 214f;
        const float SpinTime = 6.2f;

        Font font;
        CanvasGroup group;
        RectTransform strip, resultRoot, frame;
        Text title, subtitle, resultName, resultCategory, footer;
        Image resultBar, frameGlow;
        readonly List<RectTransform> cards = new List<RectTransform>();

        bool open, spinning, done;
        float elapsed, targetX, readyAt;
        int lastTick;
        LootItem win;
        BookTier tier;
        Action onClosed;
        OasisInput input;

        public static void Open(BookTier tier, Action onClosed)
        {
            if (inst == null) inst = new GameObject("CaseOpeningUI").AddComponent<CaseOpeningUI>();
            inst.Begin(tier, onClosed);
        }

        void Awake()
        {
            inst = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------

        void Begin(BookTier t, Action closed)
        {
            gameObject.SetActive(true);
            tier = t;
            onClosed = closed;
            open = true;
            spinning = true;
            done = false;
            elapsed = 0f;
            lastTick = 0;
            input = PlayerHealth.Instance != null ? PlayerHealth.Instance.GetComponent<OasisInput>() : null;

            Color tc = BookTiers.Tint(t);
            title.text = BookTiers.ChestName(t).ToUpperInvariant();
            title.color = Color.Lerp(tc, Color.white, 0.25f);
            subtitle.text = $"Probabilidad de cofre vacío: {BookTiers.NothingChance(t) * 100f:0}%";
            frameGlow.color = new Color(tc.r, tc.g, tc.b, 0.9f);
            resultRoot.gameObject.SetActive(false);
            footer.text = Glyph() + "  Saltar";

            // Premio real + relleno de la ruleta
            win = ChestLoot.Roll(t);
            foreach (var c in cards) Destroy(c.gameObject);
            cards.Clear();
            for (int i = 0; i < CardCount; i++)
                cards.Add(MakeCard(i == WinIndex ? win : Filler(t), i));

            strip.anchoredPosition = Vector2.zero;
            targetX = -(WinIndex * Spacing) + UnityEngine.Random.Range(-CardW * 0.42f, CardW * 0.42f);

            GameTime.SetModal(true);
            group.alpha = 0f;
            Juice.Value(group, 0f, 1f, 0.25f, (g, v) => g.alpha = v, unscaled: true);
            Juice.PopIn(frame, 1f, 0.35f, 0f, true);
            SynthAudio.Play(SynthAudio.Sound.Unlock, 0.8f);
        }

        static LootItem Filler(BookTier t)
        {
            // Para que la ruleta luzca, de vez en cuando se ven premios raros pasar
            if (UnityEngine.Random.value < 0.08f)
            {
                var table = ChestLoot.Table(t);
                table.Sort((a, b) => b.rarity.CompareTo(a.rarity));
                return table[0];
            }
            return ChestLoot.Roll(t);
        }

        void Update()
        {
            if (!open) return;
            float dt = Time.unscaledDeltaTime;

            bool pressed = input != null && (input.Interact.WasPressedThisFrame() || input.Jump.WasPressedThisFrame() || input.Attack.WasPressedThisFrame());

            if (spinning)
            {
                if (pressed && elapsed > 0.4f) elapsed = Mathf.Max(elapsed, SpinTime - 0.35f); // saltar
                elapsed += dt;
                float k = Mathf.Clamp01(elapsed / SpinTime);
                float e = 1f - Mathf.Pow(1f - k, 4f);
                float x = targetX * e;
                strip.anchoredPosition = new Vector2(x, 0f);

                int tick = Mathf.FloorToInt((-x + Spacing * 0.5f) / Spacing);
                if (tick != lastTick)
                {
                    lastTick = tick;
                    SynthAudio.Play(SynthAudio.Sound.Switch, 0.22f, 1.5f + (1f - k) * 0.3f);
                }
                if (k >= 1f) Finish();
                return;
            }

            if (done && Time.unscaledTime >= readyAt && pressed) Close();
        }

        void Finish()
        {
            spinning = false;
            done = true;
            readyAt = Time.unscaledTime + 0.7f;

            var card = cards[WinIndex];
            card.SetAsLastSibling();
            Juice.Punch(card, 0.18f, 0.5f, true);
            Color rc = ChestLoot.RarityColor(win.rarity);

            resultRoot.gameObject.SetActive(true);
            resultName.text = win.kind == LootKind.Nada ? "COFRE VACÍO" : win.Name.ToUpperInvariant();
            resultName.color = win.kind == LootKind.Nada ? new Color(1f, 0.4f, 0.4f) : Color.Lerp(rc, Color.white, 0.3f);
            resultCategory.text = win.kind == LootKind.Nada ? "Consigue más libros para obtener más" : win.Category;
            resultBar.color = rc;
            Juice.PopIn(resultRoot, 1f, 0.4f, 0f, true);
            footer.text = Glyph() + "  Continuar";

            if (win.kind == LootKind.Nada)
            {
                SynthAudio.Play(SynthAudio.Sound.Error, 0.8f, 0.8f);
                GamepadFeedback.Rumble(0.5f, 0.2f, 0.25f);
            }
            else
            {
                SynthAudio.Play(win.rarity >= 4 ? SynthAudio.Sound.Ultimate : SynthAudio.Sound.Success, 0.9f);
                OasisHUD.Instance.ImpactFlash(win.rarity >= 4 ? 0.6f : 0.3f, rc);
                GamepadFeedback.Rumble(0.3f, 0.6f, win.rarity >= 4 ? 0.6f : 0.25f);
            }
            ChestLoot.Grant(win);
        }

        void Close()
        {
            open = false;
            ClosedAt = Time.unscaledTime;
            Juice.Value(group, 1f, 0f, 0.2f, (g, v) => g.alpha = v, unscaled: true);
            Juice.Delay(0.22f, () =>
            {
                if (!open) gameObject.SetActive(false);
                GameTime.SetModal(false);
                var cb = onClosed;
                onClosed = null;
                cb?.Invoke();
            }, true);
        }

        string Glyph() => input != null && input.UsingGamepad ? "<color=#7aa2ff>X</color> / <color=#7aa2ff>Triángulo</color>" : "<color=#ffd166>E</color> / clic";

        // ------------------------------------------------------------------

        RectTransform MakeCard(LootItem item, int index)
        {
            Color rc = ChestLoot.RarityColor(item.rarity);
            var bg = Img("Premio", strip, Color.Lerp(new Color(0.08f, 0.08f, 0.11f), rc, 0.22f));
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(CardW, CardH);
            rt.anchoredPosition = new Vector2(index * Spacing, 0f);

            var shine = Img("Brillo", rt, new Color(rc.r, rc.g, rc.b, 0.18f));
            Place(shine.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(CardW, CardH * 0.55f));

            var big = Txt("Valor", rt, item.Big, item.Big.Length > 4 ? 40 : 52, TextAnchor.MiddleCenter, Color.Lerp(rc, Color.white, 0.45f));
            Place(big.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(CardW, 80));

            var name = Txt("Nombre", rt, item.Name, 19, TextAnchor.UpperCenter, Color.white);
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(CardW - 16, 72));

            var bar = Img("Rareza", rt, rc);
            Place(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(CardW, 10));
            return rt;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 210;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var root = GetComponent<RectTransform>();

            var dim = Img("Fondo", root, new Color(0f, 0f, 0f, 0.82f));
            Stretch(dim.rectTransform);

            title = Txt("Titulo", root, "", 56, TextAnchor.MiddleCenter, Color.white);
            Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1400, 80));
            subtitle = Txt("Sub", root, "", 22, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
            Place(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 278), new Vector2(1400, 30));

            // Marco de la ruleta
            frameGlow = Img("Marco", root, Color.white);
            frame = frameGlow.rectTransform;
            Place(frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(1612, 262));
            var inner = Img("Interior", frame, new Color(0.03f, 0.03f, 0.05f, 1f));
            Place(inner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 250));
            inner.gameObject.AddComponent<RectMask2D>();

            strip = new GameObject("Tira", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(inner.rectTransform, false);
            strip.anchorMin = strip.anchorMax = new Vector2(0.5f, 0.5f);
            strip.pivot = new Vector2(0f, 0.5f);
            strip.sizeDelta = new Vector2(CardCount * Spacing, CardH);

            // Sombras laterales (efecto de profundidad)
            var shadeL = Img("SombraIzq", inner.rectTransform, new Color(0f, 0f, 0f, 0.55f));
            Place(shadeL.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(220, 250));
            var shadeR = Img("SombraDer", inner.rectTransform, new Color(0f, 0f, 0f, 0.55f));
            Place(shadeR.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(220, 250));

            // Marcador central
            var marker = Img("Marcador", frame, new Color(1f, 0.82f, 0.3f));
            Place(marker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5, 290));
            for (int i = 0; i < 2; i++)
            {
                var tri = Img("Punta", frame, new Color(1f, 0.82f, 0.3f));
                Place(tri.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, i == 0 ? 146 : -146), new Vector2(22, 22));
                tri.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            // Resultado
            var res = Img("Resultado", root, new Color(0.05f, 0.05f, 0.08f, 0.95f));
            resultRoot = res.rectTransform;
            Place(resultRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(900, 150));
            resultBar = Img("Barra", resultRoot, Color.white);
            Place(resultBar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900, 8));
            resultName = Txt("Nombre", resultRoot, "", 46, TextAnchor.MiddleCenter, Color.white);
            Place(resultName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(880, 64));
            resultCategory = Txt("Categoria", resultRoot, "", 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
            Place(resultCategory.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 20), new Vector2(880, 36));

            footer = Txt("Ayuda", root, "", 22, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.65f));
            Place(footer.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -300), new Vector2(900, 30));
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

        Text Txt(string name, Transform parent, string text, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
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
