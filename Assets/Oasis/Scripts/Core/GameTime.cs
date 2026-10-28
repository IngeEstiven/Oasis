using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Controla Time.timeScale juntando tres cosas que antes se pisaban entre sí:
    /// pausa (menú), modal (ventana del reto) y "hitstop" (congelado corto de los impact frames).
    /// </summary>
    public static class GameTime
    {
        static bool paused, modal;
        static float hitstopUntil, hitstopScale = 0.05f;
        static Runner runner;

        public static bool Paused => paused;
        public static bool Modal => modal;
        public static bool Frozen => paused || modal;

        public static void SetPaused(bool value) { paused = value; Apply(); }
        public static void SetModal(bool value) { modal = value; Apply(); }

        /// <summary>Casi congela el juego unos instantes (sensación de golpe fuerte).</summary>
        public static void Hitstop(float seconds, float scale = 0.05f)
        {
            EnsureRunner();
            hitstopUntil = Mathf.Max(hitstopUntil, Time.unscaledTime + seconds);
            hitstopScale = scale;
            Apply();
        }

        static void Apply()
        {
            if (paused || modal) Time.timeScale = 0f;
            else if (Time.unscaledTime < hitstopUntil) Time.timeScale = hitstopScale;
            else Time.timeScale = 1f;
        }

        public static void ResetAll()
        {
            paused = modal = false;
            hitstopUntil = 0f;
            Time.timeScale = 1f;
        }

        static void EnsureRunner()
        {
            if (runner != null) return;
            var go = new GameObject("[GameTime]") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }

        class Runner : MonoBehaviour
        {
            void Update()
            {
                if (hitstopUntil > 0f && Time.unscaledTime >= hitstopUntil)
                {
                    hitstopUntil = 0f;
                    Apply();
                }
            }

            void OnDestroy() => Time.timeScale = 1f;
        }
    }
}
