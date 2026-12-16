using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Efectos del salto de un zombi: un aro en el suelo que avisa de dónde va a caer, se cierra mientras vuela y se
    /// abre de golpe al aterrizar, y una estela en cada garra.
    /// </summary>
    public class JumpFx : MonoBehaviour
    {
        const int Points = 40;
        const float Wide = 0.6f, Tight = 0.3f, Burst = 0.95f;   // radios del aro (m)

        static Material s_Material;

        readonly TrailRenderer[] m_Trails = new TrailRenderer[2];
        LineRenderer m_Ring;
        Color m_Color;

        public bool IsVisible => m_Ring.enabled;

        public static JumpFx Create(Transform zombie, Transform forearmL, Transform forearmR)
        {
            if (s_Material == null) s_Material = new Material(Shader.Find("Sprites/Default"));
            // Junto al zombi, no dentro: el aro no se mueve con él
            var fx = new GameObject("Efectos del salto").AddComponent<JumpFx>();
            fx.transform.SetParent(zombie.parent, false);
            fx.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // tumbado en el suelo
            fx.m_Ring = fx.gameObject.AddComponent<LineRenderer>();
            fx.m_Ring.sharedMaterial = s_Material;
            fx.m_Ring.useWorldSpace = false;
            fx.m_Ring.alignment = LineAlignment.TransformZ;
            fx.m_Ring.loop = true;
            fx.m_Ring.positionCount = Points;
            for (int i = 0; i < Points; i++)
            {
                float angle = 2f * Mathf.PI * i / Points;
                fx.m_Ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)));
            }
            fx.m_Ring.enabled = false;
            fx.m_Trails[0] = CreateTrail(forearmL);
            fx.m_Trails[1] = CreateTrail(forearmR);
            return fx;
        }

        static TrailRenderer CreateTrail(Transform forearm)
        {
            var trail = new GameObject("Estela").AddComponent<TrailRenderer>();
            trail.transform.SetParent(forearm, false);
            trail.transform.localPosition = Vector3.down * 0.28f;
            trail.sharedMaterial = s_Material;
            trail.time = 0.35f;
            trail.minVertexDistance = 0.03f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.06f, 1f, 0f);
            trail.emitting = false;
            return trail;
        }

        public void Begin(Vector3 landing, Color color)
        {
            m_Color = color;
            transform.position = landing + Vector3.up * 0.03f;
            foreach (var trail in m_Trails)
            {
                trail.Clear();
                trail.startColor = new Color(color.r, color.g, color.b, 0.75f);
                trail.endColor = new Color(color.r, color.g, color.b, 0f);
            }
            m_Ring.enabled = true;
            Tick(-1f);
        }

        /// <param name="stage">Zombie.JumpStage.</param>
        public void Tick(float stage)
        {
            float radius, alpha;
            if (stage < 0f) (radius, alpha) = (Wide, stage + 1f);
            else if (stage < 1f) (radius, alpha) = (Mathf.Lerp(Wide, Tight, stage), 1f);
            else
            {
                float open = 1f - (2f - stage) * (2f - stage);   // rápido al principio
                (radius, alpha) = (Mathf.Lerp(Tight, Burst, open), 2f - stage);
            }
            transform.localScale = Vector3.one * radius;
            m_Ring.widthMultiplier = stage < 1f ? 0.03f : 0.05f * (2f - stage);
            m_Ring.startColor = m_Ring.endColor = new Color(m_Color.r, m_Color.g, m_Color.b, alpha * 0.9f);
            foreach (var trail in m_Trails) trail.emitting = stage is > 0f and < 1f;
        }

        public void End()
        {
            m_Ring.enabled = false;
            foreach (var trail in m_Trails) trail.emitting = false;
        }
    }
}
