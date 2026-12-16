using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace AulaZero
{
    /// <summary>
    /// Manos de teclado para jugar en el editor sin gafas. Teclas 1 a 6: postura de la mano derecha; con Mayús, de la
    /// izquierda. La derecha apunta al ratón y el clic izquierdo dispara (en pistola) o cierra la pinza.
    /// Mantener C junta las dos manos y al soltarla empujan (rayo); mantener G levanta el puño izquierdo (escudo);
    /// mantener U pone el puño al cielo y al soltarla se abre (definitivo); Tab mira la palma izquierda (menú).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class HandSimulator : MonoBehaviour
    {
        public enum Posture { Relaxed, Pistol, Fist, Open, Pinch, PalmToFace, PalmUp, FistUp, RaisedFist, BeamHold, BeamPush }

        const float PushSeconds = 0.25f, OpenUpSeconds = 0.8f;

        static readonly Posture[] s_Keys =
            { Posture.Pistol, Posture.Fist, Posture.Open, Posture.Pinch, Posture.PalmToFace, Posture.PalmUp };

        static readonly HandState[] s_States = new HandState[2];
        static readonly Posture[] s_Postures = new Posture[2];

        static float s_PushTime = 10f, s_OpenTime = 10f;
        static bool s_WasHolding, s_WasFistUp;

        /// <summary>Teclas mantenidas, que las pruebas también pueden fijar: rayo, escudo y definitivo.</summary>
        public static bool HoldBeam, HoldShield, HoldUltimate;
        /// <summary>Punto del mundo al que apunta la mano derecha en las pruebas, en lugar del ratón.</summary>
        public static Vector3? AimAt;
        public static bool Click;
        /// <summary>Punto que toca el índice derecho en las pruebas.</summary>
        public static Vector3? TouchAt;

        public Material material;
        readonly View[] m_Views = new View[2];

        /// <summary>Estado simulado; sin simulador activo, mano no detectada.</summary>
        public static HandState Read(bool left) => s_States[left ? 0 : 1];

        public static void SetPosture(bool left, Posture posture) => s_Postures[left ? 0 : 1] = posture;
        public static Posture PostureOf(bool left) => s_Postures[left ? 0 : 1];

        void OnEnable()
        {
            (s_Postures[0], s_Postures[1]) = (Posture.Relaxed, Posture.Pistol);
            (s_PushTime, s_OpenTime, s_WasHolding, s_WasFistUp) = (10f, 10f, false, false);
            HoldBeam = HoldShield = HoldUltimate = Click = false;
            AimAt = TouchAt = null;
        }

        void OnDisable() => s_States[0] = s_States[1] = default;

        void Update()
        {
            bool active = Application.isEditor && !XRSettings.isDeviceActive && RoomModel.IsReady;
            if (active)
            {
                ReadKeys();
                UpdateHolds();
            }
            for (int i = 0; i < 2; i++)
            {
                s_States[i] = active ? Build(i == 0, Current(i == 0)) : default;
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
            if (keys.tabKey.wasPressedThisFrame)
                s_Postures[0] = s_Postures[0] == Posture.PalmToFace ? Posture.Relaxed : Posture.PalmToFace;
        }

        static bool Pressed(Key key) => Keyboard.current != null && Keyboard.current[key].isPressed;

        static void UpdateHolds()
        {
            bool holding = HoldBeam || Pressed(Key.C), fistUp = HoldUltimate || Pressed(Key.U);
            s_PushTime = s_WasHolding && !holding ? 0f : s_PushTime + Time.unscaledDeltaTime;
            s_OpenTime = s_WasFistUp && !fistUp ? 0f : s_OpenTime + Time.unscaledDeltaTime;
            (s_WasHolding, s_WasFistUp) = (holding, fistUp);
        }

        /// <summary>Las teclas mantenidas mandan sobre la postura elegida.</summary>
        static Posture Current(bool left)
        {
            if (s_WasHolding) return Posture.BeamHold;
            if (s_PushTime < PushSeconds) return Posture.BeamPush;
            if (!left && s_WasFistUp) return Posture.FistUp;
            if (!left && s_OpenTime < OpenUpSeconds) return Posture.PalmUp;
            if (left && (HoldShield || Pressed(Key.G))) return Posture.RaisedFist;
            return s_Postures[left ? 0 : 1];
        }

        static HandState Build(bool left, Posture posture)
        {
            var cam = Camera.main;
            var head = cam.transform;
            var mouse = Mouse.current;
            bool click = !left && (Click || (mouse != null && mouse.leftButton.isPressed));
            bool beam = posture is Posture.BeamHold or Posture.BeamPush;
            var place = posture switch
            {
                Posture.BeamHold => new Vector3(left ? -0.07f : 0.07f, -0.08f, 0.35f),
                Posture.BeamPush => new Vector3(left ? -0.07f : 0.07f, -0.08f, 0.35f + 0.3f * Mathf.Clamp01(s_PushTime / PushSeconds)),
                Posture.RaisedFist => new Vector3(-0.14f, -0.1f, 0.38f),
                Posture.PalmToFace when left => new Vector3(-0.05f, -0.2f, 0.42f),
                _ => new Vector3(left ? -0.17f : 0.14f, -0.14f, 0.32f)
            };
            var palm = head.TransformPoint(place);
            var direction = beam ? head.up : head.forward;
            var pointer = new Ray(palm, head.forward);
            if (!left && !beam && (AimAt.HasValue || mouse != null))
            {
                // El rayo sale de la cámara para señalar justo lo que hay bajo el ratón
                pointer = AimAt.HasValue ? new Ray(head.position, (AimAt.Value - head.position).normalized)
                                         : cam.ScreenPointToRay(mouse.position.ReadValue());
                direction = (pointer.GetPoint(Physics.Raycast(pointer, out var hit, 15f) ? hit.distance : 5f) - palm).normalized;
            }

            bool fist = posture is Posture.Fist or Posture.FistUp or Posture.RaisedFist;
            float index = fist ? 0f : posture is Posture.Relaxed or Posture.Pinch ? 0.55f : 1f;
            float rest = fist || posture == Posture.Pistol ? 0f : posture is Posture.Relaxed or Posture.Pinch ? 0.55f : 1f;
            bool pinch = posture == Posture.Pinch || (click && posture is Posture.Relaxed or Posture.Open);
            var normal = posture switch
            {
                Posture.PalmToFace => (head.position - palm).normalized,
                Posture.PalmUp or Posture.FistUp => Vector3.up,
                Posture.BeamHold or Posture.BeamPush => head.forward,
                _ => -head.up,
            };
            return new HandState
            {
                tracked = true,
                simulated = true,
                wrist = palm - direction * 0.08f,
                palm = palm,
                palmNormal = normal,
                indexTip = !left && TouchAt.HasValue ? TouchAt.Value : palm + direction * 0.12f,
                indexDirection = direction,
                index = index, middle = rest, ring = rest, little = rest,
                systemPinch = pinch ? 1f : 0f,
                pinchPoint = palm + direction * 0.1f,
                pinchDistance = pinch ? 0.01f : 0.08f,
                click = posture == Posture.Pistol && click,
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
