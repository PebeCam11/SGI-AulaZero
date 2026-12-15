using UnityEngine;
using UnityEngine.XR;

namespace AulaZero
{
    /// <summary>Si las gafas no siguen las manos, el panel explica qué revisar.</summary>
    public class HandControls : MonoBehaviour
    {
        public OVRHand left;
        public OVRHand right;
        public StatusPanel panel;

        bool m_HandsSeen, m_Warned;
        float m_Waiting;

        void Update()
        {
            if (m_HandsSeen || !XRSettings.isDeviceActive || !RoomModel.IsReady) return;
            if (left.IsTracked || right.IsTracked)
            {
                m_HandsSeen = true;
                Debug.Log("[AULA] Manos detectadas.");
                if (m_Warned) panel.HideAfter(0f);
                return;
            }
            m_Waiting += Time.deltaTime;
            if (m_Warned || m_Waiting < GameSettings.Instance.noHandsSeconds) return;
            m_Warned = true;
            panel.Show("No veo tus manos.\n1) Deja los mandos en la mesa y pon las manos delante.\n" +
                       "2) En las gafas: Ajustes > Seguimiento del movimiento,\nactiva el seguimiento de manos.", true);
        }
    }
}
