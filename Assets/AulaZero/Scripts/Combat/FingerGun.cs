using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Disparo rápido: mano en pistola y golpe hacia arriba, con cualquiera de las dos. Con GameSettings.autoFire dispara
    /// solo mientras se apunta.
    /// </summary>
    public class FingerGun : MonoBehaviour
    {
        const float MaxDistance = 15f;
        const float ClosestRange = 0.9f;      // más cerca de esto, toda la ayuda
        const float ForearmLength = 0.35f;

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

        /// <summary>Dispara por el rayo y devuelve dónde acaba.</summary>
        public static Vector3 Shoot(Ray ray)
        {
            var target = FindTarget(ray, out var end, out bool found);
            Shots++;
            if (target != null)
            {
                Hits++;
                var way = end - ray.origin;
                Powers.Damage(target, GameSettings.Instance.shotDamage, end, way.sqrMagnitude > 0.0001f ? way.normalized : ray.direction);
            }
            else if (found) Blood.Scorch(ray, 0.1f);
            return end;
        }

        /// <summary>
        /// A quién daría un disparo. Primero, el que tiene la mano dentro; después, el que está en la línea de tiro; si
        /// no, el más cercano a ella que esté a la vista y dentro del ángulo de ayuda, mayor cuanto más cerca está.
        /// </summary>
        /// <param name="end">Dónde acaba el disparo.</param>
        /// <param name="surface">Acaba en algo, sea o no un zombi.</param>
        public static Zombie FindTarget(Ray ray, out Vector3 end, out bool surface)
        {
            surface = true;
            end = ray.origin;
            // Un rayo que empieza dentro de un cuerpo no lo toca
            foreach (var zombie in Zombie.Active) if (zombie.IsAlive && zombie.Contains(ray.origin)) return zombie;
            surface = Physics.Raycast(ray, out var hit, MaxDistance);
            end = surface ? hit.point : ray.GetPoint(MaxDistance);
            var target = surface ? hit.collider.GetComponentInParent<Zombie>() : null;
            return target != null ? target : Assist(ray, ref end);
        }

        static Zombie Assist(Ray ray, ref Vector3 end)
        {
            var settings = GameSettings.Instance;
            if (settings.aimAssistDegrees <= 0f) return null;   // quitada desde el menú
            Zombie best = null;
            float bestShare = 1f;
            var eyes = Camera.main.transform.position;
            foreach (var zombie in Zombie.Active)
            {
                if (!zombie.IsAlive) continue;
                float near = Mathf.InverseLerp(settings.closeRange, ClosestRange, zombie.Away);
                float degrees = Mathf.Lerp(settings.aimAssistDegrees, Mathf.Max(settings.aimAssistDegrees, settings.closeAssistDegrees), near);
                // De cerca se mide desde el codo: la punta del dedo puede estar ya a su lado
                var from = ray.origin - ray.direction * (ForearmLength * near);
                // Del pecho a la cabeza, el punto más cercano a la línea de tiro
                for (int i = 0; i < 3; i++)
                {
                    var point = zombie.AimPoint(i);
                    float share = Vector3.Angle(ray.direction, point - from) / degrees;
                    if (share >= bestShare) continue;
                    // A la vista desde el dedo o, de cerca, desde los ojos: la mano puede quedar detrás de algo
                    if (!Sees(ray.origin, point, zombie, out var touch) && (near <= 0f || !Sees(eyes, point, zombie, out touch))) continue;
                    (best, bestShare, end) = (zombie, share, touch);
                }
            }
            return best;
        }

        /// <summary>Lo primero que se toca hacia el punto es el propio zombi.</summary>
        static bool Sees(Vector3 from, Vector3 point, Zombie zombie, out Vector3 touch)
        {
            bool seen = Physics.Raycast(from, point - from, out var hit, MaxDistance) && hit.collider.gameObject == zombie.gameObject;
            touch = hit.point;
            return seen;
        }

        /// <summary>Puntería, cadencia y trazo del disparo de una mano.</summary>
        class Barrel
        {
            const float TraceSeconds = 0.12f;

            readonly LineRenderer m_Aim, m_Trace;
            float m_TraceLeft, m_NextShot;

            public Barrel(Transform parent, Material material)
            {
                m_Aim = Line("Puntería", parent, material, 0.004f);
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
                    m_Aim.SetPosition(0, ray.origin);
                    // Si el disparo va a dar, la línea llega hasta el zombi y se ve más
                    bool locked = FindTarget(ray, out var end, out _) != null;
                    m_Aim.SetPosition(1, locked ? end : ray.GetPoint(3f));
                    m_Aim.startColor = Tint(locked ? 1f : 0.6f);
                    m_Aim.endColor = Tint(locked ? 0.9f : 0f);
                    m_Aim.widthMultiplier = locked ? 0.008f : 0.004f;
                    if ((hand.TriggerDown || settings.autoFire) && Time.time >= m_NextShot)
                    {
                        m_NextShot = Time.time + (settings.autoFire ? settings.autoFireInterval : settings.shotInterval);
                        // El golpe levanta el dedo: se dispara hacia donde apuntaba antes de darlo
                        Fire(ray.origin, hand.TriggerDown ? hand.ShotRay : ray);
                    }
                }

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
