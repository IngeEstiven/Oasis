using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Oasis
{
    /// <summary>
    /// Ventana del ejercicio: pregunta + 4 respuestas + temporizador.
    /// Se maneja con mando (cruceta/stick + X), con teclado (flechas + Enter) o con el ratón.
    /// Mientras está abierta el juego se congela.
    /// </summary>
    public class ChallengeUI : MonoBehaviour
    {
        static ChallengeUI inst;
        public static ChallengeUI Instance
        {
            get
            {
                if (inst == null) inst = new GameObject("ChallengeUI").AddComponent<ChallengeUI>();
                return inst;
            }
        }

        public static bool IsOpen => inst != null && inst.open;

        static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
        static readonly Color ButtonColor = new Color(0.12f, 0.12f, 0.18f, 0.95f);
        static readonly Color Right = new Color(0.2f, 0.75f, 0.35f);
        static readonly Color Wrong = new Color(0.85f, 0.2f, 0.2f);

        Font font;
        CanvasGroup group;
        RectTransform card, timerFill;
        Text title, question, footer, timerText;
        readonly Button[] buttons = new Button[4];
        readonly Text[] labels = new Text[4];

        bool open, answered;
        int correct;
        float timeLeft, timeLimit;
        Action<bool> onResult;

        void Awake()
        {
            inst = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------

        public void Show(ChallengeQuestions.Question q, int correctIndex, string bookTitle, float seconds, Action<bool> callback)
        {
            EnsureEventSystem();
            gameObject.SetActive(true);
            open = true;
            answered = false;
            correct = correctIndex;
            onResult = callback;
            timeLimit = timeLeft = seconds;

            title.text = $"RETO DEL ARCHIVO  ·  «{bookTitle}»";
            question.text = q.text;
            string[] letters = { "A", "B", "C", "D" };
            for (int i = 0; i < 4; i++)
            {
                labels[i].text = $"<color=#ffd166>{letters[i]})</color>   {q.options[i]}";
                buttons[i].interactable = true;
                buttons[i].GetComponent<Image>().color = ButtonColor;
                buttons[i].transform.localScale = Vector3.one;
            }

            var pad = PlayerHealth.Instance != null ? PlayerHealth.Instance.GetComponent<OasisInput>() : null;
            footer.text = pad != null && pad.UsingGamepad
                ? "Cruceta / stick: elegir   ·   <color=#7aa2ff>X</color>: responder"
                : "Ratón o flechas: elegir   ·   Enter / clic: responder";

            GameTime.SetModal(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            group.alpha = 0f;
            group.blocksRaycasts = true;
            Juice.Value(group, 0f, 1f, 0.25f, (g, v) => g.alpha = v, unscaled: true);
            Juice.PopIn(card, 1f, 0.4f, 0f, true);
            EventSystem.current.SetSelectedGameObject(buttons[0].gameObject);
        }

        void Update()
        {
            if (!open || answered) return;

            timeLeft -= Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(timeLeft / timeLimit);
            timerFill.anchorMax = new Vector2(k, 1f);
            timerFill.GetComponent<Image>().color = Color.Lerp(Wrong, Gold, k);
            timerText.text = Mathf.CeilToInt(Mathf.Max(0f, timeLeft)).ToString();
            if (timeLeft <= 0f) Answer(-1);

            // Si el mando pierde la selección (por ejemplo tras un clic fuera), la recuperamos.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
                EventSystem.current.SetSelectedGameObject(buttons[0].gameObject);
        }

        void Answer(int index)
        {
            if (answered) return;
            answered = true;
            bool ok = index == correct;

            foreach (var b in buttons) b.interactable = false;
            buttons[correct].GetComponent<Image>().color = Right;
            Juice.Punch(buttons[correct].transform, 0.12f, 0.4f);
            if (!ok && index >= 0)
            {
                buttons[index].GetComponent<Image>().color = Wrong;
                Juice.Punch(buttons[index].transform, 0.12f, 0.4f);
            }
            title.text = ok ? "<color=#4ade80>¡CORRECTO!</color>" : (index < 0 ? "<color=#ff6b6b>¡SE ACABÓ EL TIEMPO!</color>" : "<color=#ff6b6b>INCORRECTO</color>");
            GamepadFeedback.Rumble(ok ? 0.2f : 0.6f, ok ? 0.5f : 0.3f, 0.2f);
            SynthAudio.Play(ok ? SynthAudio.Sound.Success : SynthAudio.Sound.Error, 0.8f);

            Juice.Delay(1.3f, () => Close(ok), true);
        }

        void Close(bool ok)
        {
            open = false;
            group.blocksRaycasts = false;
            Juice.Value(group, 1f, 0f, 0.2f, (g, v) => g.alpha = v, unscaled: true);
            Juice.Delay(0.22f, () =>
            {
                if (!open) gameObject.SetActive(false);
            }, true);

            GameTime.SetModal(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            var cb = onResult;
            onResult = null;
            cb?.Invoke(ok);
        }

        // ------------------------------------------------------------------

        static void EnsureEventSystem()
        {
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (es == null)
                es = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();

            // El módulo viejo no entiende el DualSense: usamos el del Input System.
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
            canvas.sortingOrder = 200;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            var root = GetComponent<RectTransform>();

            var dim = Img("Fondo", root, new Color(0f, 0f, 0f, 0.7f));
            Stretch(dim.rectTransform);

            var cardImg = Img("Tarjeta", root, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            card = cardImg.rectTransform;
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980, 640));
            var accent = Img("Borde", card, Gold);
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(980, 6));

            title = Txt("Titulo", card, "", 26, TextAnchor.MiddleCenter, Gold);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(920, 40));

            question = Txt("Pregunta", card, "", 34, TextAnchor.MiddleCenter, Color.white);
            question.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(question.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(900, 120));

            // Temporizador
            var tbg = Img("Tiempo", card, new Color(0f, 0f, 0f, 0.6f));
            Place(tbg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-30, -212), new Vector2(840, 12));
            var tfill = Img("Relleno", tbg.rectTransform, Gold);
            timerFill = tfill.rectTransform;
            timerFill.anchorMin = Vector2.zero;
            timerFill.anchorMax = Vector2.one;
            timerFill.offsetMin = timerFill.offsetMax = Vector2.zero;
            timerText = Txt("Segundos", card, "", 22, TextAnchor.MiddleLeft, Gold);
            Place(timerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(400, -218), new Vector2(80, 30));

            // Botones
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var bImg = Img("Respuesta" + i, card, ButtonColor);
                bImg.raycastTarget = true;
                Place(bImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -250 - i * 78), new Vector2(860, 66));
                var btn = bImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bImg;
                var colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.6f, 1.5f, 1.1f);
                colors.selectedColor = new Color(1.8f, 1.6f, 1.0f);
                colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
                colors.disabledColor = Color.white;
                colors.colorMultiplier = 2f;
                btn.colors = colors;
                btn.onClick.AddListener(() => Answer(index));
                buttons[i] = btn;

                labels[i] = Txt("Texto", bImg.rectTransform, "", 28, TextAnchor.MiddleLeft, Color.white);
                Stretch(labels[i].rectTransform);
                labels[i].rectTransform.offsetMin = new Vector2(28, 0);
            }
            for (int i = 0; i < 4; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnUp = buttons[(i + 3) % 4];
                nav.selectOnDown = buttons[(i + 1) % 4];
                buttons[i].navigation = nav;
            }

            footer = Txt("Ayuda", card, "", 20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
            Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 18), new Vector2(900, 30));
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
