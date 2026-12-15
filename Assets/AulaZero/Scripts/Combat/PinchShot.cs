using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace AulaZero
{
    /// <summary>
    /// Disparo provisional para probar los zombis, hasta tener la mano en pistola: juntar índice y pulgar
    /// con cualquier mano. En el editor sin gafas, botón izquierdo del ratón.
    /// </summary>
    public class PinchShot : MonoBehaviour
    {
        const float MaxDistance = 15f;

        public OVRHand left;
        public OVRHand right;
        [Tooltip("trackingSpace del OVRCameraRig: en él viene la pose de apuntado.")]
        public Transform trackingSpace;

        static readonly RaycastHit[] s_Hits = new RaycastHit[32];

        Material m_LineMaterial;
        HandGun m_Left, m_Right;

        void Start()
        {
            m_LineMaterial = new Material(Shader.Find("Sprites/Default"));
            m_Left = new HandGun(transform, m_LineMaterial);
            m_Right = new HandGun(transform, m_LineMaterial);
        }

        void OnDestroy() => Destroy(m_LineMaterial);

        void Update()
        {
            if (!RoomModel.IsReady) return;
            if (XRSettings.isDeviceActive)
            {
                UpdateHand(m_Left, left);
                UpdateHand(m_Right, right);
                return;
            }
            var mouse = Mouse.current;
            // El trazo sale un poco por debajo de los ojos para que se vea
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                m_Right.Fire(Camera.main.ScreenPointToRay(mouse.position.ReadValue()), Vector3.down * 0.15f);
            m_Right.Draw(false, default);
        }

        void UpdateHand(HandGun gun, OVRHand hand)
        {
            // El gesto del sistema (palma hacia la cara) también es una pinza: no cuenta
            bool aiming = hand.IsTracked && hand.IsPointerPoseValid && !hand.IsSystemGestureInProgress;
            var pose = hand.PointerPose;
            var ray = new Ray(trackingSpace.TransformPoint(pose.localPosition),
                              trackingSpace.TransformDirection(pose.localRotation * Vector3.forward));
            if (gun.Pinched(aiming ? hand.GetFingerPinchStrength(OVRHand.HandFinger.Index) : 0f)) gun.Fire(ray, Vector3.zero);
            gun.Draw(aiming, ray);
        }

        /// <summary>
        /// Dispara por el rayo y devuelve dónde acaba. Si no da de lleno a nadie pero pasa cerca de alguien
        /// que está a la vista, le acierta.
        /// </summary>
        public static Vector3 Shoot(Ray ray)
        {
            var settings = GameSettings.Instance;
            bool found = Physics.Raycast(ray, out var hit, MaxDistance);
            var target = found ? hit.collider.GetComponentInParent<IDamageable>() : null;
            var end = found ? hit.point : ray.GetPoint(MaxDistance);

            if (target == null)
            {
                float nearest = float.PositiveInfinity;
                int count = Physics.SphereCastNonAlloc(ray, settings.aimAssistRadius, s_Hits, MaxDistance);
                for (int i = 0; i < count; i++)
                {
                    var near = s_Hits[i];
                    var other = near.collider.GetComponentInParent<IDamageable>();
                    if (other == null || near.distance >= nearest) continue;
                    // A la vista: lo primero que se toca hacia él es él mismo
                    if (!Physics.Raycast(ray.origin, near.collider.bounds.center - ray.origin, out var sight, MaxDistance) ||
                        sight.collider != near.collider) continue;
                    (target, end, nearest) = (other, near.collider.ClosestPoint(near.point), near.distance);
                }
            }
            target?.TakeDamage(new DamageInfo(settings.shotDamage, end, ray.direction));
            return end;
        }

        /// <summary>Pinza, línea de puntería y trazo del disparo de una mano.</summary>
        class HandGun
        {
            const float TraceSeconds = 0.12f;

            readonly LineRenderer m_Aim, m_Trace;
            bool m_Pinching;
            float m_TraceLeft;

            public HandGun(Transform parent, Material material)
            {
                m_Aim = Line("Puntería", parent, material, 0.003f);
                m_Aim.startColor = new Color(1f, 1f, 1f, 0.3f);
                m_Aim.endColor = Color.clear;
                m_Trace = Line("Disparo", parent, material, 0.012f);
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

            public bool Pinched(float strength)
            {
                // Dos umbrales, para que la pinza no parpadee en el límite
                var settings = GameSettings.Instance;
                bool was = m_Pinching;
                m_Pinching = strength >= (was ? settings.pinchRelease : settings.pinchActivate);
                return m_Pinching && !was;
            }

            public void Fire(Ray ray, Vector3 traceOffset)
            {
                m_Trace.SetPosition(0, ray.origin + traceOffset);
                m_Trace.SetPosition(1, Shoot(ray));
                m_TraceLeft = TraceSeconds;
            }

            public void Draw(bool aiming, Ray ray)
            {
                m_Aim.enabled = aiming;
                if (aiming)
                {
                    m_Aim.SetPosition(0, ray.origin);
                    m_Aim.SetPosition(1, ray.GetPoint(3f));
                }
                m_Trace.enabled = m_TraceLeft > 0f;
                m_Trace.startColor = m_Trace.endColor = new Color(0.4f, 0.9f, 1f, Mathf.Clamp01(m_TraceLeft / TraceSeconds));
                m_TraceLeft -= Time.deltaTime;
            }
        }
    }
}
