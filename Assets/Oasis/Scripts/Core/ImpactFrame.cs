using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// "Impact frames" hechos a mano (Easy Impact Frames es solo para URP y el proyecto usa Built-in):
    /// congelado corto + flash de pantalla + golpe de zoom + temblor + vibración.
    /// </summary>
    public static class ImpactFrame
    {
        /// <param name="strength">0.2 = golpecito, 0.5 = golpe fuerte, 1 = momento épico.</param>
        public static void Play(float strength, Color? flashColor = null)
        {
            strength = Mathf.Clamp01(strength);
            GameTime.Hitstop(0.03f + 0.12f * strength);
            SynthAudio.Play(SynthAudio.Sound.Thud, 0.3f + 0.5f * strength);
            OasisHUD.Instance.ImpactFlash(strength, flashColor ?? Color.white);
            CameraShake.ShakeMain(0.2f + 0.5f * strength);
            GamepadFeedback.Rumble(0.4f + 0.6f * strength, 0.6f + 0.4f * strength, 0.15f + 0.3f * strength);

            var cam = Camera.main;
            if (cam != null)
            {
                var punch = cam.GetComponent<FovPunch>();
                if (punch == null) punch = cam.gameObject.AddComponent<FovPunch>();
                punch.Kick(-6f * strength);
            }
        }
    }

    /// <summary>Pequeño "zoom de golpe" del campo de visión que vuelve solo.</summary>
    public class FovPunch : MonoBehaviour
    {
        Camera cam;
        float baseFov, offset;

        void Awake()
        {
            cam = GetComponent<Camera>();
            baseFov = cam.fieldOfView;
        }

        public void Kick(float amount) => offset = amount;

        void LateUpdate()
        {
            offset = Mathf.Lerp(offset, 0f, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            cam.fieldOfView = baseFov + offset;
        }
    }
}
