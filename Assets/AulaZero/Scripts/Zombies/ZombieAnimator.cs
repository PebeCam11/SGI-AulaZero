using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Mueve las articulaciones del zombi por código: levantarse, andar, atacar, encajar un golpe y morir.
    /// Cada pivote está en su articulación y el miembro cuelga hacia -Y.
    /// </summary>
    [RequireComponent(typeof(Zombie))]
    public class ZombieAnimator : MonoBehaviour
    {
        const float ArmsForward = -80f;
        const float StrideRate = 7f;   // radianes de zancada por metro recorrido

        [Tooltip("Raíz de los pivotes, en los pies.")]
        public Transform rig;
        public Transform torso, head, jaw;
        public Transform armL, armR, forearmL, forearmR;
        public Transform legL, legR, shinL, shinR;

        Zombie m_Zombie;
        Vector3 m_LastPosition;
        float m_Phase, m_Speed, m_Hit, m_Strike, m_Blend;
        // Cada zombi anda a su manera
        float m_StrideL, m_StrideR, m_HeadTilt, m_ArmOffset;

        /// <summary>De 0,7 a 1,15 según el momento del paso: avanza a tirones.</summary>
        public float Gait => 0.7f + 0.45f * Mathf.Abs(Mathf.Sin(m_Phase));

        void Awake() => m_Zombie = GetComponent<Zombie>();

        public void Hit() => m_Hit = 1f;
        public void Strike() => m_Strike = 1f;

        public void Restart()
        {
            m_Phase = Random.value * Mathf.PI * 2f;
            m_Speed = m_Hit = m_Strike = 0f;
            m_LastPosition = transform.position;
            float limp = Random.Range(0f, 0.55f);
            (m_StrideL, m_StrideR) = Random.value < 0.5f ? (1f - limp, 1f) : (1f, 1f - limp);
            m_HeadTilt = Random.Range(-14f, 14f);
            m_ArmOffset = Random.Range(-14f, 14f);
            Pose(1f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            m_Hit = Mathf.MoveTowards(m_Hit, 0f, dt * 5f);
            m_Strike = Mathf.MoveTowards(m_Strike, 0f, dt * 2.5f);

            // El paso sigue lo que avanza de verdad, para que los pies no patinen
            var moved = transform.position - m_LastPosition;
            m_LastPosition = transform.position;
            moved.y = 0f;
            m_Speed = Mathf.Lerp(m_Speed, Mathf.Min(moved.magnitude / dt, 4f), 1f - Mathf.Exp(-10f * dt));
            m_Phase += dt * (m_Zombie.State == ZombieState.Attacking ? 5f : Mathf.Max(0.8f, m_Speed * StrideRate));

            float rate = m_Zombie.State == ZombieState.Dying ? 30f : 14f;
            Pose(m_Zombie.State == ZombieState.Rising ? 1f : 1f - Mathf.Exp(-rate * dt));
        }

        void Pose(float blend)
        {
            m_Blend = blend;
            switch (m_Zombie.State)
            {
                case ZombieState.Rising: Rise(m_Zombie.Progress); break;
                case ZombieState.Emerging:
                case ZombieState.Walking: Walk(); break;
                case ZombieState.Attacking: Attack(); break;
                case ZombieState.Dying: Die(m_Zombie.Progress); break;
            }
        }

        void Rise(float t)
        {
            float e = 1f - (1f - t) * (1f - t);
            Root(new Vector3(1f, Mathf.Lerp(0.05f, 1f, e), 1f), Quaternion.identity, Vector3.zero);
            Bend(torso, Mathf.Lerp(70f, 8f, e));
            Bend(head, Mathf.Lerp(-30f, 0f, e), m_HeadTilt * e);
            Arms(Mathf.Lerp(-10f, ArmsForward, e), 0f, Mathf.Lerp(-70f, -18f, e), 0f);
            float knees = Mathf.Lerp(80f, 8f, e);
            Legs(0f, 0f, knees, knees);
            Bend(jaw, 24f);
        }

        void Walk()
        {
            float s = Mathf.Sin(m_Phase), c = Mathf.Cos(m_Phase), slow = Mathf.Sin(m_Phase * 0.5f);
            float move = Mathf.Clamp01(m_Speed / 0.25f);
            float limp = 2f - m_StrideL - m_StrideR;
            Root(Vector3.one, Quaternion.Euler(0f, 0f, s * (3f + limp * 10f) * move), Vector3.up * (Mathf.Abs(s) * 0.025f * move));
            Bend(torso, 8f - m_Hit * 22f, s * 4f * move);
            Bend(head, 4f - m_Hit * 25f, m_HeadTilt + slow * 10f);
            Arms(ArmsForward, m_ArmOffset + slow * 8f, -18f, slow * 8f);
            // La rodilla se dobla mientras la pierna va hacia delante
            Legs(s * 30f * move * m_StrideL, -s * 30f * move * m_StrideR,
                 8f + 45f * Mathf.Max(0f, -c) * move, 8f + 45f * Mathf.Max(0f, c) * move);
            Bend(jaw, 14f + 4f * slow);
        }

        // Brazos por delante; en cada golpe bajan de arriba abajo
        void Attack()
        {
            float s = Mathf.Sin(m_Phase), blow = Mathf.Sin(m_Strike * Mathf.PI);
            Root(Vector3.one, Quaternion.identity, Vector3.zero);
            Bend(torso, 14f - m_Hit * 22f + blow * 22f);
            Bend(head, 8f - m_Hit * 25f, m_HeadTilt);
            Arms(ArmsForward - Mathf.Lerp(-30f, 60f, m_Strike) * Mathf.Min(1f, blow * 2f), s * 18f * (1f - blow), -12f, s * 14f);
            Legs(6f, -6f, 14f, 14f);
            Bend(jaw, 22f + 12f * Mathf.Abs(s));
        }

        // Cae hacia atrás, se queda en el suelo y se encoge al final
        void Die(float t)
        {
            float fall = Mathf.Clamp01(t / 0.22f), e = fall * fall;
            float shrink = Mathf.InverseLerp(0.75f, 1f, t);
            Root(Vector3.one * (1f - shrink * shrink), Quaternion.Euler(-88f * e, 0f, 0f), Vector3.up * (0.12f * e));
            Bend(torso, 0f);
            Bend(head, 20f * e, m_HeadTilt);
            Arms(Mathf.Lerp(ArmsForward, -140f, e), 10f, -5f, 0f);
            Legs(12f * e, -8f * e, 30f * e, 12f * e);
            Bend(jaw, 38f * e);
        }

        // ---------------------------------------------------------------- ayudas

        void Arms(float shoulder, float shoulderSplit, float elbow, float elbowSplit)
        {
            Bend(armL, shoulder + shoulderSplit, 6f);
            Bend(armR, shoulder - shoulderSplit, -6f);
            Bend(forearmL, elbow + elbowSplit);
            Bend(forearmR, elbow - elbowSplit);
        }

        void Legs(float hipL, float hipR, float kneeL, float kneeR)
        {
            Bend(legL, hipL);
            Bend(legR, hipR);
            Bend(shinL, kneeL);
            Bend(shinR, kneeR);
        }

        void Bend(Transform joint, float x, float z = 0f) =>
            joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(x, 0f, z), m_Blend);

        void Root(Vector3 scale, Quaternion rotation, Vector3 position)
        {
            rig.localScale = Vector3.Lerp(rig.localScale, scale, m_Blend);
            rig.localRotation = Quaternion.Slerp(rig.localRotation, rotation, m_Blend);
            rig.localPosition = Vector3.Lerp(rig.localPosition, position, m_Blend);
        }
    }
}
