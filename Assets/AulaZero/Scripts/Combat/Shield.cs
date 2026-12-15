using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Escudo: con el puño izquierdo levantado delante (no la palma), bloquea los golpes que llegan de ese lado. La mano
    /// derecha sigue libre para disparar. Se gasta mientras está puesto y se recarga al bajarlo.
    /// </summary>
    public class Shield : MonoBehaviour
    {
        const float LowestFist = 0.5f;      // el puño, como mucho así de lejos por debajo de los ojos (m)
        const float NearestFist = 0.12f;    // y al menos así de adelantado
        const float PalmUpLimit = 0.45f;    // con la palma al cielo es el ataque definitivo
        const float ReadyEnergy = 0.25f;    // al agotarse hay que recuperar esto para volver a usarlo

        EnergyFx m_View;
        float m_Open, m_Hit;
        bool m_Exhausted;

        public static Shield Instance { get; private set; }
        public bool IsUp { get; private set; }
        /// <summary>De 0 a 1.</summary>
        public float Energy { get; private set; } = 1f;
        public int Blocked { get; private set; }
        Vector3 Facing { get; set; } = Vector3.forward;

        void Awake() => Instance = this;
        void Start() => m_View = Powers.CreateFx("Escudo", EnergyStyle.Shield, transform);

        public void Refill()
        {
            Energy = 1f;
            m_Exhausted = false;
        }

        void Update()
        {
            var settings = GameSettings.Instance;
            bool wasUp = IsUp;
            IsUp = Powers.Allowed && !m_Exhausted && IsRaised(Hand.Left);
            if (IsUp)
            {
                Energy -= Time.deltaTime / settings.shieldSeconds;
                if (Energy <= 0f) (Energy, m_Exhausted, IsUp) = (0f, true, false);
            }
            else
            {
                Energy = Mathf.Min(1f, Energy + Time.deltaTime / settings.shieldRechargeSeconds);
                if (Energy >= ReadyEnergy) m_Exhausted = false;
            }
            if (IsUp && !wasUp) Sfx.Play(Sound.ShieldUp, Hand.Left.State.palm, 0.8f);

            m_Hit = Mathf.MoveTowards(m_Hit, 0f, Time.deltaTime * 4f);
            m_Open = Mathf.MoveTowards(m_Open, IsUp ? 1f : 0f, Time.deltaTime * 7f);
            if (m_Open > 0f) Place();
            // Parpadea cuando está a punto de agotarse
            bool blink = IsUp && Energy < 0.25f && Mathf.Repeat(Time.time * 6f, 1f) < 0.4f;
            m_View.Draw(blink ? 0.25f : m_Open, m_Hit);
        }

        static bool IsRaised(Hand fist)
        {
            if (fist.Pose != HandPose.Fist || fist.Up > PalmUpLimit) return false;
            var head = Camera.main.transform;
            var offset = fist.State.palm - head.position;
            return offset.y > -LowestFist && Vector3.Dot(Flat(offset), Flat(head.forward).normalized) > NearestFist;
        }

        void Place()
        {
            var head = Camera.main.transform.position;
            if (IsUp)
            {
                // Entre la dirección del puño y la de la mirada: el puño izquierdo queda algo a un lado
                var goal = (Flat(Hand.Left.State.palm - head).normalized + Flat(Camera.main.transform.forward).normalized).normalized;
                if (goal != Vector3.zero) Facing = Vector3.Slerp(Facing, goal, m_Open < 0.2f ? 1f : 1f - Mathf.Exp(-12f * Time.deltaTime));
            }
            // La malla es un trozo de esfera de 1 m: centrada detrás, queda curvada delante del jugador
            const float radius = 0.75f;
            m_View.Transform.SetPositionAndRotation(head + Vector3.down * 0.25f - Facing * 0.05f, Quaternion.LookRotation(Facing));
            m_View.Transform.localScale = new Vector3(radius * m_Open, radius, radius);
        }

        /// <summary>Para el golpe si viene del lado protegido.</summary>
        public bool TryBlock(Vector3 direction)
        {
            if (!IsUp || Vector3.Angle(Facing, -Flat(direction)) > GameSettings.Instance.shieldDegrees) return false;
            m_Hit = 1f;
            Blocked++;
            Sfx.Play(Sound.ShieldBlock, Camera.main.transform.position + Facing * 0.6f);
            return true;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
