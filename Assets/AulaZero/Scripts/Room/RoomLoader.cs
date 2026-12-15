using System;
using System.Threading;
using System.Threading.Tasks;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.XR;

namespace AulaZero
{
    /// <summary>
    /// Carga la sala guardada en las gafas. En el editor sin gafas carga una sala de ejemplo de Meta,
    /// que pasa por el mismo código. Con gafas nunca se usa la de ejemplo: si falta la sala, lo dice el panel.
    /// </summary>
    public class RoomLoader : MonoBehaviour
    {
        [Tooltip("Malla completa de las gafas.")]
        public EffectMesh scanMesh;
        [Tooltip("Paredes y muebles reales cuando el escaneo no trae malla.")]
        public EffectMesh realPlanes;
        [Tooltip("Paredes y muebles opacos de la sala de prueba.")]
        public EffectMesh testPlanes;
        public StatusPanel panel;
        [Tooltip("Aulas escaneadas de ejemplo, con malla, para el editor sin gafas.")]
        public TextAsset[] testScans;
        [Tooltip("Aspecto de la sala de ejemplo, que hace de sala real.")]
        public Material testMaterial;

        async void Start()
        {
            var stop = destroyCancellationToken;
            try
            {
                if (Application.isEditor && !await HeadsetConnected(stop)) await LoadTestRoom(stop);
                else await LoadHeadsetRoom(stop);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!stop.IsCancellationRequested) panel.Show("Error al cargar la sala:\n" + e.Message, true);
            }
        }

        void OnDestroy() => RoomModel.Clear();

        static async Task NextFrame(CancellationToken stop)
        {
            await Task.Yield();
            stop.ThrowIfCancellationRequested();
        }

        static async Task Wait(float seconds, CancellationToken stop)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) await NextFrame(stop);
        }

        async Task<bool> HeadsetConnected(CancellationToken stop)
        {
            panel.Show("Buscando las gafas…");
            float end = Time.realtimeSinceStartup + GameSettings.Instance.headsetWait;
            while (!XRSettings.isDeviceActive && Time.realtimeSinceStartup < end) await NextFrame(stop);
            return XRSettings.isDeviceActive;
        }

        async Task LoadTestRoom(CancellationToken stop)
        {
            int scan = GameSettings.Instance.testScan;
            if (scan >= 0 && testScans.Length > 0)
            {
                panel.Show("Sin gafas: cargando un aula escaneada de ejemplo…");
                var json = testScans[Mathf.Min(scan, testScans.Length - 1)];
                var loaded = await MRUK.Instance.LoadSceneFromJsonString(json.text);
                stop.ThrowIfCancellationRequested();
                if (loaded != MRUK.LoadDeviceResult.Success) throw new Exception($"aula de ejemplo {json.name}: {loaded}");
                Use(MRUK.Instance.Rooms[0], true);
                return;
            }
            var rooms = MRUK.Instance.SceneSettings.RoomPrefabs;
            var prefab = rooms[Mathf.Clamp(GameSettings.Instance.testRoom, 0, rooms.Length - 1)];
            panel.Show("Sin gafas: cargando la sala de prueba…");
            var result = await MRUK.Instance.LoadSceneFromPrefab(prefab);
            stop.ThrowIfCancellationRequested();
            if (result != MRUK.LoadDeviceResult.Success) throw new Exception($"sala de prueba {prefab.name}: {result}");
            Use(MRUK.Instance.Rooms[0], true);
        }

        async Task LoadHeadsetRoom(CancellationToken stop)
        {
            // El permiso tiene que estar concedido antes de pedir la sala. Por Link lo da la app del PC.
            await AskPermission(stop);

            panel.Show("Ponte las gafas…");
            while (!(OVRPlugin.initialized && OVRPlugin.userPresent)) await NextFrame(stop);
            await Wait(1f, stop);   // margen para que haya posición de cabeza: con ella MRUK sabe en qué sala estás

            while (true)
            {
                panel.Show("Leyendo la sala de las gafas…");
                // Por Link no se puede lanzar un escaneo nuevo, por eso no se pide.
                var result = await MRUK.Instance.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: false);
                stop.ThrowIfCancellationRequested();
                var room = result == MRUK.LoadDeviceResult.Success ? MRUK.Instance.GetCurrentRoom() : null;
                if (room != null)
                {
                    Use(room, false);
                    return;
                }
                panel.Show(Explain(result), true);
                await Wait(GameSettings.Instance.roomRetry, stop);
            }
        }

        async Task AskPermission(CancellationToken stop)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string permission = OVRPermissionsRequester.ScenePermission;
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission)) return;
            panel.Show("Permite el acceso a los datos espaciales para detectar tu sala.", true);
            UnityEngine.Android.Permission.RequestUserPermission(permission);
            while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission)) await NextFrame(stop);
#else
            await Task.CompletedTask;
#endif
        }

        void Use(MRUKRoom room, bool isTestRoom)
        {
            RoomModel.Set(room, isTestRoom);
            bool hasMesh = RoomModel.ScanMesh != null;
            (hasMesh ? scanMesh : isTestRoom ? testPlanes : realPlanes).CreateMesh(room);
            if (hasMesh && isTestRoom) ShowSimulatedReality(room);
            RoomModel.NotifyReady();
            Debug.Log("[AULA] " + RoomModel.Summary().Replace("\n", " | "));
            panel.HideAfter(0f);   // a partir de aquí manda el panel de inicio
        }

        /// <summary>Sin gafas no hay passthrough: la propia malla, pintada y opaca, hace de sala real.</summary>
        void ShowSimulatedReality(MRUKRoom room)
        {
            var reality = new GameObject("Sala real simulada (editor)");
            reality.transform.SetParent(room.GlobalMeshAnchor.transform, false);
            var mesh = Instantiate(RoomModel.ScanMesh);
            mesh.RecalculateNormals();
            reality.AddComponent<MeshFilter>().mesh = mesh;
            reality.AddComponent<MeshRenderer>().sharedMaterial = testMaterial;
        }

        static string Explain(MRUK.LoadDeviceResult result)
        {
            const string spatialData = "Activa «Spatial Data over Meta Quest Link»\nen Meta Horizon Link del PC (Ajustes > Beta).";
            return result switch
            {
                MRUK.LoadDeviceResult.Success or MRUK.LoadDeviceResult.NoRoomsFound =>
                    "Las gafas no han enviado ninguna sala.\n1) " + spatialData +
                    "\n2) Comprueba en las gafas, fuera de Link, que tienes hecha\nla configuración del espacio.",
                MRUK.LoadDeviceResult.NoScenePermission or MRUK.LoadDeviceResult.FailurePermissionInsufficient =>
                    "Sin permiso para los datos espaciales.\n" + spatialData,
                _ => $"No se pudo leer la sala ({result}).\n{spatialData}\nReintentando…"
            };
        }
    }
}
