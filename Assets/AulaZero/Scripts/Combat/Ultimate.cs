using System.Collections.Generic;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Ataque definitivo: la barra se llena con el tiempo y con cada zombi eliminado. Llena, se cierra el puño con la
    /// palma al cielo, la energía crece encima y al abrir la mano explota: elimina a los zombis de toda el aula, quema la
    /// sala y cierra los portales unos segundos.
    /// </summary>
    public class Ultimate : MonoBehaviour
    {
        const float PalmUpMin = 0.5f;
        const float OpenSeconds = 1f;        // margen para abrir la mano después de girar o soltar el puño
        const float BlastSeconds = 0.7f;
        const int Scorches = 14;

        public PortalManager portals;

        EnergyFx m_Orb, m_Wave, m_Ring;
        Sfx.Loop m_Hum;
        Hand m_Hand;
        float m_Held, m_Armed, m_Blast = -1f;
        Vector3 m_Center;
        float m_Reach;
        bool m_Exploding;

        public static Ultimate Instance { get; private set; }
        /// <summary>De 0 a 1.</summary>
        public float Charge { get; private set; }
        public bool IsReady => Charge >= 1f;
        /// <summary>Con el puño al cielo y la barra llena, o justo después de explotar: abrir la palma no es otro gesto.</summary>
        public static bool UsesPalmUp => Instance != null && (Instance.m_Held > 0f || Instance.m_Armed > 0f || Instance.m_Blast >= 0f);

        void Awake() => Instance = this;

        void Start()
        {
            m_Orb = Powers.CreateFx("Energía del definitivo", EnergyStyle.Orb, transform);
            m_Wave = Powers.CreateFx("Onda", EnergyStyle.Wave, transform);
            m_Ring = Powers.CreateFx("Anillo", EnergyStyle.Ring, transform);
            m_Hum = new Sfx.Loop(Sound.UltimateHold, transform);
        }

        void OnEnable() => Zombie.Killed += OnKilled;
        void OnDisable() => Zombie.Killed -= OnKilled;

        // Las eliminaciones de la propia explosión no cuentan
        void OnKilled(Zombie zombie, DamageInfo info)
        {
            if (!m_Exploding) Add(1f / GameSettings.Instance.ultimateKills);
        }

        public void Add(float amount)
        {
            bool wasReady = IsReady;
            Charge = Mathf.Clamp01(Charge + amount);
            if (IsReady && !wasReady) Sfx.PlayUi(Sound.UltimateReady, 0.8f);
        }

        public void Empty() => Charge = m_Held = m_Armed = 0f;

        void Update()
        {
            if (Player.IsPlaying) Add(Time.deltaTime / GameSettings.Instance.ultimateSeconds);
            UpdateGesture();
            UpdateBlast();
        }

        void UpdateGesture()
        {
            var settings = GameSettings.Instance;
            bool allowed = Powers.Allowed && IsReady;
            var fist = !allowed ? null : IsCharging(Hand.Right) ? Hand.Right : IsCharging(Hand.Left) ? Hand.Left : null;
            if (fist != null)
            {
                if (fist != m_Hand) m_Held = 0f;
                m_Hand = fist;
                m_Held += Time.deltaTime;
                if (m_Held >= settings.ultimateHoldSeconds) m_Armed = OpenSeconds;
            }
            else
            {
                m_Held = 0f;
                m_Armed = allowed ? m_Armed - Time.deltaTime : 0f;
            }

            bool armed = m_Armed > 0f;
            if (armed && m_Hand.Pose == HandPose.Open && m_Hand.Up > 0f) Explode();

            float power = fist != null || armed ? Mathf.Clamp01(m_Held / settings.ultimateHoldSeconds + (armed ? 1f : 0f)) : 0f;
            if (power > 0f)
            {
                float pulse = armed ? 1f + 0.12f * Mathf.Sin(Time.time * 18f) : 1f;
                m_Orb.Transform.position = m_Hand.State.palm + Vector3.up * (0.06f + 0.08f * power);
                m_Orb.Transform.localScale = Vector3.one * ((0.03f + 0.13f * power) * pulse);
            }
            m_Orb.Draw(power);
            m_Hum.Set(m_Orb.Transform.position, power * 0.8f, 0.7f + power * 0.7f);
        }

        static bool IsCharging(Hand hand) => hand.Pose == HandPose.Fist && hand.Up > PalmUpMin;

        /// <summary>Explosión centrada en el jugador.</summary>
        public void Explode()
        {
            var settings = GameSettings.Instance;
            Charge = m_Held = m_Armed = 0f;
            m_Blast = 0f;
            m_Center = Player.FloorPosition;
            // Alcanza a todos, estén donde estén; el dibujo llega a la esquina más lejana
            var room = RoomModel.Room.GetRoomBounds();
            m_Reach = Vector3.Distance(m_Center, room.center) + room.extents.magnitude;
            m_Exploding = true;
            foreach (var zombie in new List<Zombie>(Zombie.Active))
            {
                var way = zombie.transform.position - m_Center;
                if (!zombie.IsAlive) continue;
                float damage = zombie.IsBoss ? zombie.MaxHealth * settings.ultimateBossShare : zombie.Health + 1f;
                Powers.Damage(zombie, damage, zombie.AimPoint(0), (way + Vector3.up * 0.3f).normalized);
            }
            m_Exploding = false;
            portals.Suppress(settings.ultimatePortalSeconds);
            for (int i = 0; i < Scorches; i++)
            {
                var way = Quaternion.Euler(Random.Range(-25f, 35f), i * 360f / Scorches, 0f) * Vector3.forward;
                Blood.Scorch(new Ray(m_Center + Vector3.up, way), Random.Range(0.35f, 0.75f), m_Reach);
            }
            Sfx.Play(Sound.Explosion, m_Center + Vector3.up);
        }

        void UpdateBlast()
        {
            if (m_Blast < 0f) return;
            m_Blast += Time.deltaTime;
            float t = m_Blast / BlastSeconds, radius = m_Reach * (1f - (1f - t) * (1f - t));
            float power = Mathf.Clamp01(1f - t);
            m_Wave.Transform.position = m_Center + Vector3.up;
            m_Wave.Transform.localScale = Vector3.one * (radius * 2f);
            m_Wave.Draw(power);
            m_Ring.Transform.SetPositionAndRotation(m_Center + Vector3.up * 0.04f, Quaternion.Euler(90f, 0f, 0f));
            m_Ring.Transform.localScale = Vector3.one * (radius * 2f);
            m_Ring.Draw(power);
            if (t >= 2f) m_Blast = -1f;   // un margen más, para que la palma abierta no cierre los portales
        }
    }
}
