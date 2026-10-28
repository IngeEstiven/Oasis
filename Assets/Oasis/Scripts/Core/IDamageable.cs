using UnityEngine;

namespace Oasis
{
    /// <summary>Cualquier cosa que pueda recibir daño (jugador, jefe...).</summary>
    public interface IDamageable
    {
        void TakeDamage(float amount, Vector3 hitPoint, GameObject source);
    }
}
