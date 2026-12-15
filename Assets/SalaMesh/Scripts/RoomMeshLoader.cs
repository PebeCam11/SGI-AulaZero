using System;
using System.Linq;
using System.Threading.Tasks;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace SalaMesh
{
    /// <summary>
    /// Carga desde el visor la sala escaneada en "Configuración del espacio" y muestra su malla.
    /// Funciona en Play con Quest Link, sin build. Solo usa datos reales: si no hay sala, lo dice en el panel.
    /// </summary>
    public class RoomMeshLoader : MonoBehaviour
    {
        const float HeadsetTimeout = 20f;
        const float RetrySeconds = 5f;
        const float PanelSeconds = 10f;

        [Tooltip("Dibuja la malla triangular completa de la sala (GLOBAL_MESH).")]
        public EffectMesh globalMesh;
        [Tooltip("Dibuja paredes, suelo y muebles si el escaneo no incluye la malla completa.")]
        public EffectMesh fallbackPlanes;

        /// <summary>Sala cargada, o null mientras no la haya.</summary>
        public MRUKRoom CurrentRoom { get; private set; }

        TextMesh m_Panel;
        bool m_Stopped;

        async void Start()
        {
            CreatePanel();
            try
            {
                await Run();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!m_Stopped) Show("Error al cargar la sala:\n" + e.Message, true);
            }
        }

        void OnDestroy() => m_Stopped = true;

        async Task Run()
        {
            Show("Esperando al visor…");
            float limit = Time.realtimeSinceStartup + HeadsetTimeout;
            while (!m_Stopped && !(OVRManager.isHmdPresent && OVRPlugin.initialized && OVRPlugin.userPresent))
            {
                if (Time.realtimeSinceStartup > limit)
                {
                    Show("No se detecta el visor.\nAbre Quest Link, ponte las gafas y vuelve a pulsar Play.", true);
                    limit = float.PositiveInfinity;   // avisa una vez y sigue esperando
                }
                await Task.Yield();
            }

            // Margen para que haya una posición de cabeza válida: con ella MRUK decide en qué sala estás.
            float ready = Time.realtimeSinceStartup + 1f;
            while (!m_Stopped && Time.realtimeSinceStartup < ready) await Task.Yield();

            while (!m_Stopped)
            {
                Show("Leyendo la sala del visor…");
                // Por Link no se puede lanzar el escaneo, por eso no se solicita desde aquí.
                var result = await MRUK.Instance.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: false);
                if (m_Stopped) return;

                if (result == MRUK.LoadDeviceResult.Success && ShowRoom())
                {
                    float hide = Time.realtimeSinceStartup + PanelSeconds;
                    while (!m_Stopped && Time.realtimeSinceStartup < hide) await Task.Yield();
                    if (!m_Stopped) m_Panel.gameObject.SetActive(false);
                    return;
                }

                Show(Explain(result), true);
                float next = Time.realtimeSinceStartup + RetrySeconds;
                while (!m_Stopped && Time.realtimeSinceStartup < next) await Task.Yield();
            }
        }

        bool ShowRoom()
        {
            var room = MRUK.Instance.GetCurrentRoom();
            if (room == null) return false;

            var anchor = room.GlobalMeshAnchor;
            var mesh = anchor != null ? anchor.GlobalMesh : null;
            bool hasMesh = mesh != null && mesh.vertexCount > 0;
            (hasMesh ? globalMesh : fallbackPlanes).CreateMesh(room);

            int walls = room.Anchors.Count(a => a.HasAnyLabel(MRUKAnchor.SceneLabels.WALL_FACE));
            string detail = hasMesh
                ? $"Malla: {mesh.vertexCount} vértices, {mesh.GetIndexCount(0) / 3} triángulos"
                : "El escaneo no trae malla completa: se muestran paredes y muebles.\nVuelve a escanear el espacio en el visor.";
            Show($"SALA DETECTADA\n{detail}\nParedes: {walls}   Elementos: {room.Anchors.Count}\n\n" +
                 "Usa las manos, sin mandos. Apunta: qué superficie es\nÍndice y pulgar: lanzar pelota   Corazón y pulgar: ver toda la malla", !hasMesh);
            CurrentRoom = room;
            return true;
        }

        static string Explain(MRUK.LoadDeviceResult result)
        {
            const string spatialData = "Activa «Spatial Data over Meta Quest Link»\nen la app Meta Horizon Link del PC (Settings > Developer o Beta).";
            switch (result)
            {
                case MRUK.LoadDeviceResult.Success:
                case MRUK.LoadDeviceResult.NoRoomsFound:
                    return "No hay ninguna sala disponible.\n1) " + spatialData +
                           "\n2) Escanea la sala en el visor, fuera de Link:\nAjustes > Entorno físico > Configuración del espacio.";
                case MRUK.LoadDeviceResult.NoScenePermission:
                case MRUK.LoadDeviceResult.FailurePermissionInsufficient:
                    return "Sin permiso para los datos espaciales.\n" + spatialData;
                default:
                    return $"No se pudo leer la sala ({result}).\n{spatialData}\nReintentando…";
            }
        }

        void Show(string text, bool warning = false)
        {
            if (m_Panel != null)
            {
                m_Panel.text = text;
                m_Panel.color = warning ? Color.yellow : Color.white;
            }
            string line = "[SALA] " + text.Replace("\n", " | ");
            if (warning) Debug.LogWarning(line); else Debug.Log(line);
        }

        void CreatePanel()
        {
            m_Panel = NewText("Panel de estado", 0.01f);
        }

        internal static TextMesh NewText(string name, float size)
        {
            var text = new GameObject(name).AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.fontSize = 48;
            text.characterSize = size;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            return text;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || m_Panel == null) return;
            var head = cam.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) return;

            var panel = m_Panel.transform;
            var goal = head.position + forward.normalized * 1.3f + Vector3.down * 0.35f;
            panel.position = Vector3.Lerp(panel.position, goal, Time.deltaTime * 3f);
            var look = panel.position - head.position;
            if (look.sqrMagnitude > 0.001f) panel.rotation = Quaternion.LookRotation(look, Vector3.up);
        }
    }
}
