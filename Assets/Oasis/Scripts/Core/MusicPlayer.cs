using System;
using System.Collections;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Música de combate con fundido. Usa las pistas de OasisAssetLibrary (bossMusic / archivistMusic);
    /// si no hay ninguna asignada no suena nada y el juego sigue igual.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        static MusicPlayer inst;
        AudioSource a, b;   // dos fuentes para hacer crossfade
        Coroutine fade;

        static MusicPlayer Get()
        {
            if (inst != null) return inst;
            var go = new GameObject("Musica");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<MusicPlayer>();
            inst.a = inst.NewSource();
            inst.b = inst.NewSource();
            return inst;
        }

        AudioSource NewSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.priority = 0;
            s.ignoreListenerPause = false;
            return s;
        }

        /// <summary>Pone la pista que elijas de la biblioteca (no hace nada si ya está sonando).</summary>
        public static void Play(Func<OasisAssetLibrary, AudioClip> pick, float fadeSeconds = 1.5f)
        {
            var lib = OasisAssetLibrary.Instance;
            if (lib == null) return;
            var clip = pick(lib);
            if (clip == null) return;
            var m = Get();
            if (m.a.clip == clip && m.a.isPlaying) return;
            // La que sonaba pasa a 'b' y se apaga; la nueva entra por 'a'
            var tmp = m.a; m.a = m.b; m.b = tmp;
            m.a.clip = clip;
            m.a.time = 0f;
            m.a.Play();
            m.StartFade(lib.musicVolume, fadeSeconds);
        }

        public static void Stop(float fadeSeconds = 2.5f)
        {
            if (inst == null) return;
            var tmp = inst.a; inst.a = inst.b; inst.b = tmp;
            inst.a.clip = null;
            inst.StartFade(0f, fadeSeconds);
        }

        void StartFade(float target, float seconds)
        {
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Fade(target, seconds));
        }

        IEnumerator Fade(float target, float seconds)
        {
            float startA = a.volume, startB = b.volume, t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / seconds);
                a.volume = Mathf.Lerp(startA, target, k);
                b.volume = Mathf.Lerp(startB, 0f, k);
                yield return null;
            }
            a.volume = target;
            b.volume = 0f;
            b.Stop();
            if (a.clip == null) a.Stop();
            fade = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => inst = null;
    }
}
