using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace SalaMesh
{
    /// <summary>
    /// Comprobación sencilla de la sala y de las manos, sin mandos: apuntar ilumina la malla y dice qué superficie es;
    /// juntar índice y pulgar lanza una pelota que rebota en ella; juntar corazón y pulgar muestra u oculta la malla entera.
    /// Junto a cada mano se ve lo que se detecta de ella.
    /// </summary>
    [RequireComponent(typeof(RoomMeshLoader))]
    public class RoomInteraction : MonoBehaviour
    {
        const float MaxDistance = 12f;
        const float LabelTolerance = 0.4f;   // separación admitida entre la malla y el plano o caja que la etiqueta
        const int IgnoreRaycastLayer = 2;
        const float PinchActivate = 0.9f;
        const float PinchRelease = 0.6f;
        const float NoHandsSeconds = 4f;

        public OVRHand left;
        public OVRHand right;

        [Tooltip("Radio (m) de malla que se ilumina alrededor del punto señalado.")]
        public float revealRadius = 0.6f;
        public float ballSpeed = 5f;
        public float ballDiameter = 0.1f;
        public int maxBalls = 20;

        static readonly int s_Pointer = Shader.PropertyToID("_SalaPointer");
        static readonly int s_ShowAll = Shader.PropertyToID("_SalaShowAll");
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");

        static readonly Dictionary<MRUKAnchor.SceneLabels, string> s_Names = new()
        {
            { MRUKAnchor.SceneLabels.FLOOR, "Suelo" },
            { MRUKAnchor.SceneLabels.CEILING, "Techo" },
            { MRUKAnchor.SceneLabels.WALL_FACE, "Pared" },
            { MRUKAnchor.SceneLabels.INNER_WALL_FACE, "Pared interior" },
            { MRUKAnchor.SceneLabels.TABLE, "Mesa" },
            { MRUKAnchor.SceneLabels.COUCH, "Sofá" },
            { MRUKAnchor.SceneLabels.DOOR_FRAME, "Puerta" },
            { MRUKAnchor.SceneLabels.WINDOW_FRAME, "Ventana" },
            { MRUKAnchor.SceneLabels.STORAGE, "Mueble" },
            { MRUKAnchor.SceneLabels.BED, "Cama" },
            { MRUKAnchor.SceneLabels.SCREEN, "Pantalla" },
            { MRUKAnchor.SceneLabels.LAMP, "Lámpara" },
            { MRUKAnchor.SceneLabels.PLANT, "Planta" },
            { MRUKAnchor.SceneLabels.WALL_ART, "Cuadro" },
        };

        readonly Queue<GameObject> m_Balls = new();
        RoomMeshLoader m_Loader;
        OVRCameraRig m_Rig;
        readonly HandView m_Left = new(), m_Right = new();
        bool m_UseLeft;
        float m_Unseen;
        TextMesh m_Warning;
        LineRenderer m_Ray;
        Transform m_Dot;
        TextMesh m_Label;
        Material m_LineMaterial;
        PhysicsMaterial m_Bouncy;
        bool m_ShowAll;

        void Start()
        {
            m_Loader = GetComponent<RoomMeshLoader>();
            m_Rig = FindAnyObjectByType<OVRCameraRig>();
            m_LineMaterial = new Material(Shader.Find("Sprites/Default"));
            m_Bouncy = new PhysicsMaterial("Pelota")
            {
                bounciness = 0.75f,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };

            m_Ray = new GameObject("Rayo").AddComponent<LineRenderer>();
            m_Ray.sharedMaterial = m_LineMaterial;
            m_Ray.widthMultiplier = 0.004f;
            m_Ray.startColor = new Color(1f, 1f, 1f, 0.7f);
            m_Ray.endColor = new Color(1f, 1f, 1f, 0.1f);

            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Punto";
            Destroy(dot.GetComponent<Collider>());
            dot.GetComponent<Renderer>().sharedMaterial = m_LineMaterial;
            m_Dot = dot.transform;
            m_Dot.localScale = Vector3.one * 0.02f;

            m_Label = RoomMeshLoader.NewText("Etiqueta", 0.006f);
            m_Warning = RoomMeshLoader.NewText("Aviso de manos", 0.008f);
            m_Warning.color = Color.yellow;
            m_Warning.text = "No veo tus manos.\n1) Deja los mandos en la mesa y pon las manos delante.\n" +
                             "2) En las gafas: Ajustes > Seguimiento del movimiento,\nactiva el seguimiento de manos.";
            m_Warning.gameObject.SetActive(false);
            if (left == null || right == null) Debug.LogError("[SALA] Faltan las manos en la escena (OVRHandPrefab).");
            SetPointerVisible(false);
            Shader.SetGlobalFloat(s_ShowAll, 0f);
        }

        void OnDestroy()
        {
            Shader.SetGlobalVector(s_Pointer, Vector4.zero);
            Shader.SetGlobalFloat(s_ShowAll, 0f);
            Destroy(m_LineMaterial);
            Destroy(m_Bouncy);
        }

        void LateUpdate()
        {
            if (m_Rig == null || left == null || right == null) return;
            Step(Read(left), Read(right), Time.deltaTime);
        }

        /// <summary>Lo que se lee de una mano en un fotograma.</summary>
        public struct HandReading
        {
            public bool tracked, aiming;
            public Vector3 position;
            public Ray ray;
            public float index, middle;   // fuerza de la pinza con el pulgar, de 0 a 1
        }

        HandReading Read(OVRHand hand)
        {
            if (!hand.IsTracked) return default;
            // La pose de apuntado viene en el espacio de seguimiento
            var space = m_Rig.trackingSpace;
            var pose = hand.PointerPose;
            // El gesto del sistema (palma hacia la cara) también es una pinza: no cuenta
            bool free = !hand.IsSystemGestureInProgress;
            return new HandReading
            {
                tracked = true,
                aiming = hand.IsPointerPoseValid && free,
                position = hand.transform.position,
                ray = new Ray(space.TransformPoint(pose.localPosition), space.TransformDirection(pose.localRotation * Vector3.forward)),
                index = free ? hand.GetFingerPinchStrength(OVRHand.HandFinger.Index) : 0f,
                middle = free ? hand.GetFingerPinchStrength(OVRHand.HandFinger.Middle) : 0f
            };
        }

        public void Step(HandReading leftHand, HandReading rightHand, float deltaTime)
        {
            var l = m_Left.Update(leftHand, "Izquierda", m_Rig.centerEyeAnchor.position);
            var r = m_Right.Update(rightHand, "Derecha", m_Rig.centerEyeAnchor.position);
            WarnIfNoHands(leftHand.tracked || rightHand.tracked, deltaTime);
            if (m_Loader.CurrentRoom == null) return;

            if (l.middle || r.middle)
            {
                m_ShowAll = !m_ShowAll;
                Shader.SetGlobalFloat(s_ShowAll, m_ShowAll ? 1f : 0f);
            }

            // Manda la última mano que pellizcó; si no se ve, la otra.
            if (l.index) m_UseLeft = true;
            if (r.index) m_UseLeft = false;
            if (!(m_UseLeft ? leftHand : rightHand).aiming && (m_UseLeft ? rightHand : leftHand).aiming) m_UseLeft = !m_UseLeft;

            var hand = m_UseLeft ? leftHand : rightHand;
            if (hand.aiming) Point(hand.ray); else SetPointerVisible(false);
            if (l.index && leftHand.aiming) ThrowBall(leftHand.ray);
            if (r.index && rightHand.aiming) ThrowBall(rightHand.ray);
        }

        void WarnIfNoHands(bool seen, float deltaTime)
        {
            m_Unseen = seen ? 0f : m_Unseen + deltaTime;
            bool warn = m_Unseen > NoHandsSeconds;
            if (warn && !m_Warning.gameObject.activeSelf)
                Debug.LogWarning("[SALA] No se ve ninguna mano. Seguimiento de manos activo: " + OVRPlugin.GetHandTrackingEnabled());
            m_Warning.gameObject.SetActive(warn);
            if (!warn) return;
            var head = m_Rig.centerEyeAnchor;
            m_Warning.transform.position = head.position + head.forward * 1.2f;
            m_Warning.transform.rotation = head.rotation;
        }

        /// <summary>Pinzas de una mano y el texto que la acompaña con lo que se detecta.</summary>
        class HandView
        {
            bool m_Index, m_Middle, m_Seen;
            TextMesh m_Text;

            // Dos umbrales, para que la pinza no parpadee en el límite
            static bool Pinch(ref bool on, float strength)
            {
                bool was = on;
                on = strength >= (was ? PinchRelease : PinchActivate);
                return on && !was;
            }

            public (bool index, bool middle) Update(HandReading hand, string name, Vector3 head)
            {
                if (m_Text == null) m_Text = RoomMeshLoader.NewText("Mano " + name, 0.0025f);
                if (hand.tracked != m_Seen) Debug.Log($"[SALA] Mano {name.ToLower()}: {(hand.tracked ? "detectada" : "perdida")}");
                m_Seen = hand.tracked;

                bool index = Pinch(ref m_Index, hand.index);
                // Al pellizcar con el índice, el corazón suele acercarse también: manda el índice
                bool middle = Pinch(ref m_Middle, hand.middle) && !m_Index;

                m_Text.gameObject.SetActive(hand.tracked);
                if (hand.tracked)
                {
                    m_Text.text = $"{name}\nPinza índice {hand.index * 100f:0} %\nPinza corazón {hand.middle * 100f:0} %";
                    m_Text.color = m_Index ? Color.green : m_Middle ? Color.cyan : Color.white;
                    m_Text.transform.position = hand.position + Vector3.up * 0.14f;
                    var look = m_Text.transform.position - head;
                    if (look.sqrMagnitude > 0.001f) m_Text.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                }
                return (index, middle);
            }
        }

        void Point(Ray ray)
        {
            bool found = Physics.Raycast(ray, out var hit, MaxDistance);
            SetPointerVisible(found);
            m_Ray.enabled = true;
            m_Ray.SetPosition(0, ray.origin);
            m_Ray.SetPosition(1, found ? hit.point : ray.GetPoint(2f));
            if (!found) return;

            Shader.SetGlobalVector(s_Pointer, new Vector4(hit.point.x, hit.point.y, hit.point.z, revealRadius));
            m_Dot.position = hit.point;
            m_Label.text = $"{SurfaceName(ray, hit.distance)}\n{hit.distance:0.0} m";

            var head = m_Rig.centerEyeAnchor.position;
            var label = m_Label.transform;
            label.position = Vector3.MoveTowards(hit.point, head, 0.15f) + Vector3.up * 0.08f;
            var look = label.position - head;
            if (look.sqrMagnitude > 0.001f) label.rotation = Quaternion.LookRotation(look, Vector3.up);
            // Mismo tamaño aparente de cerca que de lejos
            label.localScale = Vector3.one * Mathf.Max(0.5f, look.magnitude);
        }

        // La malla no distingue objetos: el nombre sale de los planos y cajas que guarda el visor.
        string SurfaceName(Ray ray, float distance)
        {
            var labelled = new LabelFilter(~MRUKAnchor.SceneLabels.GLOBAL_MESH);
            if (m_Loader.CurrentRoom.Raycast(ray, MaxDistance, labelled, out var hit, out var anchor) &&
                Mathf.Abs(hit.distance - distance) < LabelTolerance)
                foreach (var pair in s_Names)
                    if (anchor.HasAnyLabel(pair.Key)) return pair.Value;
            return "Objeto";
        }

        void ThrowBall(Ray ray)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Pelota";
            ball.layer = IgnoreRaycastLayer;   // que el puntero no las señale
            ball.transform.position = ray.GetPoint(0.08f);
            ball.transform.localScale = Vector3.one * ballDiameter;
            ball.GetComponent<Collider>().sharedMaterial = m_Bouncy;

            var color = new MaterialPropertyBlock();
            color.SetColor(s_BaseColor, Color.HSVToRGB(Random.value, 0.75f, 1f));
            ball.GetComponent<Renderer>().SetPropertyBlock(color);

            var body = ball.AddComponent<Rigidbody>();
            body.mass = 0.1f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = ray.direction * ballSpeed;

            m_Balls.Enqueue(ball);
            if (m_Balls.Count > maxBalls) Destroy(m_Balls.Dequeue());
        }

        void SetPointerVisible(bool visible)
        {
            m_Ray.enabled = visible;
            m_Dot.gameObject.SetActive(visible);
            m_Label.gameObject.SetActive(visible);
            if (!visible) Shader.SetGlobalVector(s_Pointer, Vector4.zero);
        }
    }
}
