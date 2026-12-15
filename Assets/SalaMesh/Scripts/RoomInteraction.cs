using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace SalaMesh
{
    /// <summary>
    /// Comprobación sencilla de la sala detectada, con cualquiera de los dos mandos:
    /// apuntar ilumina la malla y dice qué superficie es; el gatillo lanza una pelota que rebota en ella;
    /// A o X muestra u oculta la malla entera.
    /// </summary>
    [RequireComponent(typeof(RoomMeshLoader))]
    public class RoomInteraction : MonoBehaviour
    {
        const float MaxDistance = 12f;
        const float LabelTolerance = 0.4f;   // separación admitida entre la malla y el plano o caja que la etiqueta
        const int IgnoreRaycastLayer = 2;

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
        OVRInput.Controller m_Hand = OVRInput.Controller.RTouch;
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
            if (m_Rig == null || m_Loader.CurrentRoom == null) return;

            // Manda el último mando cuyo gatillo se pulsó; si está apagado, el otro.
            bool left = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch);
            bool right = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch);
            if (left) m_Hand = OVRInput.Controller.LTouch;
            if (right) m_Hand = OVRInput.Controller.RTouch;
            if (!OVRInput.IsControllerConnected(m_Hand))
                m_Hand = m_Hand == OVRInput.Controller.RTouch ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;

            if (OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.LTouch) ||
                OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RTouch))
            {
                m_ShowAll = !m_ShowAll;
                Shader.SetGlobalFloat(s_ShowAll, m_ShowAll ? 1f : 0f);
            }

            if (!OVRInput.IsControllerConnected(m_Hand))
            {
                SetPointerVisible(false);
                return;
            }

            var hand = m_Hand == OVRInput.Controller.RTouch ? m_Rig.rightControllerAnchor : m_Rig.leftControllerAnchor;
            var ray = new Ray(hand.position, hand.forward);
            Point(ray);
            if (left || right) ThrowBall(ray);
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
