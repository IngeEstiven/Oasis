using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>Bolsa de oro que suelta el Archivista. Se recoge con E / Triángulo.</summary>
    public class GoldBag : Interactable
    {
        int amount;
        Transform visual;
        float t;
        bool taken;

        public override string Prompt => $"Recoger bolsa de oro ({amount})";
        public override bool CanInteract => base.CanInteract && !taken;

        public static GoldBag Spawn(Vector3 groundPos, int amount)
        {
            var go = new GameObject("BolsaDeOro");
            go.transform.position = groundPos;
            var b = go.AddComponent<GoldBag>();
            b.amount = amount;
            b.proximityRadius = 2.6f;
            b.Build();
            Juice.PopIn(b.visual, 1f, 0.6f);
            ParticleFx.Pillar(groundPos, new Color(1f, 0.8f, 0.2f), 6f, 70, 0.7f);
            SynthAudio.Play(SynthAudio.Sound.Coin, 0.8f, 0.8f);
            return b;
        }

        void Build()
        {
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.7f;
            col.center = Vector3.up * 0.7f;

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);

            var sack = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, new Color(0.55f, 0.36f, 0.18f), 0.15f, 2f);
            var rope = OasisMaterials.Glow(new Color(1f, 0.75f, 0.25f), 1.3f);
            var coin = OasisMaterials.Shiny(new Color(1f, 0.8f, 0.2f), 0.85f, 0.9f);

            Part(PrimitiveType.Sphere, new Vector3(0f, 0.45f, 0f), new Vector3(0.85f, 0.75f, 0.85f), sack);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.86f, 0f), new Vector3(0.32f, 0.12f, 0.32f), sack);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(0.36f, 0.025f, 0.36f), rope);
            Part(PrimitiveType.Sphere, new Vector3(0f, 1.0f, 0f), new Vector3(0.38f, 0.18f, 0.38f), sack);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f;
                var c = Part(PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * 0.55f, 0.04f + (i % 3) * 0.03f, Mathf.Sin(a) * 0.55f),
                             new Vector3(0.16f, 0.015f, 0.16f), coin);
                c.localRotation = Quaternion.Euler(Random.Range(-15f, 15f), 0f, Random.Range(-15f, 15f));
            }

            var l = visual.gameObject.AddComponent<Light>();
            l.color = new Color(1f, 0.8f, 0.3f);
            l.range = 4f;
            l.intensity = 2.2f;
            l.shadows = LightShadows.None;
        }

        Transform Part(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(visual, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        void Update()
        {
            if (taken) return;
            t += Time.deltaTime;
            visual.localRotation = Quaternion.Euler(0f, t * 40f, Mathf.Sin(t * 2f) * 4f);
        }

        public override void Interact(PlayerInteractor who)
        {
            if (taken) return;
            taken = true;
            CoinShower.Spawn(visual.position + Vector3.up * 0.6f, amount);
            OasisHUD.Notify($"Bolsa de oro: +{amount}", "Gástalas en la bóveda de cofres", NotifyKind.Coin);
            ImpactFrame.Play(0.3f, new Color(1f, 0.85f, 0.3f));
            Tween.StopAll(onTarget: visual);
            Juice.PopOut(visual, 0.3f);
            Destroy(gameObject, 0.35f);
        }

        void OnDestroy()
        {
            if (visual != null) Tween.StopAll(onTarget: visual);
        }
    }
}
