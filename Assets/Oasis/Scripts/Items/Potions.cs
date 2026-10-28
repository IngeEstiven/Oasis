using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    public enum PotionType { Vida, Fuerza, Velocidad, Escudo, Enfoque }

    /// <summary>Datos de cada poción: nombre, color, efecto y duración.</summary>
    public static class PotionInfo
    {
        public static readonly PotionType[] All =
            { PotionType.Vida, PotionType.Fuerza, PotionType.Velocidad, PotionType.Escudo, PotionType.Enfoque };

        public static string Name(PotionType t)
        {
            switch (t)
            {
                case PotionType.Vida: return "Poción de Vida";
                case PotionType.Fuerza: return "Poción de Fuerza";
                case PotionType.Velocidad: return "Poción de Velocidad";
                case PotionType.Escudo: return "Poción de Piel de Piedra";
                default: return "Poción de Enfoque";
            }
        }

        public static string Short(PotionType t)
        {
            switch (t)
            {
                case PotionType.Vida: return "VIDA";
                case PotionType.Fuerza: return "FUERZA";
                case PotionType.Velocidad: return "VELOCIDAD";
                case PotionType.Escudo: return "ESCUDO";
                default: return "ENFOQUE";
            }
        }

        public static string Effect(PotionType t)
        {
            switch (t)
            {
                case PotionType.Vida: return "Recupera 60 de vida";
                case PotionType.Fuerza: return "+50% de daño durante 30 s";
                case PotionType.Velocidad: return "+35% de velocidad durante 30 s";
                case PotionType.Escudo: return "Recibes 50% menos daño durante 20 s";
                default: return "Habilidades se recargan el doble de rápido durante 25 s";
            }
        }

        public static float Duration(PotionType t)
        {
            switch (t)
            {
                case PotionType.Fuerza: return 30f;
                case PotionType.Velocidad: return 30f;
                case PotionType.Escudo: return 20f;
                case PotionType.Enfoque: return 25f;
                default: return 0f;
            }
        }

        public static Color Tint(PotionType t)
        {
            switch (t)
            {
                case PotionType.Vida: return new Color(1f, 0.15f, 0.2f);
                case PotionType.Fuerza: return new Color(1f, 0.55f, 0.05f);
                case PotionType.Velocidad: return new Color(0.3f, 1f, 0.4f);
                case PotionType.Escudo: return new Color(0.6f, 0.75f, 1f);
                default: return new Color(0.75f, 0.35f, 1f);
            }
        }

        /// <summary>Tipo al azar (la de vida sale más).</summary>
        public static PotionType Random()
        {
            float r = UnityEngine.Random.value;
            if (r < 0.4f) return PotionType.Vida;
            return All[UnityEngine.Random.Range(1, All.Length)];
        }
    }

    /// <summary>Poción que flota en el mundo. Se recoge con E / Triángulo y va al inventario.</summary>
    public class PotionPickup : Interactable
    {
        public PotionType type = PotionType.Vida;

        Transform visual;
        float t, seed;
        bool taken;

        public override string Prompt => $"Recoger {PotionInfo.Name(type)}";
        public override bool CanInteract => base.CanInteract && !taken;

        public static PotionPickup Spawn(PotionType type, Vector3 groundPos, bool pop = true)
        {
            var go = new GameObject("Pocion_" + type);
            go.transform.position = groundPos;
            var p = go.AddComponent<PotionPickup>();
            p.type = type;
            p.proximityRadius = 2.3f;
            p.seed = UnityEngine.Random.value * 10f;
            p.Build();
            if (pop) Juice.PopIn(p.visual, 1f, 0.5f);
            return p;
        }

        void Build()
        {
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.5f;
            col.center = Vector3.up * 0.9f;

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            visual.localPosition = Vector3.up * 0.9f;

            var lib = OasisAssetLibrary.Instance;
            int idx = (int)type;
            GameObject imported = null;
            if (lib != null && lib.potionModels != null && idx < lib.potionModels.Length && lib.potionModels[idx] != null)
            {
                imported = OasisAssetLibrary.Fit(lib.potionModels[idx], visual, 0.5f * lib.potionModelScale, OasisAssetLibrary.FitMode.Height);
                if (imported != null) imported.transform.localPosition = Vector3.down * 0.22f;
            }
            if (imported == null) BuildFlask(visual, PotionInfo.Tint(type));

            var light = visual.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = PotionInfo.Tint(type);
            light.range = 3f;
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;
        }

        /// <summary>Frasco hecho con primitivas: cuerpo de cristal oscuro, líquido brillante, cuello y corcho.</summary>
        public static void BuildFlask(Transform parent, Color liquid)
        {
            var glass = OasisMaterials.Shiny(new Color(0.15f, 0.18f, 0.22f), 0.95f);
            var liquidMat = OasisMaterials.Glow(liquid, 2.2f);
            var cork = ProceduralTextures.Cached(ProceduralTextures.Kind.Wood, new Color(0.8f, 0.6f, 0.4f), 0.1f, 0.5f);
            var gold = OasisMaterials.Glow(new Color(1f, 0.8f, 0.35f), 1.2f);

            Part(parent, PrimitiveType.Sphere, new Vector3(0f, 0f, 0f), new Vector3(0.32f, 0.32f, 0.32f), glass);
            Part(parent, PrimitiveType.Sphere, new Vector3(0f, -0.02f, 0f), new Vector3(0.27f, 0.25f, 0.27f), liquidMat);
            Part(parent, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.1f, 0.07f, 0.1f), glass);
            Part(parent, PrimitiveType.Cylinder, new Vector3(0f, 0.17f, 0f), new Vector3(0.14f, 0.012f, 0.14f), gold);
            Part(parent, PrimitiveType.Cylinder, new Vector3(0f, 0.29f, 0f), new Vector3(0.085f, 0.04f, 0.085f), cork);
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        void Update()
        {
            if (taken) return;
            t += Time.deltaTime;
            visual.localPosition = Vector3.up * (0.9f + Mathf.Sin(t * 2.2f + seed) * 0.1f);
            visual.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
        }

        public override void Interact(PlayerInteractor who)
        {
            if (taken) return;
            taken = true;
            var inv = PlayerInventory.Instance;
            if (inv != null) inv.AddPotion(type);
            ParticleFx.Burst(visual.position, PotionInfo.Tint(type), 20, 3f, 0.2f, 0.5f);
            OasisHUD.Notify(PotionInfo.Name(type), PotionInfo.Effect(type) + "  ·  Úsala con L1 / Q", NotifyKind.Item);
            Tween.StopAll(onTarget: visual);
            Juice.PopOut(visual, 0.25f);
            Destroy(gameObject, 0.3f);
        }

        void OnDestroy()
        {
            if (visual != null) Tween.StopAll(onTarget: visual);
        }
    }
}
