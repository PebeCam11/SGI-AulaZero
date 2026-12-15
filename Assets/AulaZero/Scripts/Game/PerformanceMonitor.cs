using UnityEngine;
using UnityEngine.XR;

namespace AulaZero
{
    /// <summary>
    /// Mide los FPS y los compara con la frecuencia de las gafas. Si van bajos unos segundos, reduce el máximo de zombis
    /// y de manchas en dos pasos, y lo recupera cuando vuelve a ir bien.
    /// </summary>
    public class PerformanceMonitor : MonoBehaviour
    {
        const int SlowSeconds = 3, GoodSeconds = 10;
        const float LogSeconds = 30f, EditorTarget = 60f;

        static readonly float[] s_Zombies = { 1f, 0.7f, 0.5f }, s_Stains = { 1f, 0.6f, 0.4f };

        static float s_Target = 72f;
        float m_Time, m_Worst, m_NextLog;
        int m_Frames, m_Slow, m_Good;

        public static float Fps { get; private set; }
        public static float WorstMilliseconds { get; private set; }
        /// <summary>0 sin ahorro, 1 medio, 2 máximo.</summary>
        public static int SavingLevel { get; private set; }
        public static float ZombieFactor => s_Zombies[SavingLevel];
        public static float StainFactor => s_Stains[SavingLevel];

        void Awake()
        {
            Fps = WorstMilliseconds = 0f;
            SavingLevel = 0;
        }

        void Update()
        {
            // Sin el foco el editor se frena solo: no es falta de rendimiento
            if (!Application.isFocused && !XRSettings.isDeviceActive) return;
            float frequency = XRSettings.isDeviceActive ? OVRPlugin.systemDisplayFrequency : EditorTarget;
            Sample(Time.unscaledDeltaTime, frequency > 0f ? frequency : 72f);
        }

        /// <summary>Suma un fotograma. Público para poder probarlo.</summary>
        public void Sample(float deltaTime, float target)
        {
            s_Target = target;
            m_Time += deltaTime;
            m_Frames++;
            m_Worst = Mathf.Max(m_Worst, deltaTime);
            if (m_Time < 1f) return;
            Fps = m_Frames / m_Time;
            WorstMilliseconds = m_Worst * 1000f;
            (m_Time, m_Frames, m_Worst) = (0f, 0, 0f);

            var settings = GameSettings.Instance;
            bool slow = Fps < target * settings.lowFpsShare;
            m_Slow = slow ? m_Slow + 1 : 0;
            m_Good = slow ? 0 : m_Good + 1;
            if (!settings.adaptivePerformance) SavingLevel = 0;
            else if (m_Slow >= SlowSeconds && SavingLevel < 2) Change(1);
            else if (m_Good >= GoodSeconds && SavingLevel > 0) Change(-1);

            if (Time.unscaledTime < m_NextLog || !GameDirector.IsRunning) return;
            m_NextLog = Time.unscaledTime + LogSeconds;
            Debug.Log("[AULA] Rendimiento: " + Report().Replace("\n", " | "));
        }

        void Change(int step)
        {
            SavingLevel += step;
            m_Slow = m_Good = 0;
            Debug.Log($"[AULA] Ahorro de rendimiento: nivel {SavingLevel} ({Fps:0} FPS).");
        }

        /// <summary>Resumen para la pantalla de depuración y la consola.</summary>
        public static string Report()
        {
            int stains = Blood.Instance != null ? Blood.Instance.StainCount : 0;
            string mesh = RoomModel.ScanMesh != null ? $"{RoomModel.ScanMesh.GetIndexCount(0) / 3} triángulos" : "sin malla";
            return $"{Fps:0} FPS de {s_Target:0} · peor fotograma {WorstMilliseconds:0} ms\n" +
                   $"Zombis {Zombie.AliveCount} · manchas {stains} · aula: {mesh}\n" +
                   $"Ahorro: {(SavingLevel == 0 ? "no" : $"nivel {SavingLevel}")}";
        }
    }
}
