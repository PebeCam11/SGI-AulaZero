using UnityEngine;
using UnityEngine.XR;

namespace AulaZero
{
    /// <summary>Pinza mantenida: salta una vez al cumplirse el tiempo y no vuelve a saltar hasta soltar.</summary>
    public class PinchHold
    {
        bool m_Pinching, m_Fired;
        float m_Time;

        public bool Update(float strength, float deltaTime, GameSettings settings)
        {
            // Dos umbrales, para que la pinza no parpadee en el límite
            m_Pinching = strength >= (m_Pinching ? settings.pinchRelease : settings.pinchActivate);
            if (!m_Pinching)
            {
                m_Fired = false;
                m_Time = 0f;
                return false;
            }
            m_Time += deltaTime;
            if (m_Fired || m_Time < settings.debugPinchSeconds) return false;
            return m_Fired = true;
        }
    }

    /// <summary>
    /// Control con las manos: mantener la pinza de índice y pulgar muestra u oculta la depuración de la sala.
    /// Si las gafas no siguen las manos, el panel explica qué revisar.
    /// </summary>
    public class HandControls : MonoBehaviour
    {
        public OVRHand left;
        public OVRHand right;
        public StatusPanel panel;

        readonly PinchHold m_Left = new(), m_Right = new();
        bool m_HandsSeen, m_Warned;
        float m_Waiting;

        static float Strength(OVRHand hand) =>
            hand.IsTracked && !hand.IsSystemGestureInProgress ? hand.GetFingerPinchStrength(OVRHand.HandFinger.Index) : 0f;

        void Update()
        {
            if (!XRSettings.isDeviceActive || !RoomModel.IsReady) return;
            var settings = GameSettings.Instance;

            // Sin cortocircuito: las dos manos se actualizan siempre
            if (m_Left.Update(Strength(left), Time.deltaTime, settings) |
                m_Right.Update(Strength(right), Time.deltaTime, settings))
            {
                settings.showRoomDebug = !settings.showRoomDebug;
                settings.NotifyChanged();
            }

            if (m_HandsSeen) return;
            if (left.IsTracked || right.IsTracked)
            {
                m_HandsSeen = true;
                Debug.Log("[AULA] Manos detectadas.");
                if (m_Warned) panel.HideAfter(0f);
                return;
            }
            m_Waiting += Time.deltaTime;
            if (m_Warned || m_Waiting < settings.noHandsSeconds) return;
            m_Warned = true;
            panel.Show("No veo tus manos.\n1) Deja los mandos en la mesa y pon las manos delante.\n" +
                       "2) En las gafas: Ajustes > Seguimiento del movimiento,\nactiva el seguimiento de manos.", true);
        }
    }
}
