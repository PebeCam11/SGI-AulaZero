using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace AulaZero
{
    /// <summary>
    /// Manos de teclado para jugar en el editor sin gafas. Teclas 1 a 6: postura de la mano derecha; con Mayús, de la
    /// izquierda. La derecha apunta al ratón y el clic izquierdo baja el pulgar (en pistola) o cierra la pinza.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class HandSimulator : MonoBehaviour
    {
        enum Posture { Relaxed, Pistol, Fist, Open, Pinch, PalmToFace, PalmUp }

        static readonly Posture[] s_Keys =
            { Posture.Pistol, Posture.Fist, Posture.Open, Posture.Pinch, Posture.PalmToFace, Posture.PalmUp };

        static readonly HandState[] s_States = new HandState[2];
        static readonly Posture[] s_Postures = new Posture[2];

        public Material material;
        readonly View[] m_Views = new View[2];

        /// <summary>Estado simulado; sin simulador activo, mano no detectada.</summary>
        public static HandState Read(bool left) => s_States[left ? 0 : 1];

        void OnEnable() => (s_Postures[0], s_Postures[1]) = (Posture.Relaxed, Posture.Pistol);

        void OnDisable() => s_States[0] = s_States[1] = default;

        void Update()
        {
            bool active = Application.isEditor && !XRSettings.isDeviceActive && RoomModel.IsReady;
            if (active) ReadKeys();
            for (int i = 0; i < 2; i++)
            {
                s_States[i] = active ? Build(i == 0, s_Postures[i]) : default;
                m_Views[i] ??= new View(i == 0 ? "Mano simulada izquierda" : "Mano simulada derecha", transform, material);
                m_Views[i].Show(s_States[i]);
            }
        }

        static void ReadKeys()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            int hand = keys.shiftKey.isPressed ? 0 : 1;
            for (int i = 0; i < s_Keys.Length; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame)
                    s_Postures[hand] = s_Postures[hand] == s_Keys[i] ? Posture.Relaxed : s_Keys[i];
        }

        static HandState Build(bool left, Posture posture)
        {
            var cam = Camera.main;
            var head = cam.transform;
            var mouse = Mouse.current;
            bool click = !left && mouse != null && mouse.leftButton.isPressed;
            var palm = head.TransformPoint(new Vector3(left ? -0.17f : 0.14f, -0.14f, 0.32f));
            var direction = head.forward;
            var pointer = new Ray(palm, direction);
            if (!left && mouse != null)
            {
                // El rayo sale de la cámara para señalar justo lo que hay bajo el ratón
                pointer = cam.ScreenPointToRay(mouse.position.ReadValue());
                direction = (pointer.GetPoint(Physics.Raycast(pointer, out var hit, 15f) ? hit.distance : 5f) - palm).normalized;
            }

            float index = posture is Posture.Fist ? 0f : posture is Posture.Relaxed or Posture.Pinch ? 0.55f : 1f;
            float rest = posture is Posture.Pistol or Posture.Fist ? 0f : posture is Posture.Relaxed or Posture.Pinch ? 0.55f : 1f;
            bool pinch = posture == Posture.Pinch || (click && posture != Posture.Pistol);
            var normal = posture switch
            {
                Posture.PalmToFace => (head.position - palm).normalized,
                Posture.PalmUp => Vector3.up,
                _ => -head.up,
            };
            return new HandState
            {
                tracked = true,
                wrist = palm - direction * 0.08f,
                palm = palm,
                palmNormal = normal,
                indexTip = palm + direction * 0.12f,
                indexDirection = direction,
                index = index, middle = rest, ring = rest, little = rest,
                systemPinch = pinch ? 1f : 0f,
                pinchDistance = pinch ? 0.01f : 0.08f,
                thumbDistance = posture == Posture.Pistol && click ? 0.02f : 0.07f,
                hasPointer = true,
                pointer = pointer,
            };
        }

        /// <summary>Mano de cajas: palma y cuatro dedos que se doblan.</summary>
        class View
        {
            readonly Transform m_Root;
            readonly Transform[] m_Fingers = new Transform[4];

            public View(string name, Transform parent, Material material)
            {
                m_Root = new GameObject(name).transform;
                m_Root.SetParent(parent, false);
                Box(m_Root, Vector3.zero, new Vector3(0.08f, 0.025f, 0.09f), material);
                for (int i = 0; i < 4; i++)
                {
                    m_Fingers[i] = new GameObject("Dedo").transform;
                    m_Fingers[i].SetParent(m_Root, false);
                    m_Fingers[i].localPosition = new Vector3(-0.03f + i * 0.02f, 0f, 0.045f);
                    Box(m_Fingers[i], Vector3.forward * 0.035f, new Vector3(0.016f, 0.016f, 0.07f), material);
                }
            }

            static void Box(Transform parent, Vector3 position, Vector3 size, Material material)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(box.GetComponent<Collider>());
                box.GetComponent<Renderer>().sharedMaterial = material;
                box.transform.SetParent(parent, false);
                box.transform.localPosition = position;
                box.transform.localScale = size;
            }

            public void Show(in HandState state)
            {
                m_Root.gameObject.SetActive(state.tracked);
                if (!state.tracked) return;
                var forward = Vector3.ProjectOnPlane(state.indexDirection, state.palmNormal);
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(Vector3.up, state.palmNormal);
                m_Root.SetPositionAndRotation(state.palm, Quaternion.LookRotation(forward, -state.palmNormal));
                for (int i = 0; i < 4; i++)
                    m_Fingers[i].localRotation = Quaternion.Euler((1f - (i == 0 ? state.index : state.middle)) * 120f, 0f, 0f);
            }
        }
    }
}
