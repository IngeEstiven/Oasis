using UnityEngine;

namespace Oasis
{
    /// <summary>Temblor de cámara basado en "trauma" (cuanto más trauma, más fuerte).</summary>
    public class CameraShake : MonoBehaviour
    {
        public float maxOffset = 0.35f;
        public float decay = 1.4f;

        /// <summary>Desplazamiento extra fijo (lo usa la cámara en tercera persona).</summary>
        [System.NonSerialized] public Vector3 extraOffset;

        float trauma;
        Vector3 basePos;
        float seed;

        void Awake()
        {
            basePos = transform.localPosition;
            seed = Random.value * 100f;
        }

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + amount);
        }

        void LateUpdate()
        {
            if (trauma <= 0f)
            {
                transform.localPosition = basePos + extraOffset;
                return;
            }

            float t = Time.time * 25f;
            float s = trauma * trauma;
            Vector3 offset = new Vector3(
                (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f,
                (Mathf.PerlinNoise(seed + 1f, t) - 0.5f) * 2f,
                0f) * maxOffset * s;

            transform.localPosition = basePos + extraOffset + offset;
            trauma = Mathf.Max(0f, trauma - decay * Time.deltaTime);
        }

        /// <summary>Hace temblar la cámara principal (añade el componente si hace falta).</summary>
        public static void ShakeMain(float amount)
        {
            if (amount <= 0.001f) return;
            var cam = Camera.main;
            if (cam == null) return;
            var shake = cam.GetComponent<CameraShake>();
            if (shake == null) shake = cam.gameObject.AddComponent<CameraShake>();
            shake.AddTrauma(amount);
        }
    }
}
