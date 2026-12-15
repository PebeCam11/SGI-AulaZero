using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace AulaZero
{
    /// <summary>
    /// Solo en el editor con la sala de prueba: WASD para moverse y botón derecho del ratón para mirar.
    /// Con gafas no hace nada.
    /// </summary>
    public class DesktopCamera : MonoBehaviour
    {
        [Tooltip("Raíz del OVRCameraRig.")]
        public Transform rig;
        float m_Yaw, m_Pitch;

        void OnEnable() => RoomModel.WhenReady(Place);
        void OnDisable() => RoomModel.CancelWhenReady(Place);

        static bool Active => Application.isEditor && RoomModel.IsReady && RoomModel.IsTestRoom;

        void Place()
        {
            if (!Active) return;
            var start = RoomModel.Floor?.Center ?? Vector3.zero;
            rig.position = start + Vector3.up * GameSettings.Instance.eyeHeight;
        }

        void Update()
        {
            if (!Active) return;
            var settings = GameSettings.Instance;
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                var delta = Mouse.current.delta.ReadValue() * settings.lookSpeed;
                m_Yaw += delta.x;
                m_Pitch = Mathf.Clamp(m_Pitch - delta.y, -85f, 85f);
                rig.rotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            }
            var keys = Keyboard.current;
            if (keys == null) return;
            var move = new Vector3(Axis(keys.dKey, keys.aKey), 0f, Axis(keys.wKey, keys.sKey));
            rig.position += Quaternion.Euler(0f, m_Yaw, 0f) * Vector3.ClampMagnitude(move, 1f) * (settings.walkSpeed * Time.deltaTime);
        }

        static float Axis(KeyControl plus, KeyControl minus) => (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);
    }
}
