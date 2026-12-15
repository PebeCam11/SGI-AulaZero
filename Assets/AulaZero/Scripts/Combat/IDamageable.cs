using UnityEngine;

namespace AulaZero
{
    /// <summary>Datos de un golpe.</summary>
    public struct DamageInfo
    {
        public float amount;
        public Vector3 point;       // punto de impacto, en el mundo
        public Vector3 direction;   // normalizada

        public DamageInfo(float amount, Vector3 point, Vector3 direction)
        {
            this.amount = amount;
            this.point = point;
            this.direction = direction;
        }
    }

    /// <summary>Todo lo que se puede herir.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(DamageInfo info);
    }
}
