using UnityEngine;

namespace AulaZero
{
    /// <summary>Panel de texto que acompaña a la mirada. Todo lo que muestra va también a la consola con [AULA].</summary>
    public class StatusPanel : MonoBehaviour
    {
        TextMesh m_Text;
        Transform m_Background;
        float m_HideAt;

        public void Show(string message, bool warning = false)
        {
            if (m_Text == null) Create();
            m_Text.text = message;
            m_Text.color = warning ? Color.yellow : Color.white;
            m_Text.gameObject.SetActive(true);
            m_HideAt = float.PositiveInfinity;
            // El fondo se ajusta al texto, medido en los ejes del panel
            var size = m_Text.GetComponent<MeshRenderer>().localBounds.size;
            m_Background.localScale = new Vector3(size.x + 0.08f, size.y + 0.06f, 1f);

            string line = "[AULA] " + message.Replace("\n", " | ");
            if (warning) Debug.LogWarning(line); else Debug.Log(line);
        }

        void Create()
        {
            m_Text = WorldText.Create("Texto", transform, 0.035f);
            var background = GameObject.CreatePrimitive(PrimitiveType.Quad);
            background.name = "Fondo";
            Destroy(background.GetComponent<Collider>());
            m_Background = background.transform;
            m_Background.SetParent(m_Text.transform, false);
            m_Background.localPosition = Vector3.forward * 0.01f;
            var renderer = background.GetComponent<MeshRenderer>();
            var material = new Material(Shader.Find("Hidden/Internal-Colored")) { color = new Color(0f, 0f, 0f, 0.75f) };
            // Visible aunque haya una pared más cerca que el panel, igual que el texto
            material.SetInt("_ZWrite", 0);
            material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            renderer.material = material;
            // Por delante de las etiquetas de la sala, y el texto por delante del fondo
            renderer.sortingOrder = 10;
            m_Text.GetComponent<MeshRenderer>().sortingOrder = 11;
        }

        public void HideAfter(float seconds) => m_HideAt = Time.time + seconds;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || m_Text == null || !m_Text.gameObject.activeSelf) return;
            if (Time.time > m_HideAt)
            {
                m_Text.gameObject.SetActive(false);
                return;
            }
            var head = cam.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) return;

            var goal = head.position + forward.normalized * GameSettings.Instance.panelDistance + Vector3.down * 0.25f;
            // Si está lejos (al empezar o al cambiar de sitio) aparece directamente en su lugar
            transform.position = (transform.position - goal).sqrMagnitude > 4f
                ? goal : Vector3.Lerp(transform.position, goal, Time.deltaTime * 4f);
            WorldText.Face(transform, head.position);
        }
    }
}
