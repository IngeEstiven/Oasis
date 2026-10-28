using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>Monedas que saltan y vuelan hacia el jugador. Al llegar la última se suman al inventario.</summary>
    public class CoinShower : MonoBehaviour
    {
        class Coin
        {
            public Transform t;
            public Vector3 v;
            public float delay;
        }

        readonly List<Coin> coins = new List<Coin>();
        int amount;
        float time;
        bool paid;

        public static void Spawn(Vector3 pos, int amount)
        {
            var go = new GameObject("LluviaDeMonedas");
            go.transform.position = pos;
            go.AddComponent<CoinShower>().Init(amount);
        }

        void Init(int total)
        {
            amount = total;
            int count = Mathf.Clamp(total / 5, 4, 20);
            var gold = OasisMaterials.Shiny(new Color(1f, 0.8f, 0.2f), 0.85f, 0.9f);

            for (int i = 0; i < count; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = "Moneda";
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.position = transform.position;
                c.transform.localScale = new Vector3(0.22f, 0.015f, 0.22f);
                c.transform.rotation = Random.rotation;
                var r = c.GetComponent<Renderer>();
                r.sharedMaterial = gold;
                r.shadowCastingMode = ShadowCastingMode.Off;
                Vector3 dir = Random.insideUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.8f;
                coins.Add(new Coin { t = c.transform, v = dir.normalized * Random.Range(3.5f, 6.5f), delay = i * 0.04f });
            }
            SynthAudio.Play(SynthAudio.Sound.Coin, 0.8f);
        }

        void Update()
        {
            time += Time.deltaTime;
            var cam = Camera.main;
            Vector3 target = cam != null ? cam.transform.position - Vector3.up * 0.35f : transform.position;

            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i];
                c.t.Rotate(720f * Time.deltaTime, 0f, 0f, Space.Self);
                if (time < 0.7f + c.delay)
                {
                    c.v.y -= 12f * Time.deltaTime;
                    c.t.position += c.v * Time.deltaTime;
                }
                else
                {
                    float speed = 10f + (time - 0.7f) * 25f;
                    c.t.position = Vector3.MoveTowards(c.t.position, target, speed * Time.deltaTime);
                    if (Vector3.Distance(c.t.position, target) < 0.35f)
                    {
                        Destroy(c.t.gameObject);
                        coins.RemoveAt(i);
                        GamepadFeedback.Rumble(0f, 0.25f, 0.04f);
                        SynthAudio.Play(SynthAudio.Sound.Coin, 0.35f, 1f + (coins.Count % 5) * 0.06f);
                    }
                }
            }

            if (!paid && (coins.Count == 0 || time > 5f))
            {
                paid = true;
                var inv = PlayerInventory.Instance;
                if (inv != null) inv.AddCoins(amount);
                foreach (var c in coins) if (c.t != null) Destroy(c.t.gameObject);
                coins.Clear();
                Destroy(gameObject);
            }
        }
    }
}
