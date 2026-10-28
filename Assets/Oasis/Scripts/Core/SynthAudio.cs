using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Efectos de sonido sintetizados por código (no necesitan archivos de audio):
    /// moneda, éxito, error, golpe, abrir puerta, recoger objeto.
    /// Si luego consigues sonidos de verdad, cambia los clips en Get().
    /// </summary>
    public static class SynthAudio
    {
        public enum Sound { Coin, Success, Error, Thud, Pickup, Unlock, Notify, Shoot, Slash, Zap, Explosion, Whoosh, Frost, Arrow, Heal, Buff, Ultimate, Drink, Dash, Switch, Hit }

        const int Rate = 44100;
        static readonly Dictionary<Sound, AudioClip> clips = new Dictionary<Sound, AudioClip>();
        static AudioSource[] sources;
        static int next;
        static AudioListener listener;
        static float nextListenerCheck;

        /// <summary>Genera todos los sonidos poco a poco (un par por frame) para que no haya tirones al usarlos.</summary>
        public static System.Collections.IEnumerator PrewarmRoutine()
        {
            int n = 0;
            foreach (Sound s in System.Enum.GetValues(typeof(Sound)))
            {
                Get(s);
                if (++n % 2 == 0) yield return null;
            }
        }

        public static void Play(Sound s, float volume = 1f, float pitch = 1f)
        {
            EnsureSources();
            var src = sources[next];
            next = (next + 1) % sources.Length;
            src.pitch = pitch;
            var custom = OasisAssetLibrary.SoundFor(s);
            src.PlayOneShot(custom != null ? custom : Get(s), volume);
        }

        static void EnsureSources()
        {
            // La escena de Sun Temple no trae AudioListener: sin él no se oye nada.
            // (Se comprueba una vez por segundo como mucho: buscar en la escena en cada sonido es caro.)
            if (listener == null && Time.unscaledTime >= nextListenerCheck)
            {
                nextListenerCheck = Time.unscaledTime + 1f;
                listener = Object.FindAnyObjectByType<AudioListener>();
                if (listener == null && Camera.main != null)
                    listener = Camera.main.gameObject.AddComponent<AudioListener>();
            }
            if (sources != null && sources[0] != null) return;
            var go = new GameObject("[SynthAudio]") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            sources = new AudioSource[8];
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = go.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
                sources[i].spatialBlend = 0f;
                sources[i].ignoreListenerPause = true;
            }
        }

        static AudioClip Get(Sound s)
        {
            if (clips.TryGetValue(s, out var c) && c != null) return c;
            switch (s)
            {
                case Sound.Coin: c = Make("Moneda", 0.25f, (t, i) => Tone(t, i < 0.06f ? 1320f : 1760f) * Env(t, 0.25f, 0.005f)); break;
                case Sound.Success: c = Make("Exito", 0.9f, (t, i) => Arp(t, new[] { 523f, 659f, 784f, 1046f }, 0.12f) * Env(t, 0.9f, 0.01f)); break;
                case Sound.Error: c = Make("Error", 0.45f, (t, i) => Square(t, 140f) * 0.5f * Env(t, 0.45f, 0.01f)); break;
                case Sound.Thud: c = Make("Golpe", 0.4f, (t, i) => (Tone(t, 60f - t * 60f) + Noise() * 0.3f) * Env(t, 0.4f, 0.002f)); break;
                case Sound.Pickup: c = Make("Recoger", 0.5f, (t, i) => Tone(t, 600f + t * 1400f) * Env(t, 0.5f, 0.01f)); break;
                case Sound.Unlock: c = Make("Abrir", 0.6f, (t, i) => (t < 0.08f ? Noise() * 0.6f : Arp(t - 0.08f, new[] { 392f, 523f, 784f }, 0.1f)) * Env(t, 0.6f, 0.002f)); break;
                case Sound.Notify: c = Make("Aviso", 0.3f, (t, i) => Arp(t, new[] { 880f, 1175f }, 0.08f) * 0.6f * Env(t, 0.3f, 0.005f)); break;
                case Sound.Shoot: c = Make("Disparo", 0.25f, (t, i) => (Tone(t, 900f - t * 2400f) * 0.7f + Tone(t, 1800f - t * 4000f) * 0.3f) * Env(t, 0.25f, 0.002f)); break;
                case Sound.Slash: { var lp = LowNoise(0.35f); c = Make("Tajo", 0.3f, (t, i) => lp(t, 0.15f + t * 2f) * Env(t, 0.3f, 0.01f) * 1.6f); } break;
                case Sound.Zap: c = Make("Rayo", 0.45f, (t, i) => (Square(t, 220f + Mathf.Sin(t * 90f) * 120f) * 0.4f + Noise() * 0.5f) * Env(t, 0.45f, 0.002f)); break;
                case Sound.Explosion: { var lp = LowNoise(0.08f); c = Make("Explosion", 1.1f, (t, i) => (lp(t, 0.08f) * 2.2f + Tone(t, 45f) * 0.6f) * Env(t, 1.1f, 0.003f)); } break;
                case Sound.Whoosh: { var lp = LowNoise(0.2f); c = Make("Silbido", 0.4f, (t, i) => lp(t, 0.05f + Mathf.Sin(t / 0.4f * Mathf.PI) * 0.3f) * Mathf.Sin(t / 0.4f * Mathf.PI) * 1.8f); } break;
                case Sound.Frost: c = Make("Escarcha", 0.8f, (t, i) => (Tone(t, 1568f) * 0.3f + Tone(t, 2093f) * 0.25f + Tone(t, 2637f + Mathf.Sin(t * 40f) * 30f) * 0.2f + Noise() * 0.15f) * Env(t, 0.8f, 0.01f)); break;
                case Sound.Arrow: { var lp = LowNoise(0.4f); c = Make("Flecha", 0.22f, (t, i) => (lp(t, 0.4f) * 0.8f + Tone(t, 700f - t * 1500f) * 0.4f) * Env(t, 0.22f, 0.002f)); } break;
                case Sound.Heal: c = Make("Curar", 0.9f, (t, i) => Arp(t, new[] { 523f, 659f, 784f, 988f, 1175f }, 0.09f) * 0.7f * Env(t, 0.9f, 0.02f)); break;
                case Sound.Buff: c = Make("Potenciar", 0.7f, (t, i) => (Square(t, 110f + t * 200f) * 0.25f + Tone(t, 220f + t * 400f) * 0.5f) * Env(t, 0.7f, 0.02f)); break;
                case Sound.Ultimate: { var lp = LowNoise(0.1f); c = Make("Definitiva", 1.6f, (t, i) => (lp(t, 0.1f) * 1.4f * Env(t, 1.6f, 0.003f) + Arp(t, new[] { 262f, 330f, 392f, 523f, 659f, 784f }, 0.12f) * 0.5f * Env(t, 1.6f, 0.05f))); } break;
                case Sound.Drink: c = Make("Beber", 0.5f, (t, i) => Tone(t, 300f + Mathf.Abs(Mathf.Sin(t * 37f)) * 500f) * Mathf.Abs(Mathf.Sin(t * 22f)) * Env(t, 0.5f, 0.01f)); break;
                case Sound.Dash: { var lp = LowNoise(0.3f); c = Make("Embestida", 0.35f, (t, i) => lp(t, 0.3f - t * 0.6f) * Env(t, 0.35f, 0.005f) * 1.8f); } break;
                case Sound.Switch: c = Make("Cambiar", 0.18f, (t, i) => (Tone(t, 1200f) * 0.4f + Noise() * 0.2f) * Env(t, 0.18f, 0.001f)); break;
                case Sound.Hit: c = Make("Impacto", 0.15f, (t, i) => (Noise() * 0.6f + Tone(t, 160f) * 0.6f) * Env(t, 0.15f, 0.001f)); break;
            }
            clips[s] = c;
            return c;
        }

        delegate float Gen(float t, float i);

        static AudioClip Make(string name, float seconds, Gen gen)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)Rate;
                data[k] = Mathf.Clamp(gen(t, t) * 0.5f, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Tone(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);

        /// <summary>Ruido suavizado (filtro paso bajo). 'cut' entre 0 y 1: más bajo = más grave.</summary>
        static System.Func<float, float, float> LowNoise(float initialCut)
        {
            float state = 0f;
            return (t, cut) =>
            {
                state = Mathf.Lerp(state, Noise(), Mathf.Clamp(cut, 0.005f, 1f));
                return state * 2f;
            };
        }
        static float Square(float t, float f) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
        static float Noise() => Random.value * 2f - 1f;
        static float Env(float t, float len, float attack) => Mathf.Clamp01(t / attack) * Mathf.Pow(1f - Mathf.Clamp01(t / len), 2f);

        static float Arp(float t, float[] notes, float step)
        {
            int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / step));
            return Tone(t, notes[idx]) * 0.8f + Tone(t, notes[idx] * 2f) * 0.2f;
        }
    }
}
