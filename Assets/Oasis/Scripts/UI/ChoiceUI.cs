using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Oasis
{
    /// <summary>
    /// Ventana de diálogo con opciones (la usa el bibliotecario).
    /// Mando: cruceta/stick + X. Teclado: flechas + Enter. Ratón: clic. Esc / Círculo cierra.
    /// </summary>
    public class ChoiceUI : MonoBehaviour
    {
        public struct Option
        {
            public string label;
            public bool enabled;
            public Option(string label, bool enabled = true) { this.label = label; this.enabled = enabled; }
        }

        static ChoiceUI inst;
        public static ChoiceUI Instance
        {
            get
            {
                if (inst == null) inst = new GameObject("ChoiceUI").AddComponent<ChoiceUI>();
                return inst;
            }
        }
        public static bool IsOpen => inst != null && inst.open;
        public static float ClosedAt { get; private set; } = -10f;

        const int MaxOptions = 5;
        static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
        static readonly Color ButtonColor = new Color(0.12f, 0.12f, 0.18f, 0.95f);

        Font font;
        CanvasGroup group;
        RectTransform card;
        Text title, body, footer;
        readonly Button[] buttons = new Button[MaxOptions];
        readonly Text[] labels = new Text[MaxOptions];
        bool open;
        float openedAt;
        Action<int> onChoose;
        OasisInput input;

        void Awake()
        {
            inst = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            gameObject.SetActive(false);
        }

        public void Show(string titleText, string bodyText, Option[] options, Action<int> callback)
        {
            EnsureEventSystem();
            gameObject.SetActive(true);
            open = true;
            openedAt = Time.unscaledTime;
            onChoose = callback;
            input = PlayerHealth.Instance != null ? PlayerHealth.Instance.GetComponent<OasisInput>() : null;

            title.text = titleText;
            body.text = bodyText;
            float bodyH = Mathf.Clamp(body.preferredHeight, 60f, 360f);
            int n = Mathf.Min(options.Length, MaxOptions);
            float y = -90f - bodyH - 24f;
            Button first = null;
            for (int i = 0; i < MaxOptions; i++)
            {
                bool used = i < n;
                buttons[i].gameObject.SetActive(used);
                if (!used) continue;
                labels[i].text = options[i].label;
                buttons[i].interactable = options[i].enabled;
                labels[i].color = options[i].enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                ((RectTransform)buttons[i].transform).anchoredPosition = new Vector2(0f, y - i * 66f);
                if (first == null && options[i].enabled) first = buttons[i];
            }
            card.sizeDelta = new Vector2(1000f, 90f + bodyH + 24f + n * 66f + 60f);

            // Navegación vertical entre las opciones activas
            for (int i = 0; i < n; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnUp = buttons[(i + n - 1) % n];
                nav.selectOnDown = buttons[(i + 1) % n];
                buttons[i].navigation = nav;
            }

            bool pad = input != null && input.UsingGamepad;
            footer.text = pad ? "Cruceta / stick: elegir   ·   <color=#7aa2ff>X</color>: aceptar   ·   <color=#ff7a7a>Círculo</color>: salir"
                              : "Ratón o flechas: elegir   ·   Enter / clic: aceptar   ·   Esc: salir";

            GameTime.SetModal(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            group.alpha = 0f;
            group.blocksRaycasts = true;
            Juice.Value(group, 0f, 1f, 0.2f, (g, v) => g.alpha = v, unscaled: true);
            Juice.PopIn(card, 1f, 0.3f, 0f, true);
            EventSystem.current.SetSelectedGameObject((first != null ? first : buttons[0]).gameObject);
        }

        void Update()
        {
            if (!open) return;
            if (Time.unscaledTime - openedAt > 0.2f && input != null &&
                (input.Pause.WasPressedThisFrame() || input.Dodge.WasPressedThisFrame()))
            {
                Choose(-1);
                return;
            }
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
                foreach (var b in buttons)
                    if (b.gameObject.activeSelf && b.interactable) { EventSystem.current.SetSelectedGameObject(b.gameObject); break; }
        }

        void Choose(int index)
        {
            if (!open) return;
            if (Time.unscaledTime - openedAt < 0.2f) return; // evita que el mismo botón que abrió elija
            open = false;
            ClosedAt = Time.unscaledTime;
            group.blocksRaycasts = false;
            // Se suelta el modo modal un instante después, para que el mismo botón no pause ni ataque
            Juice.Delay(0.08f, () =>
            {
                if (open) return;
                GameTime.SetModal(false);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }, true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Juice.Value(group, 1f, 0f, 0.15f, (g, v) => g.alpha = v, unscaled: true);
            Juice.Delay(0.16f, () => { if (!open) gameObject.SetActive(false); }, true);
            SynthAudio.Play(SynthAudio.Sound.Switch, 0.4f);
            var cb = onChoose;
            onChoose = null;
            cb?.Invoke(index);
        }

        // ------------------------------------------------------------------

        static void EnsureEventSystem()
        {
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
            var old = es.GetComponent<StandaloneInputModule>();
            if (old != null) old.enabled = false;
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null)
            {
                module = es.gameObject.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 205;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            var root = GetComponent<RectTransform>();

            var dim = Img("Fondo", root, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);

            var cardImg = Img("Tarjeta", root, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            card = cardImg.rectTransform;
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(1000f, 600f);
            var accent = Img("Borde", card, Gold);
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000, 6));
            accent.rectTransform.anchorMin = new Vector2(0f, 1f);
            accent.rectTransform.anchorMax = new Vector2(1f, 1f);
            accent.rectTransform.sizeDelta = new Vector2(0f, 6f);

            title = Txt("Titulo", card, "", 30, TextAnchor.MiddleCenter, Gold);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(940, 46));

            body = Txt("Texto", card, "", 23, TextAnchor.UpperLeft, Color.white);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -86), new Vector2(900, 360));

            for (int i = 0; i < MaxOptions; i++)
            {
                int index = i;
                var bImg = Img("Opcion" + i, card, ButtonColor);
                bImg.raycastTarget = true;
                Place(bImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -300 - i * 66), new Vector2(880, 56));
                var btn = bImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bImg;
                var colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.6f, 1.5f, 1.1f);
                colors.selectedColor = new Color(1.8f, 1.6f, 1.0f);
                colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
                colors.disabledColor = new Color(0.7f, 0.7f, 0.7f);
                colors.colorMultiplier = 2f;
                btn.colors = colors;
                btn.onClick.AddListener(() => Choose(index));
                buttons[i] = btn;
                labels[i] = Txt("Texto", bImg.rectTransform, "", 24, TextAnchor.MiddleLeft, Color.white);
                Stretch(labels[i].rectTransform);
                labels[i].rectTransform.offsetMin = new Vector2(24, 0);
            }

            footer = Txt("Ayuda", card, "", 18, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
            Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(940, 28));
            group.alpha = 0f;
            group.blocksRaycasts = false;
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
