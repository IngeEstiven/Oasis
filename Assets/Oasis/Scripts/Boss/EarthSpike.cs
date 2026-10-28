using UnityEngine;

namespace Oasis
{
    /// <summary>Púa de roca que sale del suelo tras un aviso rojo.</summary>
    public class EarthSpike : MonoBehaviour
    {
        enum Phase { Warning, Rising, Holding, Sinking }

        Vector3 ground;
        float delay, damage, t;
        Material stone;
        Transform spike;
        Phase phase = Phase.Warning;

        const float Height = 3.4f;
        const float RiseTime = 0.12f;
        const float HoldTime = 1.2f;
        const float SinkTime = 0.4f;

        public static void Erupt(Vector3 groundPos, float delay, float damage, Material stone, Material warning)
        {
            var go = new GameObject("Pua");
            go.transform.position = groundPos;
            var s = go.AddComponent<EarthSpike>();
            s.ground = groundPos;
            s.delay = delay;
            s.damage = damage;
            s.stone = stone != null ? stone : OasisMaterials.Lit(new Color(0.42f, 0.4f, 0.37f));
            FxUtil.Telegraph(groundPos, 1.1f, delay, warning);
        }

        void Update()
        {
            t += Time.deltaTime;
            switch (phase)
            {
                case Phase.Warning:
                    if (t >= delay) StartRising();
                    break;

                case Phase.Rising:
                    {
                        float k = Mathf.Clamp01(t / RiseTime);
                        spike.position = ground + Vector3.up * Mathf.Lerp(-Height, Height * 0.35f, k);
                        if (k >= 1f) { phase = Phase.Holding; t = 0f; }
                        break;
                    }

                case Phase.Holding:
                    if (t >= HoldTime) { phase = Phase.Sinking; t = 0f; }
                    break;

                case Phase.Sinking:
                    {
                        float k = Mathf.Clamp01(t / SinkTime);
                        spike.position = ground + Vector3.up * Mathf.Lerp(Height * 0.35f, -Height, k);
                        if (k >= 1f) Destroy(gameObject);
                        break;
                    }
            }
        }

        void StartRising()
        {
            phase = Phase.Rising;
            t = 0f;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PuaRoca";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = stone;
            spike = go.transform;
            spike.SetParent(transform, false);
            spike.localScale = new Vector3(0.9f, Height, 0.9f);
            spike.rotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
            spike.position = ground - Vector3.up * Height;

            FxUtil.Debris(ground, 3, stone, 5f);
            FxUtil.BreakDestructibles(ground, 1.4f);

            var player = PlayerHealth.Instance;
            if (player != null && !player.IsDead)
            {
                Vector3 pp = player.transform.position;
                Vector3 flat = new Vector3(pp.x - ground.x, 0f, pp.z - ground.z);
                if (flat.magnitude < 1.3f && pp.y - ground.y < 2.5f)
                {
                    player.TakeDamage(damage, pp, gameObject);
                    var ctrl = player.GetComponent<OasisPlayerController>();
                    if (ctrl != null) ctrl.AddKnockback(flat.normalized * 4f + Vector3.up * 9f);
                }
            }
        }
    }
}
