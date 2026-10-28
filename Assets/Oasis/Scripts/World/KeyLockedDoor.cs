using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Puerta de Sun Temple que solo se abre con una llave (la que suelta el golem).
    /// Al abrirla empieza el reto de la biblioteca.
    /// </summary>
    [RequireComponent(typeof(SunTemple.Door))]
    public class KeyLockedDoor : Interactable
    {
        public string keyId = PlayerInventory.LibraryKey;
        public string doorLabel = "la biblioteca";
        [Tooltip("Reto que empieza al abrir la puerta. Si se deja vacío se busca solo.")]
        public LibraryChallenge challenge;

        SunTemple.Door door;
        bool unlocked;
        float nextLockedMessage;

        public bool Unlocked => unlocked;

        void Awake() => door = GetComponent<SunTemple.Door>();

        void Start()
        {
            if (!unlocked) door.IsLocked = true;
            if (challenge == null) challenge = FindAnyObjectByType<LibraryChallenge>();
        }

        bool HasKey => PlayerInventory.Instance != null && PlayerInventory.Instance.HasKey(keyId);

        public override bool CanInteract => base.CanInteract && !unlocked;

        public override string Prompt => HasKey
            ? $"Abrir {doorLabel} con la llave"
            : "Cerrada · necesitas la llave del guardián";

        public override void Interact(PlayerInteractor who)
        {
            if (unlocked) return;

            if (!HasKey)
            {
                if (Time.time >= nextLockedMessage)
                {
                    nextLockedMessage = Time.time + 2.5f;
                    OasisHUD.Notify("Puerta cerrada", "El golem guardián lleva la llave consigo", NotifyKind.Danger);
                    CameraShake.ShakeMain(0.15f);
                    GamepadFeedback.Rumble(0.2f, 0.4f, 0.12f);
                }
                return;
            }

            PlayerInventory.Instance.UseKey(keyId);
            Unlock();
        }

        /// <summary>Abre la puerta sin llave (lo usa el menú de debug).</summary>
        public void Unlock()
        {
            unlocked = true;
            door.IsLocked = false;
            if (door.DoorClosed) door.Activate();

            ImpactFrame.Play(0.35f, new Color(1f, 0.85f, 0.4f));
            SynthAudio.Play(SynthAudio.Sound.Unlock, 0.9f);
            OasisHUD.Notify("Puerta abierta", $"Has abierto {doorLabel}", NotifyKind.Success);

            if (challenge == null) challenge = FindAnyObjectByType<LibraryChallenge>();

            // Punto de reaparición justo dentro de la biblioteca
            var hp = PlayerHealth.Instance;
            if (hp != null && challenge != null)
            {
                Vector3 inward = challenge.transform.position - transform.position;
                inward.y = 0f;
                if (inward.sqrMagnitude > 0.01f)
                {
                    inward.Normalize();
                    hp.SetCheckpoint(transform.position + inward * 2.5f + Vector3.up * 0.2f, Quaternion.LookRotation(inward));
                }
            }

            if (challenge != null) challenge.Begin(transform);
            else OasisHUD.Instance.ClearObjective();
        }
    }
}
