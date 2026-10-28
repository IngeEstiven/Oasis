using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace Oasis
{
    public enum NotifyKind { Info, Success, Danger, Item, Book, Coin }

    /// <summary>
    /// Parte nueva del HUD: notificaciones animadas, panel de objetivo, monedas, llave y flash de impacto.
    /// </summary>
    public partial class OasisHUD
    {
        RectTransform promptBg, toastArea, objectiveRoot, coinRoot, keyBadge;
        Text pauseStats, objectiveTitle, objectiveBody, coinText;
        Image objectiveBg, flash;
        CanvasGroup objectiveGroup;
        readonly List<RectTransform> toasts = new List<RectTransform>();
        float flashAlpha;
        float shownCoins = -1f;
        int coinsTarget;

        const float ToastWidth = 470f;
        const float ToastHeight = 76f;

        static Color KindColor(NotifyKind k)
        {
            switch (k)
            {
                case NotifyKind.Success: return new Color(0.3f, 0.85f, 0.45f);
                case NotifyKind.Danger: return new Color(0.95f, 0.3f, 0.3f);
                case NotifyKind.Item: return new Color(1f, 0.78f, 0.25f);
                case NotifyKind.Book: return new Color(0.75f, 0.5f, 1f);
                case NotifyKind.Coin: return new Color(1f, 0.85f, 0.2f);
                default: return new Color(0.45f, 0.7f, 1f);
            }
        }

        // ---------------- API ----------------

        /// <summary>Notificación tipo "logro" que entra por la derecha.</summary>
        public static void Notify(string title, string subtitle, NotifyKind kind = NotifyKind.Info)
        {
            Instance.PushToast(title, subtitle, kind);
            switch (kind)
            {
                case NotifyKind.Success: SynthAudio.Play(SynthAudio.Sound.Success, 0.7f); break;
                case NotifyKind.Danger: SynthAudio.Play(SynthAudio.Sound.Error, 0.5f); break;
                case NotifyKind.Item:
                case NotifyKind.Book: SynthAudio.Play(SynthAudio.Sound.Pickup, 0.6f); break;
                case NotifyKind.Info: SynthAudio.Play(SynthAudio.Sound.Notify, 0.5f); break;
            }
        }

        public void SetObjective(string title, string body)
        {
            bool wasHidden = objectiveGroup.alpha < 0.5f;
            objectiveTitle.text = title.ToUpperInvariant();
            objectiveBody.text = body;
            float h = 56f + objectiveBody.preferredHeight;
            objectiveRoot.sizeDelta = new Vector2(objectiveRoot.sizeDelta.x, h);
            Tween.StopAll(onTarget: objectiveGroup);
            Juice.Value(objectiveGroup, objectiveGroup.alpha, 1f, 0.3f, (g, v) => g.alpha = v, unscaled: true);
            if (wasHidden)
            {
                objectiveRoot.anchoredPosition = new Vector2(-40f, objectiveRoot.anchoredPosition.y);
                Juice.Value(objectiveRoot, -40f, 30f, 0.45f, (r, v) => r.anchoredPosition = new Vector2(v, r.anchoredPosition.y), Ease.OutBack, unscaled: true);
            }
            else Juice.Punch(objectiveRoot, 0.04f, 0.3f);
        }

        public void ClearObjective()
        {
            Tween.StopAll(onTarget: objectiveGroup);
            Juice.Value(objectiveGroup, objectiveGroup.alpha, 0f, 0.4f, (g, v) => g.alpha = v, unscaled: true);
        }

        public void RefreshInventory(PlayerInventory inv)
        {
            if (inv == null) return;
            coinsTarget = inv.Coins;
            if (shownCoins < 0f)
            {
                shownCoins = coinsTarget;
                coinText.text = coinsTarget.ToString();
            }
            else if (!Mathf.Approximately(shownCoins, coinsTarget))
            {
                Tween.StopAll(onTarget: this);
                Juice.Value(this, shownCoins, coinsTarget, 1.2f, (h, v) =>
                {
                    h.shownCoins = v;
                    h.coinText.text = Mathf.RoundToInt(v).ToString();
                }, Ease.OutCubic, unscaled: true);
                Juice.Punch(coinRoot, 0.35f, 0.5f);
            }

            bool hasKey = inv.HasKey(PlayerInventory.LibraryKey);
            if (hasKey != keyBadge.gameObject.activeSelf)
            {
                keyBadge.gameObject.SetActive(hasKey);
                if (hasKey) Juice.PopIn(keyBadge, 1f, 0.45f, 0f, true);
            }

            pauseStats.text = $"Monedas: {inv.Coins}     ·     Libros publicados: {inv.PublishedBooks.Count}";
        }

        /// <summary>Destello de pantalla completa para los impact frames.</summary>
        public void ImpactFlash(float strength, Color color)
        {
            color.a = 0f;
            flash.color = color;
            flashAlpha = Mathf.Max(flashAlpha, 0.25f + 0.45f * strength);
        }

        // ---------------- Construcción ----------------

        void BuildExtras(RectTransform root)
        {
            // Objetivo (arriba a la izquierda)
            objectiveBg = Img("Objetivo", root, new Color(0f, 0f, 0f, 0.55f));
            objectiveRoot = objectiveBg.rectTransform;
            Place(objectiveRoot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30, -30), new Vector2(460, 120));
            objectiveGroup = objectiveRoot.gameObject.AddComponent<CanvasGroup>();
            objectiveGroup.alpha = 0f;
            var bar = Img("Acento", objectiveRoot, new Color(1f, 0.8f, 0.35f));
            bar.rectTransform.anchorMin = new Vector2(0f, 0f);
            bar.rectTransform.anchorMax = new Vector2(0f, 1f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.rectTransform.sizeDelta = new Vector2(5f, 0f);
            bar.rectTransform.anchoredPosition = Vector2.zero;
            objectiveTitle = Txt("Titulo", objectiveRoot, "", 22, TextAnchor.UpperLeft);
            objectiveTitle.color = new Color(1f, 0.82f, 0.4f);
            Place(objectiveTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20, -12), new Vector2(420, 30));
            objectiveBody = Txt("Texto", objectiveRoot, "", 19, TextAnchor.UpperLeft);
            objectiveBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(objectiveBody.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20, -46), new Vector2(420, 400));

            // Monedas y llave (abajo a la derecha)
            var coinImg = Img("Monedas", root, new Color(0f, 0f, 0f, 0.5f));
            coinRoot = coinImg.rectTransform;
            Place(coinRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30, 56), new Vector2(170, 46));
            var coinIcon = Txt("Icono", coinRoot, "●", 30, TextAnchor.MiddleLeft);
            coinIcon.color = new Color(1f, 0.8f, 0.2f);
            Place(coinIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14, 0), new Vector2(40, 46));
            coinText = Txt("Cantidad", coinRoot, "0", 28, TextAnchor.MiddleRight);
            Place(coinText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16, 0), new Vector2(120, 46));

            var keyImg = Img("Llave", root, new Color(0.35f, 0.25f, 0.05f, 0.85f));
            keyBadge = keyImg.rectTransform;
            Place(keyBadge, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-212, 56), new Vector2(230, 46));
            var keyText = Txt("Texto", keyBadge, "LLAVE DEL ARCHIVO", 18, TextAnchor.MiddleCenter);
            keyText.color = new Color(1f, 0.85f, 0.4f);
            Stretch(keyText.rectTransform);
            keyBadge.gameObject.SetActive(false);
        }

        void BuildOverlay(RectTransform root)
        {
            // Notificaciones (arriba a la derecha, por encima de todo)
            toastArea = new GameObject("Notificaciones", typeof(RectTransform)).GetComponent<RectTransform>();
            toastArea.SetParent(root, false);
            Place(toastArea, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30, -30), new Vector2(ToastWidth, 600));

            flash = Img("Impacto", root, new Color(1f, 1f, 1f, 0f));
            Stretch(flash.rectTransform);
        }

        void PushToast(string title, string subtitle, NotifyKind kind)
        {
            Color accent = KindColor(kind);
            var bg = Img("Notificacion", toastArea, new Color(0.05f, 0.05f, 0.08f, 0.9f));
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(ToastWidth, ToastHeight);

            var bar = Img("Acento", rt, accent);
            bar.rectTransform.anchorMin = new Vector2(0f, 0f);
            bar.rectTransform.anchorMax = new Vector2(0f, 1f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.rectTransform.sizeDelta = new Vector2(7f, 0f);
            bar.rectTransform.anchoredPosition = Vector2.zero;

            var t = Txt("Titulo", rt, $"<b>{title}</b>", 24, TextAnchor.UpperLeft);
            t.color = Color.Lerp(accent, Color.white, 0.35f);
            Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22, -9), new Vector2(ToastWidth - 40, 30));
            var s = Txt("Texto", rt, subtitle ?? "", 18, TextAnchor.UpperLeft);
            s.color = new Color(1f, 1f, 1f, 0.8f);
            Place(s.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22, -42), new Vector2(ToastWidth - 40, 26));

            toasts.Insert(0, rt);
            while (toasts.Count > 5)
            {
                var old = toasts[toasts.Count - 1];
                toasts.RemoveAt(toasts.Count - 1);
                Tween.StopAll(onTarget: old);
                Tween.StopAll(onTarget: old.gameObject);
                Destroy(old.gameObject);
            }

            rt.anchoredPosition = new Vector2(ToastWidth + 60f, 0f);
            Juice.Value(rt, ToastWidth + 60f, 0f, 0.45f, (r, v) => r.anchoredPosition = new Vector2(v, r.anchoredPosition.y), Ease.OutBack, unscaled: true);
            LayoutToasts();

            Juice.Delay(4.5f, () =>
            {
                if (rt == null) return;
                Tween.StopAll(onTarget: rt);
                Juice.Value(rt, rt.anchoredPosition.x, ToastWidth + 60f, 0.3f, (r, v) => r.anchoredPosition = new Vector2(v, r.anchoredPosition.y), Ease.InCubic, unscaled: true);
                Juice.Delay(0.32f, () =>
                {
                    if (rt == null) return;
                    toasts.Remove(rt);
                    Tween.StopAll(onTarget: rt);
                    Tween.StopAll(onTarget: rt.gameObject);
                    Destroy(rt.gameObject);
                    LayoutToasts();
                }, true);
            }, true);
        }

        void LayoutToasts()
        {
            for (int i = 0; i < toasts.Count; i++)
            {
                var rt = toasts[i];
                float targetY = -i * (ToastHeight + 10f);
                float fromY = rt.anchoredPosition.y;
                if (Mathf.Approximately(fromY, targetY)) continue;
                Juice.Value(rt.gameObject, fromY, targetY, 0.25f, (go, v) =>
                {
                    var r = (RectTransform)go.transform;
                    r.anchoredPosition = new Vector2(r.anchoredPosition.x, v);
                }, Ease.OutCubic, unscaled: true);
            }
        }

        void UpdateExtras(float dt)
        {
            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 3.5f);
                var c = flash.color;
                c.a = flashAlpha;
                flash.color = c;
            }
        }
    }
}
