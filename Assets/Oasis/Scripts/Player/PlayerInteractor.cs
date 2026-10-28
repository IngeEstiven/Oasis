using System;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Botón de interactuar: E en teclado, Triángulo en el mando.
    /// Funciona con cualquier Interactable (llave, puerta con llave, libros) y con las puertas de Sun Temple.
    /// Muestra el aviso en pantalla con el botón correcto según lo que estés usando.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public float reach = 3.5f;

        Transform cam;
        OasisInput input;
        OasisPlayerController ctrl;
        readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>Botón según el dispositivo: ▲ verde (Triángulo) o [E].</summary>
        public string ButtonGlyph => input != null && input.UsingGamepad
            ? "<color=#4ade80>▲</color>"
            : "<color=#ffd166>[E]</color>";

        void Awake()
        {
            input = GetComponent<OasisInput>();
            ctrl = GetComponent<OasisPlayerController>();
            if (GetComponent<PlayerInventory>() == null) gameObject.AddComponent<PlayerInventory>();
        }

        void Start()
        {
            cam = ctrl != null && ctrl.cameraPivot != null ? ctrl.cameraPivot : Camera.main.transform;
        }

        void Update()
        {
            if (GameTime.Frozen) return;
            if (ctrl != null && ctrl.ControlsLocked) return;

            var target = FindInteractable();
            if (target != null)
            {
                OasisHUD.Instance.ShowPrompt($"{ButtonGlyph}  {target.Prompt}");
                if (input.Interact.WasPressedThisFrame()) target.Interact(this);
                return;
            }

            SunTempleDoor();
        }

        Interactable FindInteractable()
        {
            // 1) Lo que estás apuntando
            int count = Physics.SphereCastNonAlloc(cam.position, 0.2f, cam.forward, hits, reach, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, 0, count, HitComparer.Instance);
            for (int i = 0; i < count; i++)
            {
                var col = hits[i].collider;
                if (col.transform.IsChildOf(transform)) continue;
                var it = col.GetComponentInParent<Interactable>();
                if (it != null && it.CanInteract) return it;
                if (!col.isTrigger) break; // una pared tapa lo que haya detrás
            }

            // 2) Lo que tienes cerca y más o menos delante (cómodo con mando)
            Interactable best = null;
            float bestDist = float.MaxValue;
            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            fwd.Normalize();
            foreach (var it in Interactable.All)
            {
                if (it == null || it.proximityRadius <= 0f || !it.CanInteract) continue;
                Vector3 d = it.transform.position - transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > it.proximityRadius || dist >= bestDist) continue;
                if (dist > 0.8f && Vector3.Dot(fwd, d / dist) < 0.25f) continue;
                best = it;
                bestDist = dist;
            }
            return best;
        }

        void SunTempleDoor()
        {
            if (!Physics.Raycast(cam.position, cam.forward, out var hit, reach, ~0, QueryTriggerInteraction.Ignore)) return;
            var door = hit.collider.GetComponentInParent<SunTemple.Door>();
            if (door == null) return;

            if (door.IsLocked)
            {
                OasisHUD.Instance.ShowPrompt("Cerrada");
                return;
            }
            OasisHUD.Instance.ShowPrompt($"{ButtonGlyph}  {(door.DoorClosed ? "Abrir" : "Cerrar")}");
            if (input.Interact.WasPressedThisFrame()) door.Activate();
        }

        class HitComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitComparer Instance = new HitComparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
