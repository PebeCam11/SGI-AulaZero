using UnityEngine;

namespace AulaZero
{
    /// <summary>Barra de vida que flota sobre el jefe final. Se oculta cuando muere o se retira.</summary>
    public class BossBar : MonoBehaviour
    {
        const float Width = 0.6f, BarHeight = 0.05f;
        const float MaxDegreesUp = 11f;   // de cerca baja, para que no quede por encima de la vista

        Zombie m_Boss;
        Transform m_Fill;
        float m_Shown;

        void Awake()
        {
            WorldText.CreateBackground("Fondo", transform, new Color(0f, 0f, 0f, 0.8f), 5).transform.localScale =
                new Vector3(Width + 0.02f, BarHeight + 0.02f, 1f);
            m_Fill = WorldText.CreateBackground("Vida", transform, new Color(1f, 0.15f, 0.1f, 1f), 6).transform;
            var title = WorldText.Create("Nombre", transform, 0.05f);
            title.text = "JEFE FINAL";
            title.color = new Color(1f, 0.5f, 0.4f);
            title.transform.localPosition = Vector3.up * 0.07f;
            title.GetComponent<MeshRenderer>().sortingOrder = 6;
        }

        public void Show(Zombie boss)
        {
            m_Boss = boss;
            m_Shown = 0f;
            gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            if (m_Boss == null || !m_Boss.IsAlive || !m_Boss.IsBoss)   // su cuerpo se puede reutilizar para otro
            {
                gameObject.SetActive(false);
                return;
            }
            m_Shown = Mathf.MoveTowards(m_Shown, m_Boss.Health / m_Boss.MaxHealth, Time.deltaTime * 1.5f);
            m_Fill.localScale = new Vector3(Width * m_Shown, BarHeight, 1f);
            m_Fill.localPosition = new Vector3(-Width * 0.5f * (1f - m_Shown), 0f, 0f);
            var head = Camera.main.transform.position;
            var place = m_Boss.transform.position + Vector3.up * (m_Boss.Height + 0.18f);
            float distance = Vector3.ProjectOnPlane(place - head, Vector3.up).magnitude;
            place.y = Mathf.Min(place.y, head.y + distance * Mathf.Tan(MaxDegreesUp * Mathf.Deg2Rad));
            transform.position = place;
            WorldText.Face(transform, head);
        }
    }
}
