using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace Oasis
{
    /// <summary>
    /// Vibración y color de la barra de luz del mando.
    /// Funciona con DualSense (PS5) y DualShock 4; la vibración también con Xbox.
    /// </summary>
    public static class GamepadFeedback
    {
        class Runner : MonoBehaviour
        {
            public float endTime;
            public bool active;

            void Update()
            {
                if (active && Time.unscaledTime >= endTime)
                {
                    active = false;
                    curLow = curHigh = 0f;
                    Gamepad.current?.SetMotorSpeeds(0f, 0f);
                }
            }

            void OnDisable() => ResetAll();
            void OnApplicationQuit() => ResetAll();
        }

        static Runner runner;
        static float curLow, curHigh;
        static Color lastColor = new Color(-1, -1, -1);
        static int lastDeviceId = -1;

        static void EnsureRunner()
        {
            if (runner != null) return;
            var go = new GameObject("[GamepadFeedback]");
            go.hideFlags = HideFlags.HideInHierarchy;
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }

        /// <summary>low = motor grande (grave), high = motor pequeño (agudo). Valores 0..1.</summary>
        public static void Rumble(float low, float high, float duration)
        {
            var pad = Gamepad.current;
            if (pad == null) return;
            EnsureRunner();

            float now = Time.unscaledTime;
            bool expired = now >= runner.endTime;
            if (expired || low + high >= curLow + curHigh)
            {
                curLow = Mathf.Clamp01(low);
                curHigh = Mathf.Clamp01(high);
                pad.SetMotorSpeeds(curLow, curHigh);
            }
            runner.endTime = Mathf.Max(runner.endTime, now + duration);
            runner.active = true;
        }

        /// <summary>Cambia la barra de luz del DualSense / DualShock 4.</summary>
        public static void SetLightBar(Color color)
        {
            if (!(Gamepad.current is DualShockGamepad ds)) return;

            bool sameDevice = ds.deviceId == lastDeviceId;
            if (sameDevice && Mathf.Abs(color.r - lastColor.r) + Mathf.Abs(color.g - lastColor.g) + Mathf.Abs(color.b - lastColor.b) < 0.03f)
                return;

            EnsureRunner();
            ds.SetLightBarColor(color);
            lastColor = color;
            lastDeviceId = ds.deviceId;
        }

        public static void ResetAll()
        {
            curLow = curHigh = 0f;
            foreach (var pad in Gamepad.all)
                pad.ResetHaptics();
        }
    }
}
