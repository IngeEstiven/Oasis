using UnityEngine;
using UnityEngine.InputSystem;

namespace Oasis
{
    /// <summary>
    /// Tu personaje (modelo importado de OasisAssetLibrary.playerModel). En primera persona no se ve;
    /// con V (teclado) o Create/Select (mando) pasas a tercera persona por encima del hombro y la ves
    /// caminar, correr y saltar. Si no hay modelo asignado, este componente no hace nada.
    /// </summary>
    [DefaultExecutionOrder(50)] // después del controlador (que gira la cámara), antes del LateUpdate del temblor
    public class PlayerAvatar : MonoBehaviour
    {
        public static bool ThirdPerson { get; private set; }

        public Vector3 shoulderOffset = new Vector3(0.6f, 0.25f, -3.1f);
        public float modelHeight = 1.7f;

        OasisPlayerController ctrl;
        Transform cam, viewRoot, model;
        CameraShake shake;
        Animator anim;
        Renderer[] weaponRenderers;
        float refreshTimer, currentDist, airTime;
        PlayerCombat combat;
        Transform hand, handWeapon;
        int shownWeapon = -1;
        bool wasGrounded = true;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            ThirdPerson = false;
            var lib = OasisAssetLibrary.Instance;
            if (lib == null || lib.playerModel == null) return;
            var pc = FindAnyObjectByType<OasisPlayerController>();
            if (pc != null && pc.GetComponent<PlayerAvatar>() == null) pc.gameObject.AddComponent<PlayerAvatar>();
        }

        void Start()
        {
            ctrl = GetComponent<OasisPlayerController>();
            var lib = OasisAssetLibrary.Instance;
            if (ctrl == null || ctrl.cameraPivot == null || lib == null || lib.playerModel == null) { enabled = false; return; }
            cam = ctrl.cameraPivot;
            shake = cam.GetComponent<CameraShake>();
            if (shake == null) shake = cam.gameObject.AddComponent<CameraShake>();

            var go = OasisAssetLibrary.Fit(lib.playerModel, transform, modelHeight, OasisAssetLibrary.FitMode.Height);
            model = go.transform;
            // La base del CharacterController: el modelo se apoya en el suelo
            var cc = GetComponent<CharacterController>();
            if (cc != null) model.localPosition = new Vector3(0f, cc.center.y - cc.height * 0.5f, 0f);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 2; // que no bloquee rayos
            // El modelo trae pistolas y rifle de ciencia ficción: los quitamos (ella lleva tus armas)
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Scifi")) t.gameObject.SetActive(false);
            combat = GetComponent<PlayerCombat>();
            anim = go.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                if (lib.playerAnimator != null) anim.runtimeAnimatorController = lib.playerAnimator;
                anim.applyRootMotion = false;
                if (anim.runtimeAnimatorController == null) anim = null;
            }
            if (anim != null && anim.isHuman) hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            model.gameObject.SetActive(false);
            currentDist = -shoulderOffset.z;
        }

        /// <summary>Copia del arma que llevas, en su mano (en tercera persona).</summary>
        void LateUpdate()
        {
            if (!ThirdPerson || hand == null || combat == null || combat.Current == null) return;
            if (combat.CurrentIndex != shownWeapon || handWeapon == null)
            {
                if (handWeapon != null) Destroy(handWeapon.gameObject);
                shownWeapon = combat.CurrentIndex;
                var src = combat.Current.Model;
                if (src == null) return;
                handWeapon = Instantiate(src.gameObject, model).transform;
                handWeapon.gameObject.SetActive(true);
                foreach (var r in handWeapon.GetComponentsInChildren<Renderer>(true))
                {
                    r.forceRenderingOff = false;
                    r.gameObject.layer = 2;
                }
                foreach (var b in handWeapon.GetComponentsInChildren<Behaviour>(true))
                    if (!(b is Light)) b.enabled = false;
            }
            handWeapon.position = hand.position;
            handWeapon.rotation = model.rotation * Quaternion.Euler(15f, 0f, -10f);
        }

        void Update()
        {
            if (cam == null) return;
            if (!GameTime.Modal && !ctrl.Paused && TogglePressed()) SetThirdPerson(!ThirdPerson);

            if (ThirdPerson)
            {
                UpdateCamera();
                UpdateAnimator();
                HideWeapons(true);
            }
        }

        static bool TogglePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.selectButton.wasPressedThisFrame;
        }

        public void SetThirdPerson(bool on)
        {
            ThirdPerson = on;
            model.gameObject.SetActive(on);
            if (!on)
            {
                shake.extraOffset = Vector3.zero;
                HideWeapons(false);
            }
            SynthAudio.Play(SynthAudio.Sound.Switch, 0.5f, on ? 1.1f : 0.9f);
        }

        void UpdateCamera()
        {
            // Posición del ojo (sin el desplazamiento) en coordenadas del jugador
            Vector3 eyeLocal = cam.localPosition - shake.extraOffset;
            Quaternion pitchRot = cam.localRotation;
            Vector3 dirLocal = pitchRot * shoulderOffset;
            float want = dirLocal.magnitude;

            // Que la cámara no se meta dentro de las paredes
            Vector3 eyeWorld = transform.TransformPoint(eyeLocal);
            Vector3 dirWorld = transform.TransformDirection(dirLocal / want);
            float dist = want;
            if (Physics.SphereCast(eyeWorld, 0.25f, dirWorld, out var hit, want, ~(1 << 2), QueryTriggerInteraction.Ignore))
                dist = Mathf.Max(0.4f, hit.distance - 0.1f);
            // Se acerca de golpe y se aleja suave
            currentDist = dist < currentDist ? dist : Mathf.MoveTowards(currentDist, dist, Time.deltaTime * 4f);
            shake.extraOffset = dirLocal / want * currentDist;
        }

        void UpdateAnimator()
        {
            if (anim == null) return;
            Vector3 v = ctrl.Velocity;
            v.y = 0f;
            float top = ctrl.moveSpeed * ctrl.sprintMultiplier;
            anim.SetFloat(SpeedId, Mathf.Clamp01(v.magnitude / Mathf.Max(0.1f, top)), 0.08f, Time.deltaTime);
            // En escaleras el CharacterController "pierde" el suelo un instante: solo cuenta si dura
            airTime = ctrl.IsGrounded ? 0f : airTime + Time.deltaTime;
            bool grounded = airTime < 0.18f;
            if (grounded != wasGrounded) anim.SetBool(GroundedId, grounded);
            wasGrounded = grounded;
        }

        /// <summary>En tercera persona no dibujamos las armas de primera persona (siguen funcionando igual).</summary>
        void HideWeapons(bool hide)
        {
            if (viewRoot == null) viewRoot = cam.Find("Armas_1aPersona");
            if (viewRoot == null) return;
            refreshTimer -= Time.deltaTime;
            if (weaponRenderers == null || refreshTimer <= 0f || !hide)
            {
                if (!hide && weaponRenderers != null)
                    foreach (var r in weaponRenderers) if (r != null) r.forceRenderingOff = false;
                weaponRenderers = viewRoot.GetComponentsInChildren<Renderer>(true);
                refreshTimer = 0.3f;
            }
            foreach (var r in weaponRenderers) if (r != null) r.forceRenderingOff = hide;
        }

        void OnDisable()
        {
            if (ThirdPerson && model != null) SetThirdPerson(false);
        }
    }
}
