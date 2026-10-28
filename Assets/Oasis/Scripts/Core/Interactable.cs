using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Base para todo lo que se puede usar con E (teclado) o Triángulo (mando):
    /// la llave, la puerta de la biblioteca, los libros del reto...
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        [Tooltip("Si es mayor que 0, se puede usar estando cerca aunque no lo apuntes exactamente.")]
        public float proximityRadius = 0f;

        /// <summary>Texto del botón (sin la tecla), por ejemplo "Recoger llave".</summary>
        public abstract string Prompt { get; }

        public virtual bool CanInteract => isActiveAndEnabled;

        public abstract void Interact(PlayerInteractor who);

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);
    }
}
