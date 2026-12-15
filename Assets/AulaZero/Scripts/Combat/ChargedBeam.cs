using System.Collections.Generic;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Rayo cargado: se juntan las dos manos abiertas con las palmas hacia delante, crece una esfera entre ellas y, al
    /// empujar, sale un rayo que atraviesa a todos los zombis hasta la primera superficie real. Separar las manos lo cancela.
    /// </summary>
    public class ChargedBeam : MonoBehaviour
    {
        const float MaxDistance = 15f, TraceSeconds = 0.4f;
        const float PalmsForward = 0.25f;       // coseno mínimo entre las palmas y la mirada
        const float LostSeconds = 0.3f;         // con las manos juntas las gafas las pierden a ratos
        const float SettleSeconds = 0.2f;       // al juntarlas también se mueven: aún no cuenta como empujón
        const float AimDegrees = 10f;

        EnergyFx m_Orb;
        LineRenderer m_Core, m_Halo, m_Aim;
        Material m_LineMaterial;
        Sfx.Loop m_Hum;
        float m_Lost, m_Held, m_Trace;
        Vector3 m_Center, m_Direction;

        /// <summary>De 0 a 1.</summary>
        public float Charge { get; private set; }
        /// <summary>Zombis alcanzados por el último rayo.</summary>
        public int LastHits { get; private set; }
        public static bool IsCharging { get; private set; }

        void Start()
        {
            m_LineMaterial = new Material(Shader.Find("Sprites/Default"));
            m_Orb = Powers.CreateFx("Esfera del rayo", EnergyStyle.Orb, transform);
            m_Halo = Line("Halo", 0.22f);
            m_Core = Line("Núcleo", 0.07f);
            m_Aim = Line("Puntería del rayo", 0.008f);
            m_Hum = new Sfx.Loop(Sound.BeamCharge, transform);
        }

        void OnDestroy() => Destroy(m_LineMaterial);

        LineRenderer Line(string name, float width)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = m_LineMaterial;
            line.widthMultiplier = width;
            line.numCapVertices = 6;
            line.enabled = false;
            return line;
        }

        void Update()
        {
            UpdateCharge();
            IsCharging = Charge > 0f;
            m_Orb.Transform.position = m_Center;
            m_Orb.Transform.localScale = Vector3.one * (0.03f + 0.15f * Charge);
            m_Orb.Draw(Charge > 0f ? 0.4f + 0.6f * Charge : 0f);
            m_Hum.Set(m_Center, Charge > 0f ? 0.25f + 0.5f * Charge : 0f, 0.7f + 0.9f * Charge);

            m_Aim.enabled = Charge >= GameSettings.Instance.beamMinCharge;
            if (m_Aim.enabled)
            {
                m_Aim.SetPosition(0, m_Center);
                m_Aim.SetPosition(1, m_Center + m_Direction * 4f);
                m_Aim.startColor = Powers.Color;
                m_Aim.endColor = Color.clear;
            }

            m_Trace -= Time.deltaTime;
            m_Core.enabled = m_Halo.enabled = m_Trace > 0f;
            if (m_Trace <= 0f) return;
            float fade = m_Trace / TraceSeconds;
            var color = Powers.Color;
            m_Core.startColor = m_Core.endColor = new Color(1f, 1f, 1f, fade);
            m_Halo.startColor = m_Halo.endColor = new Color(color.r, color.g, color.b, fade * 0.6f);
            m_Core.widthMultiplier = 0.07f * fade;
            m_Halo.widthMultiplier = 0.22f * (0.5f + 0.5f * fade);
        }

        void UpdateCharge()
        {
            var settings = GameSettings.Instance;
            var (left, right) = (Hand.Left, Hand.Right);
            var head = Camera.main.transform;
            if (!Powers.Allowed)
            {
                Charge = m_Held = 0f;
                return;
            }
            bool tracked = left.State.tracked && right.State.tracked;
            if (tracked)
            {
                float apart = Vector3.Distance(left.State.palm, right.State.palm);
                if (Charge > 0f && apart > settings.beamCancelDistance)
                {
                    Charge = m_Held = 0f;
                    return;
                }
                var palms = (left.State.palmNormal + right.State.palmNormal).normalized;
                bool ready = apart < (Charge > 0f ? settings.beamCancelDistance : settings.beamHandsDistance) &&
                             IsFlat(left) && IsFlat(right) && Vector3.Dot(palms, head.forward) > PalmsForward;
                if (ready)
                {
                    m_Lost = 0f;
                    m_Held += Time.deltaTime;
                    m_Center = (left.State.palm + right.State.palm) * 0.5f + palms * 0.08f;
                    m_Direction = Assist(new Ray(m_Center, (palms + head.forward * 2f).normalized));
                    if (m_Held > 0.1f) Charge = Mathf.Min(1f, Charge + Time.deltaTime / settings.beamChargeSeconds);

                    float push = Mathf.Min(Vector3.Dot(left.Velocity, m_Direction), Vector3.Dot(right.Velocity, m_Direction));
                    if (m_Held > SettleSeconds && Charge >= settings.beamMinCharge && push > settings.beamPushSpeed) Fire();
                    return;
                }
            }
            m_Lost += Time.deltaTime;
            if (m_Lost > LostSeconds) Charge = m_Held = 0f;
        }

        static bool IsFlat(Hand hand) => hand.Pose is HandPose.Open or HandPose.Relaxed;

        /// <summary>Cerca de donde se apunta, la dirección que atraviesa a más zombis; si empatan, la más centrada.</summary>
        static Vector3 Assist(Ray aim)
        {
            var best = aim.direction;
            float bestScore = 0f;
            foreach (var zombie in Zombie.Active)
            {
                if (!zombie.IsAlive) continue;
                for (int i = 0; i < 3; i++)
                {
                    var way = (zombie.AimPoint(i) - aim.origin).normalized;
                    float angle = Vector3.Angle(aim.direction, way);
                    if (angle > AimDegrees) continue;
                    float score = 1f - angle / AimDegrees;
                    foreach (var other in Zombie.Active)
                        if (other.IsAlive && TryHit(other, new Ray(aim.origin, way), MaxDistance, out _)) score += 1f;
                    if (score > bestScore) (best, bestScore) = (way, score);
                }
            }
            return best;
        }

        static bool TryHit(Zombie zombie, Ray ray, float reach, out Vector3 point)
        {
            point = default;
            for (int i = 0; i < 3; i++)
            {
                point = zombie.AimPoint(i);
                float along = Mathf.Clamp(Vector3.Dot(point - ray.origin, ray.direction), 0f, reach);
                if (Vector3.Distance(ray.GetPoint(along), point) <= GameSettings.Instance.beamRadius + 0.2f) return true;
            }
            return false;
        }

        void Fire()
        {
            float charge = Charge;
            Charge = m_Held = 0f;
            Fire(new Ray(m_Center, m_Direction), charge);
        }

        /// <summary>Lanza el rayo con una carga de 0 a 1.</summary>
        public void Fire(Ray ray, float charge)
        {
            var settings = GameSettings.Instance;
            float reach = RoomHit.TryCast(ray, MaxDistance, out var wall) ? wall.distance : MaxDistance;
            float damage = Mathf.Lerp(settings.beamMinDamage, settings.beamMaxDamage, charge);
            LastHits = 0;
            // Se miden las distancias al rayo: un SphereCast no detecta lo que ya toca al empezar
            foreach (var zombie in new List<Zombie>(Zombie.Active))
            {
                if (!zombie.IsAlive || !TryHit(zombie, ray, reach, out var point)) continue;
                LastHits++;
                Powers.Damage(zombie, damage, point, ray.direction);
            }
            var end = ray.GetPoint(reach);
            foreach (var line in new[] { m_Core, m_Halo })
            {
                line.SetPosition(0, ray.origin);
                line.SetPosition(1, end);
            }
            m_Trace = TraceSeconds;
            if (reach < MaxDistance) Blood.Scorch(ray, 0.35f + 0.3f * charge);
            Sfx.Play(Sound.Beam, ray.origin, 0.6f + 0.4f * charge);
        }
    }
}
