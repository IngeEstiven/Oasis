using UnityEngine;
using UnityEngine.InputSystem;

namespace Oasis
{
    /// <summary>
    /// Controlador en primera persona con el nuevo Input System.
    /// Sustituye a SunTemple.CharController_Motor (que solo entendía teclado/ratón).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(OasisInput))]
    public class OasisPlayerController : MonoBehaviour
    {
        [Header("Referencias")]
        [Tooltip("La cámara hija del jugador. Si se deja vacío se busca sola.")]
        public Transform cameraPivot;

        [Header("Movimiento")]
        public float moveSpeed = 7f;
        public float sprintMultiplier = 1.6f;
        public float jumpHeight = 1.3f;
        public float gravity = -22f;
        [Tooltip("Qué tan rápido acelera/frena (más alto = más seco).")]
        public float acceleration = 12f;

        [Header("Esquiva (con invulnerabilidad)")]
        public float dodgeDistance = 6f;
        public float dodgeDuration = 0.28f;
        public float dodgeCooldown = 0.7f;

        [Header("Cámara")]
        [Tooltip("Grados por pixel de ratón.")]
        public float mouseSensitivity = 0.12f;
        [Tooltip("Grados por segundo con el stick derecho a tope.")]
        public float gamepadLookSpeed = 170f;
        public bool invertY = false;
        public float minPitch = -80f;
        public float maxPitch = 80f;

        public bool IsDodging => dodgeTimer > 0f;
        public bool IsGrounded => cc != null && cc.isGrounded;
        public bool Paused { get; private set; }
        /// <summary>Bloquea el control (por ejemplo al morir).</summary>
        public bool ControlsLocked { get; set; }
        public OasisInput InputSource => input;
        public Vector3 Velocity { get; private set; }

        CharacterController cc;
        OasisInput input;
        Vector3 planarVel, knockback, dodgeDir;
        float verticalVel, yaw, pitch, dodgeTimer, dodgeCd;
        bool sprintLatched;
        float dashSpeed;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            input = GetComponent<OasisInput>();
            if (cameraPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }

            // Apagamos los scripts viejos de Sun Temple que leen el Input antiguo.
            var oldMotor = GetComponent<SunTemple.CharController_Motor>();
            if (oldMotor != null) oldMotor.enabled = false;
            var oldCursor = GetComponent<Sun_Temple.CursorLock>();
            if (oldCursor != null) oldCursor.enabled = false;
        }

        void Start()
        {
            yaw = transform.eulerAngles.y;
            if (cameraPivot != null)
            {
                float x = cameraPivot.localEulerAngles.x;
                pitch = x > 180f ? x - 360f : x;
            }
            SetCursorLocked(true);
            ResetPointerState();
        }

        void Update()
        {
            if (GameTime.Modal) return; // ventana del reto abierta
            if (input.Pause.WasPressedThisFrame()) SetPaused(!Paused);
            if (Paused) return;

            float dt = Time.deltaTime;
            if (!ControlsLocked) Look(dt);
            ApplyCameraRotation();
            Locomotion(dt);
        }

        void Look(float dt)
        {
            Vector2 mouse = input.LookMouse.ReadValue<Vector2>() * mouseSensitivity;

            Vector2 stick = input.LookStick.ReadValue<Vector2>();
            float mag = stick.magnitude;
            if (mag > 0.001f) stick = stick / mag * (mag * mag); // curva: más precisión en movimientos pequeños

            Vector2 delta = mouse + stick * gamepadLookSpeed * dt;
            yaw += delta.x;
            pitch += (invertY ? 1f : -1f) * delta.y;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        void ApplyCameraRotation()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Locomotion(float dt)
        {
            Vector2 mv = ControlsLocked ? Vector2.zero : input.Move.ReadValue<Vector2>();
            if (mv.sqrMagnitude > 1f) mv.Normalize();

            // Correr: Shift mantenido en teclado; L3 en mando se queda "pegado" hasta que sueltes el stick.
            if (input.Sprint.WasPressedThisFrame() && input.UsingGamepad) sprintLatched = true;
            if (mv.sqrMagnitude < 0.04f) sprintLatched = false;
            bool sprint = (input.Sprint.IsPressed() || sprintLatched) && mv.y > 0.1f;

            Vector3 wish = transform.TransformDirection(new Vector3(mv.x, 0f, mv.y)) * moveSpeed * (sprint ? sprintMultiplier : 1f) * PlayerBuffs.Speed;
            planarVel = Vector3.Lerp(planarVel, wish, 1f - Mathf.Exp(-acceleration * dt));

            // Esquiva
            dodgeCd -= dt;
            if (!ControlsLocked && input.Dodge.WasPressedThisFrame() && dodgeCd <= 0f && dodgeTimer <= 0f)
            {
                dodgeDir = wish.sqrMagnitude > 0.01f ? wish.normalized : -transform.forward;
                dodgeTimer = dodgeDuration;
                dodgeCd = dodgeCooldown + dodgeDuration;
                GamepadFeedback.Rumble(0.1f, 0.35f, 0.12f);
            }

            Vector3 motion;
            if (dodgeTimer > 0f)
            {
                dodgeTimer -= dt;
                motion = dodgeDir * (dashSpeed > 0f ? dashSpeed : dodgeDistance / dodgeDuration);
                if (dodgeTimer <= 0f) dashSpeed = 0f;
                planarVel = dodgeDir * moveSpeed;
            }
            else motion = planarVel;

            // Empujón externo (golpes del jefe)
            motion += knockback;
            knockback = Vector3.Lerp(knockback, Vector3.zero, 1f - Mathf.Exp(-6f * dt));

            // Salto y gravedad
            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            if (!ControlsLocked && cc.isGrounded && input.Jump.WasPressedThisFrame())
                verticalVel = Mathf.Sqrt(2f * jumpHeight * -gravity);
            verticalVel += gravity * dt;
            motion.y = verticalVel + knockback.y;

            Vector3 before = transform.position;
            cc.Move(motion * dt);
            Velocity = dt > 0f ? (transform.position - before) / dt : Vector3.zero;
        }

        /// <summary>Embestida hacia delante con invulnerabilidad (la usa la espada).</summary>
        public void Dash(Vector3 direction, float distance, float duration)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = transform.forward;
            dodgeDir = direction.normalized;
            dodgeTimer = duration;
            dashSpeed = distance / duration;
        }

        public void AddKnockback(Vector3 impulse)
        {
            knockback += new Vector3(impulse.x, 0f, impulse.z);
            if (impulse.y > 0f) verticalVel = Mathf.Max(verticalVel, impulse.y);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            yaw = rotation.eulerAngles.y;
            pitch = 0f;
            planarVel = knockback = Vector3.zero;
            verticalVel = 0f;
        }

        /// <summary>
        /// Al volver al juego reseteamos el ratón: si Unity se pierde el "soltar clic" (pasa al
        /// hacer clic para enfocar la ventana Game), el ataque se quedaría disparando solo.
        /// </summary>
        static void ResetPointerState()
        {
            if (Mouse.current != null) InputSystem.ResetDevice(Mouse.current);
        }

        public void SetPaused(bool paused)
        {
            if (!paused) ResetPointerState();
            Paused = paused;
            GameTime.SetPaused(paused);
            SetCursorLocked(!paused);
            OasisHUD.Instance.SetPaused(paused);
            if (paused) GamepadFeedback.ResetAll();
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus || GameTime.Modal) return;
            ResetPointerState();
            if (!Paused) SetCursorLocked(true);
        }

        void OnDisable()
        {
            GameTime.ResetAll();
        }
    }
}
