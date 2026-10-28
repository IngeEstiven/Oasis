using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// La Llave del Archivo: la suelta el golem al morir. Flota, gira y tiene un haz de luz
    /// para verla de lejos. Se recoge con E / Triángulo.
    /// </summary>
    public class KeyPickup : Interactable
    {
        public string keyId = PlayerInventory.LibraryKey;
        public string displayName = "Llave del Archivo";

        Transform visual, beam, ring;
        Light glowLight;
        bool taken;
        float t;

        static readonly Color Gold = new Color(1f, 0.78f, 0.25f);

        public override string Prompt => $"Recoger {displayName}";
        public override bool CanInteract => base.CanInteract && !taken;

        /// <summary>Crea la llave en el suelo. 'dropFrom' es desde dónde cae (por ejemplo el pecho del golem).</summary>
        public static KeyPickup Spawn(Vector3 groundPos, Vector3 dropFrom)
        {
            var go = new GameObject("LlaveDelArchivo");
            go.transform.position = groundPos;
            var key = go.AddComponent<KeyPickup>();
            key.proximityRadius = 2.8f;
            key.Build();

            // Cae desde el golem con rebote
            key.visual.position = dropFrom;
            Tween.Position(key.visual, groundPos + Vector3.up * 1.2f, 1.1f, Ease.OutBounce);
            Juice.PopIn(key.beam, 1f, 0.6f, 0.9f);
            FxUtil.Burst(dropFrom, Gold, 2.5f, 0.35f);
            return key;
        }

        void Build()
        {
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.7f;
            col.center = Vector3.up * 1.2f;

            var gold = OasisMaterials.CreateLit(Gold, 0.8f);
            gold.SetFloat("_Metallic", 0.85f);
            var gem = OasisMaterials.Glow(new Color(1f, 0.15f, 0.1f), 3f);
            var glow = OasisMaterials.Glow(Gold, 2f);

            visual = new GameObject("Llave").transform;
            visual.SetParent(transform, false);
            visual.localPosition = Vector3.up * 1.2f;
            var model = new GameObject("Modelo").transform;
            model.SetParent(visual, false);
            model.localScale = Vector3.one * 1.4f;

            // Aro (cabeza de la llave)
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Part(model, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.16f, 0.32f + Mathf.Sin(a) * 0.16f, 0f),
                    new Vector3(0.075f, 0.075f, 0.06f), new Vector3(0f, 0f, a * Mathf.Rad2Deg), gold);
            }
            Part(model, PrimitiveType.Sphere, new Vector3(0f, 0.32f, 0f), Vector3.one * 0.1f, Vector3.zero, gem);
            // Cuello, vara y dientes
            Part(model, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.12f, 0.05f, 0.08f), Vector3.zero, gold);
            Part(model, PrimitiveType.Cube, new Vector3(0f, -0.13f, 0f), new Vector3(0.055f, 0.5f, 0.055f), Vector3.zero, gold);
            Part(model, PrimitiveType.Cube, new Vector3(0.065f, -0.33f, 0f), new Vector3(0.1f, 0.05f, 0.045f), Vector3.zero, gold);
            Part(model, PrimitiveType.Cube, new Vector3(0.05f, -0.23f, 0f), new Vector3(0.07f, 0.045f, 0.045f), Vector3.zero, gold);

            // Haz de luz y anillo en el suelo
            beam = new GameObject("Haz").transform;
            beam.SetParent(transform, false);
            Part(beam, PrimitiveType.Cylinder, Vector3.up * 4f, new Vector3(0.08f, 4f, 0.08f), Vector3.zero, glow);
            ring = Part(transform, PrimitiveType.Cylinder, Vector3.up * 0.05f, new Vector3(1.6f, 0.01f, 1.6f), Vector3.zero, glow);

            glowLight = visual.gameObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = Gold;
            glowLight.range = 6f;
            glowLight.intensity = 2.5f;
            glowLight.shadows = LightShadows.None;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        void Update()
        {
            if (taken) return;
            t += Time.deltaTime;
            visual.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            if (visual.childCount > 0)
                visual.GetChild(0).localPosition = Vector3.up * (Mathf.Sin(t * 2f) * 0.08f);
            float pulse = 1f + Mathf.Sin(t * 3f) * 0.12f;
            ring.localScale = new Vector3(1.6f * pulse, 0.01f, 1.6f * pulse);
            glowLight.intensity = 2.2f + Mathf.Sin(t * 3f) * 0.6f;
        }

        public override void Interact(PlayerInteractor who)
        {
            if (taken) return;
            taken = true;

            var inv = PlayerInventory.Instance;
            if (inv != null) inv.AddKey(keyId);

            ImpactFrame.Play(0.3f, Gold);
            FxUtil.Burst(visual.position, Gold, 2f, 0.3f);
            OasisHUD.Notify(displayName, "La puerta de la biblioteca te espera detrás del guardián", NotifyKind.Item);
            OasisHUD.Instance.SetObjective("Entra a la biblioteca",
                "Usa la <color=#ffd166>Llave del Archivo</color> en la puerta del templo, donde vigilaba el golem.");

            Tween.StopAll(onTarget: visual);
            Juice.PopOut(visual, 0.3f);
            Juice.PopOut(beam, 0.3f);
            Juice.PopOut(ring, 0.3f);
            Destroy(gameObject, 0.35f);
        }

        void OnDestroy()
        {
            if (visual != null) Tween.StopAll(onTarget: visual);
            if (beam != null) Tween.StopAll(onTarget: beam);
            if (ring != null) Tween.StopAll(onTarget: ring);
        }
    }
}
