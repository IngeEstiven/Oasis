using System;
using PrimeTween;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Atajos de animación sobre PrimeTween (todas las animaciones "con gracia" del juego pasan por aquí).
    /// Con target: si el objeto se destruye, la animación se corta sola.
    /// </summary>
    public static class Juice
    {
        /// <summary>Aparece creciendo con rebote.</summary>
        public static Tween PopIn(Transform t, float scale = 1f, float duration = 0.4f, float delay = 0f, bool unscaled = false)
        {
            t.localScale = Vector3.zero;
            return Tween.Scale(t, 0f, scale, duration, Ease.OutBack, startDelay: delay, useUnscaledTime: unscaled);
        }

        /// <summary>Desaparece encogiéndose.</summary>
        public static Tween PopOut(Transform t, float duration = 0.25f, bool unscaled = false)
        {
            return Tween.Scale(t, 0f, duration, Ease.InBack, useUnscaledTime: unscaled);
        }

        /// <summary>"Golpecito" de escala (para contadores, iconos, objetos al recibir daño).</summary>
        public static Tween Punch(Transform t, float strength = 0.25f, float duration = 0.35f, bool unscaled = true)
        {
            Tween.StopAll(onTarget: t);
            t.localScale = Vector3.one;
            return Tween.PunchScale(t, Vector3.one * strength, duration, useUnscaledTime: unscaled);
        }

        /// <summary>Anima un valor cualquiera de 'from' a 'to'.</summary>
        public static Tween Value<T>(T target, float from, float to, float duration, Action<T, float> onValue,
                                     Ease ease = Ease.OutCubic, float delay = 0f, bool unscaled = false) where T : class
        {
            return Tween.Custom(target, from, to, duration, onValue, ease, startDelay: delay, useUnscaledTime: unscaled);
        }

        public static Tween Delay(float seconds, Action action, bool unscaled = false)
        {
            return Tween.Delay(seconds, action, unscaled);
        }

        public static Tween MoveLocal(Transform t, Vector3 to, float duration, Ease ease = Ease.OutCubic, bool unscaled = false)
        {
            return Tween.LocalPosition(t, to, duration, ease, useUnscaledTime: unscaled);
        }

        public static void Stop(object target)
        {
            if (target != null) Tween.StopAll(onTarget: target);
        }
    }
}
