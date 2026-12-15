using System.Collections.Generic;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Disparo rápido: mano en pistola y bajar el pulgar, con cualquiera de las dos. Con GameSettings.autoFire dispara
    /// solo mientras se apunta.
    /// </summary>
    public class FingerGun : MonoBehaviour
    {
        const float MaxDistance = 15f;

        Material m_LineMaterial;
        Barrel[] m_Barrels;

        void Start()
        {
            m_LineMaterial = new Material(Shader.Find("Sprites/Default"));
            m_Barrels = new[] { new Barrel(transform, m_LineMaterial), new Barrel(transform, m_LineMaterial) };
        }

        void OnDestroy() => Destroy(m_LineMaterial);

        void Update()
        {
            bool allowed = Powers.Allowed;
            m_Barrels[0].Update(Hand.Left, allowed);
            m_Barrels[1].Update(Hand.Right, allowed);
        }

        /// <summary>Disparos hechos y acertados, para la precisión de los resultados.</summary>
        public static int Shots { get; private set; }
        public static int Hits { get; private set; }
        public static void ResetStats() => Shots = Hits = 0;

        /// <summary>
        /// Dispara por el rayo y devuelve dónde acaba. Si no da de lleno a ningún zombi, acierta al más cercano
        /// a la línea de tiro que esté a la vista y dentro del ángulo de ayuda.
        /// </summary>
        public static Vector3 Shoot(Ray ray)
        {
            var settings = GameSettings.Instance;
            bool found = Physics.Raycast(ray, out var hit, MaxDistance);
            var target = found ? hit.collider.GetComponentInParent<Zombie>() : null;
            var end = found ? hit.point : ray.GetPoint(MaxDistance);
            if (target == null) target = Assist(ray, settings.aimAssistDegrees, ref end);
            Shots++;
            if (target != null)
            {
                Hits++;
                Powers.Damage(target, settings.shotDamage, end, (end - ray.origin).normalized);
            }
            else if (found) Blood.Scorch(ray, 0.1f);
            return end;
        }

        static Zombie Assist(Ray ray, float degrees, ref Vector3 end)
        {
            Zombie best = null;
            float bestAngle = degrees;
            foreach (var zombie in Zombie.Active)
            {
                if (!zombie.IsAlive) continue;
                // Del pecho a la cabeza, el punto más cercano a la línea de tiro
                for (int i = 0; i < 3; i++)
                {
                    var point = zombie.AimPoint(i);
                    float angle = Vector3.Angle(ray.direction, point - ray.origin);
                    if (angle >= bestAngle) continue;
                    // A la vista: lo primero que se toca hacia él es él mismo
                    if (!Physics.Raycast(ray.origin, point - ray.origin, out var sight, MaxDistance) ||
                        sight.collider.gameObject != zombie.gameObject) continue;
                    (best, bestAngle, end) = (zombie, angle, sight.point);
                }
            }
            return best;
        }

        /// <summary>Puntería, cadencia y trazo del disparo de una mano.</summary>
        class Barrel
        {
            const float TraceSeconds = 0.12f;
            // Al bajar el pulgar la mano se mueve: se dispara hacia donde apuntaba un momento antes
            const float AimDelay = 0.1f;

            readonly LineRenderer m_Aim, m_Trace;
            readonly Queue<(float time, Ray ray)> m_History = new();
            float m_TraceLeft, m_NextShot;

            public Barrel(Transform parent, Material material)
            {
                m_Aim = Line("Puntería", parent, material, 0.004f);
                m_Aim.endColor = Color.clear;
                m_Trace = Line("Disparo", parent, material, 0.014f);
            }

            static LineRenderer Line(string name, Transform parent, Material material, float width)
            {
                var line = new GameObject(name).AddComponent<LineRenderer>();
                line.transform.SetParent(parent, false);
                line.sharedMaterial = material;
                line.widthMultiplier = width;
                line.enabled = false;
                return line;
            }

            public void Update(Hand hand, bool allowed)
            {
                var settings = GameSettings.Instance;
                bool aiming = allowed && hand.Pose == HandPose.Pistol;
                m_Aim.enabled = aiming;
                if (aiming)
                {
                    var ray = new Ray(hand.State.indexTip, hand.State.indexDirection);
                    m_History.Enqueue((Time.time, ray));
                    while (m_History.Count > 1 && Time.time - m_History.Peek().time > AimDelay) m_History.Dequeue();
                    m_Aim.SetPosition(0, ray.origin);
                    m_Aim.SetPosition(1, ray.GetPoint(3f));
                    m_Aim.startColor = Tint(0.6f);
                    if ((hand.TriggerDown || settings.autoFire) && Time.time >= m_NextShot)
                    {
                        m_NextShot = Time.time + (settings.autoFire ? settings.autoFireInterval : settings.shotInterval);
                        Fire(ray.origin, m_History.Peek().ray);
                    }
                }
                else m_History.Clear();

                m_Trace.enabled = m_TraceLeft > 0f;
                m_Trace.startColor = m_Trace.endColor = Tint(Mathf.Clamp01(m_TraceLeft / TraceSeconds));
                m_TraceLeft -= Time.deltaTime;
            }

            static Color Tint(float alpha)
            {
                var color = Powers.Color;
                color.a = alpha;
                return color;
            }

            void Fire(Vector3 tip, Ray ray)
            {
                m_Trace.SetPosition(0, tip);
                m_Trace.SetPosition(1, Shoot(ray));
                m_TraceLeft = TraceSeconds;
                Sfx.Play(Sound.Shot, tip, 0.5f);
            }
        }
    }
}
