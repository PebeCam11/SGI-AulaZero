using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Mueve las articulaciones del zombi por código: levantarse, andar, reptar, trepar, saltar, agacharse, atacar,
    /// encajar un golpe y morir. Cada pivote está en su articulación y el miembro cuelga hacia -Y.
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

        bool Crawls => m_Zombie.Type == ZombieType.Crawler;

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
            if (!m_Zombie.IsOnSide) moved.y = 0f;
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
                case ZombieState.Rising when !Crawls: Rise(m_Zombie.Progress); break;
                case ZombieState.Dying when !Crawls: Die(m_Zombie.Progress); break;
                case ZombieState.Rising or ZombieState.Emerging or ZombieState.Walking or ZombieState.Attacking
                    or ZombieState.Hiding or ZombieState.Dying when Crawls: Crawl(); break;
                case ZombieState.Climbing when m_Zombie.IsOnSide: Climb(); break;
                case ZombieState.Emerging or ZombieState.Walking or ZombieState.Climbing: Walk(); break;
                case ZombieState.Jumping: Jump(); break;
                case ZombieState.Hiding: Crouch(1f); break;
                case ZombieState.Attacking: Attack(); break;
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

        // Tumbado boca abajo: tira del cuerpo con los brazos, por turnos, y arrastra las piernas
        void Crawl()
        {
            float s = Mathf.Sin(m_Phase * 0.8f), move = Mathf.Clamp01(m_Speed / 0.15f);
            float blow = Mathf.Sin(m_Strike * Mathf.PI), dead = m_Zombie.State == ZombieState.Dying ? Mathf.Clamp01(m_Zombie.Progress * 5f) : 0f;
            float shrink = dead > 0f ? Mathf.InverseLerp(0.75f, 1f, m_Zombie.Progress) : 0f;
            Root(Vector3.one * (1f - shrink * shrink), Quaternion.Euler(84f + 5f * dead, s * 6f * move, 0f),
                 new Vector3(0f, 0.16f - 0.06f * dead, -0.7f));
            Bend(torso, -10f + 10f * dead - blow * 25f, s * 8f * move);
            Bend(head, -55f + 60f * dead - m_Hit * 20f, m_HeadTilt);
            Arms(-135f - blow * 25f, s * 35f * (1f - dead), -20f, s * 20f);
            Legs(s * 12f * move, -s * 12f * move, 14f + 14f * s * move, 14f - 14f * s * move);
            Bend(jaw, 22f + 8f * s);
        }

        // Pegado al lado del mueble, con los brazos arriba alternando
        void Climb()
        {
            float s = Mathf.Sin(m_Phase * 1.3f);
            Root(Vector3.one, Quaternion.identity, Vector3.zero);
            Bend(torso, 12f - m_Hit * 20f, s * 6f);
            Bend(head, -25f, m_HeadTilt);
            Arms(-145f, s * 25f, -35f, s * 25f);
            Legs(-35f - s * 35f, -35f + s * 35f, 65f + s * 25f, 65f - s * 25f);
            Bend(jaw, 18f);
        }

        void Jump()
        {
            if (!m_Zombie.IsAirborne)
            {
                Crouch(0.75f);
                return;
            }
            Root(Vector3.one, Quaternion.Euler(14f, 0f, 0f), Vector3.zero);
            Bend(torso, 18f);
            Bend(head, -18f, m_HeadTilt);
            Arms(-150f, 12f, -10f, 0f);
            Legs(-75f, -50f, 95f, 80f);
            Bend(jaw, 34f);
        }

        void Crouch(float amount)
        {
            float breath = Mathf.Sin(Time.time * 2.5f) * 2f;
            // Al doblar las piernas la cadera baja
            Root(Vector3.one, Quaternion.identity, Vector3.down * (0.42f * amount));
            Bend(torso, 40f * amount + breath);
            Bend(head, -22f * amount, m_HeadTilt);
            Arms(-45f, m_ArmOffset, -50f, 0f);
            Legs(-95f * amount, -80f * amount, 130f * amount, 125f * amount);
            Bend(jaw, 12f + breath);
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
