using UnityEngine;
using UnityEngine.InputSystem;

namespace Oasis
{
    /// <summary>
    /// Acciones de entrada (Input System) para teclado/ratón y mando.
    /// "<Gamepad>" cubre cualquier mando: DualSense (PS5), DualShock 4, Xbox...
    ///
    /// DualSense:  Stick izq = moverse | Stick der = cámara | L3 = correr
    ///             X = saltar | Círculo = esquivar | R2 = atacar
    ///             R1 = habilidad 1 | L2 = habilidad 2 | Cuadrado = definitiva
    ///             Cruceta arriba = cambiar arma | L1 = beber poción | Cruceta izq/der = elegir poción
    ///             Triángulo = interactuar | Options = pausa
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class OasisInput : MonoBehaviour
    {
        public InputAction Move { get; private set; }
        public InputAction LookMouse { get; private set; }
        public InputAction LookStick { get; private set; }
        public InputAction Jump { get; private set; }
        public InputAction Sprint { get; private set; }
        public InputAction Dodge { get; private set; }
        public InputAction Attack { get; private set; }
        public InputAction Interact { get; private set; }
        public InputAction Pause { get; private set; }
        public InputAction Ability1 { get; private set; }
        public InputAction Ability2 { get; private set; }
        public InputAction Ultimate { get; private set; }
        public InputAction UsePotion { get; private set; }
        public InputAction NextPotion { get; private set; }
        public InputAction PrevPotion { get; private set; }
        public InputAction Weapon1 { get; private set; }
        public InputAction Weapon2 { get; private set; }
        public InputAction Weapon3 { get; private set; }
        public InputAction NextWeapon { get; private set; }
        public InputAction WeaponScroll { get; private set; }

        /// <summary>True si lo último que se tocó fue un mando (para mostrar los botones correctos).</summary>
        public bool UsingGamepad { get; private set; }

        InputAction[] all;

        void Awake()
        {
            Move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick");

            LookMouse = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            LookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");

            Jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");            // X
            Sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress"); // L3
            Dodge = Button("Dodge", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");        // Círculo
            Attack = Button("Attack", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");    // R2
            Interact = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonNorth");        // Triángulo
            Pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");               // Options

            Ability1 = Button("Ability1", "<Mouse>/rightButton", "<Gamepad>/rightShoulder"); // R1
            Ability2 = Button("Ability2", "<Keyboard>/f", "<Gamepad>/leftTrigger");          // L2
            Ultimate = Button("Ultimate", "<Keyboard>/r", "<Gamepad>/buttonWest");           // Cuadrado
            UsePotion = Button("UsePotion", "<Keyboard>/q", "<Gamepad>/leftShoulder");       // L1
            NextPotion = Button("NextPotion", "<Keyboard>/tab", "<Gamepad>/dpad/right");
            PrevPotion = Button("PrevPotion", "<Gamepad>/dpad/left");
            Weapon1 = Button("Weapon1", "<Keyboard>/1");
            Weapon2 = Button("Weapon2", "<Keyboard>/2");
            Weapon3 = Button("Weapon3", "<Keyboard>/3");
            NextWeapon = Button("NextWeapon", "<Gamepad>/dpad/up");
            WeaponScroll = new InputAction("WeaponScroll", InputActionType.PassThrough, "<Mouse>/scroll/y", expectedControlType: "Axis");

            all = new[] { Move, LookMouse, LookStick, Jump, Sprint, Dodge, Attack, Interact, Pause,
                          Ability1, Ability2, Ultimate, UsePotion, NextPotion, PrevPotion,
                          Weapon1, Weapon2, Weapon3, NextWeapon, WeaponScroll };
            foreach (var a in all)
                a.performed += OnAnyPerformed;
        }

        static InputAction Button(string name, params string[] bindings)
        {
            var a = new InputAction(name, InputActionType.Button);
            foreach (var b in bindings) a.AddBinding(b);
            return a;
        }

        void OnAnyPerformed(InputAction.CallbackContext ctx)
        {
            var device = ctx.control?.device;
            if (device is Gamepad) UsingGamepad = true;
            else if (device is Keyboard) UsingGamepad = false;
            else if (device is Mouse && ctx.action != LookMouse) UsingGamepad = false;
            else if (device is Mouse && ctx.valueType == typeof(Vector2) && ctx.ReadValue<Vector2>().sqrMagnitude > 4f) UsingGamepad = false;
        }

        void OnEnable()
        {
            if (all == null) return;
            foreach (var a in all) a.Enable();
        }

        void OnDisable()
        {
            if (all == null) return;
            foreach (var a in all) a.Disable();
        }

        void OnDestroy()
        {
            if (all == null) return;
            foreach (var a in all)
            {
                a.performed -= OnAnyPerformed;
                a.Dispose();
            }
        }
    }
}
