using System;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Biblioteca de assets del juego: aquí se arrastran los modelos, efectos y sonidos importados
    /// (Asset Store, etc.). Todo lo que se deje vacío usa la versión hecha por código, así que el juego
    /// funciona igual con o sin assets.
    /// Ponlo en un objeto de la escena (Oasis → 8. Crear biblioteca de assets).
    /// </summary>
    public class OasisAssetLibrary : MonoBehaviour
    {
        static OasisAssetLibrary inst;
        static bool searched;

        public static OasisAssetLibrary Instance
        {
            get
            {
                if (inst == null && !searched)
                {
                    inst = FindAnyObjectByType<OasisAssetLibrary>();
                    searched = true;
                }
                return inst;
            }
        }

        [Serializable]
        public struct SoundOverride
        {
            public SynthAudio.Sound sound;
            public AudioClip clip;
        }

        [Header("Armas (modelo que se ve en la mano, primera persona)")]
        public GameObject staffModel;
        public GameObject swordModel;
        public GameObject bowModel;
        [Tooltip("Ajuste de posición/rotación/escala del modelo en la mano.")]
        public Vector3 weaponModelOffset = Vector3.zero;
        public Vector3 weaponModelEuler = Vector3.zero;
        public float weaponModelScale = 1f;

        [Header("Esbirros del golem (modelo + animaciones)")]
        public GameObject brutoModel;
        public RuntimeAnimatorController brutoAnimator;
        public GameObject honderoModel;
        public RuntimeAnimatorController honderoAnimator;
        public float minionModelScale = 1f;

        [Header("Personaje del jugador (se ve en tercera persona, tecla V / botón Create)")]
        public GameObject playerModel;
        public RuntimeAnimatorController playerAnimator;

        [Header("Música")]
        public AudioClip bossMusic;
        public AudioClip archivistMusic;
        [Range(0f, 1f)] public float musicVolume = 0.4f;

        [Header("Decoración (dados, objetos pequeños para la biblioteca)")]
        public GameObject[] decorProps = new GameObject[0];

        [Header("Pociones (en orden: Vida, Fuerza, Velocidad, Escudo, Enfoque)")]
        public GameObject[] potionModels = new GameObject[5];
        [Tooltip("Efecto al beber cada poción (mismo orden).")]
        public GameObject[] potionVfx = new GameObject[5];
        public float potionModelScale = 1f;

        [Header("Efectos visuales (prefabs con partículas)")]
        public GameObject hitVfx;
        public GameObject explosionVfx;
        public GameObject slashVfx;
        public GameObject lightningVfx;
        public GameObject frostVfx;
        public GameObject healVfx;
        public GameObject buffVfx;
        public GameObject meteorVfx;
        public GameObject bossSlamVfx;
        public GameObject summonVfx;
        public GameObject muzzleVfx;
        public GameObject teleportVfx;

        [Header("Sonidos (reemplazan a los sintetizados)")]
        public SoundOverride[] sounds = new SoundOverride[0];

        void Awake()
        {
            inst = this;
            searched = true;
        }

        public static AudioClip SoundFor(SynthAudio.Sound s)
        {
            var lib = Instance;
            if (lib == null || lib.sounds == null) return null;
            foreach (var o in lib.sounds)
                if (o.sound == s && o.clip != null) return o.clip;
            return null;
        }

        /// <summary>Instancia un VFX importado si existe. Devuelve false si no hay (para usar el de código).</summary>
        public static bool Vfx(Func<OasisAssetLibrary, GameObject> pick, Vector3 pos, Quaternion rot, float scale = 1f, float life = 4f)
        {
            var lib = Instance;
            if (lib == null) return false;
            var prefab = pick(lib);
            if (prefab == null) return false;
            var go = Instantiate(prefab, pos, rot);
            go.transform.localScale *= scale;
            // Muchos packs dejan los efectos en bucle (para su escena demo): aquí se usan como golpe único
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var m = ps.main;
                m.loop = false;
            }
            Destroy(go, life);
            return true;
        }

        /// <summary>Igual que Vfx pero pegado a un objeto (auras que siguen al jugador).</summary>
        public static bool VfxOn(Func<OasisAssetLibrary, GameObject> pick, Transform parent, float scale = 1f, float life = 4f)
        {
            var lib = Instance;
            if (lib == null || parent == null) return false;
            var prefab = pick(lib);
            if (prefab == null) return false;
            var go = Instantiate(prefab, parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale *= scale;
            go.AddComponent<VfxFadeOut>().life = life;
            return true;
        }

        public enum FitMode { LongestAxisUp, Height }

        /// <summary>
        /// Instancia un modelo importado y lo ajusta solo: lo escala a 'size' metros, lo centra y
        /// (LongestAxisUp) gira su eje más largo hacia arriba, o (Height) apoya los pies en y = 0.
        /// Así cualquier arma o personaje del Asset Store encaja sin ajustar números a mano.
        /// </summary>
        public static GameObject Fit(GameObject prefab, Transform parent, float size, FitMode mode)
        {
            if (prefab == null) return null;
            var wrapper = new GameObject(prefab.name + "_Ajustado").transform;
            wrapper.gameObject.SetActive(false); // así sus colliders nunca llegan a crearse
            var go = Instantiate(prefab, wrapper, false);
            go.transform.localPosition = Vector3.zero;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
            wrapper.gameObject.SetActive(true);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.applyRootMotion = false;

            var b = Bounds(wrapper);
            if (b.size.sqrMagnitude < 1e-6f) { wrapper.SetParent(parent, false); return wrapper.gameObject; }
            if (mode == FitMode.LongestAxisUp)
            {
                if (b.size.x >= b.size.y && b.size.x >= b.size.z) go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                else if (b.size.z >= b.size.y && b.size.z >= b.size.x) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                b = Bounds(wrapper);
                float k = size / Mathf.Max(0.001f, b.size.y);
                go.transform.localScale *= k;
                b = Bounds(wrapper);
                go.transform.localPosition -= b.center;
            }
            else
            {
                float k = size / Mathf.Max(0.001f, b.size.y);
                go.transform.localScale *= k;
                b = Bounds(wrapper);
                go.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            }
            wrapper.SetParent(parent, false);
            return wrapper.gameObject;
        }

        static Bounds Bounds(Transform root)
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            var b = new Bounds(root.position, Vector3.zero);
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                Bounds rb = r.bounds;
                if (r is SkinnedMeshRenderer smr)
                {
                    // Los skinned calculan bounds raros sin animar: usamos su malla
                    smr.updateWhenOffscreen = true;
                    rb = smr.bounds;
                }
                if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
            }
            return b;
        }

        /// <summary>Deja de emitir al acabar su tiempo y se borra cuando se apagan las partículas.</summary>
        class VfxFadeOut : MonoBehaviour
        {
            public float life = 3f;
            float t;
            bool stopped;

            void Update()
            {
                t += Time.deltaTime;
                if (!stopped && t >= life)
                {
                    stopped = true;
                    foreach (var ps in GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    Destroy(gameObject, 2f);
                }
            }
        }

        /// <summary>Crea un modelo importado como hijo (devuelve null si no hay modelo asignado).</summary>
        public static GameObject Model(Func<OasisAssetLibrary, GameObject> pick, Transform parent, float scale = 1f)
        {
            var lib = Instance;
            if (lib == null) return null;
            var prefab = pick(lib);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale *= scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            return go;
        }
    }
}
