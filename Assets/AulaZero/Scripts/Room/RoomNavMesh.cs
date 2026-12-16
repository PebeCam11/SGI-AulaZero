using System;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.AI;

namespace AulaZero
{
    /// <summary>
    /// NavMesh de la sala, creada al detectarla: se anda por el suelo y se rodean los muebles y todo lo que haya
    /// en la malla escaneada a la altura del cuerpo, aunque las gafas no lo reconozcan como mueble. Las columnas se
    /// rodean siempre, también cuando hay tantas cosas en la sala que el resto de la malla no se tiene en cuenta.
    /// </summary>
    public class RoomNavMesh : MonoBehaviour
    {
        const int NotWalkable = 1;         // área predefinida de Unity
        const float Cell = 0.1f;           // tamaño (m) de la rejilla con la que se busca en la malla
        const float LowestObstacle = 0.2f, HighestObstacle = 1.2f;
        const float TallFrom = 1.4f, TallTo = 1.9f;   // lo que también llega ahí es una columna, una pared o un armario
        const int MinSamplesPerCell = 3;
        const float MinReachableShare = 0.25f;

        enum Scan { None, Tall, All }

        NavMeshData m_Data;
        NavMeshDataInstance m_Instance;

        public static bool IsReady { get; private set; }
        /// <summary>Se avisa cuando ya se puede andar por la sala.</summary>
        public static event Action Ready;

        void OnEnable() => RoomModel.WhenReady(BuildBest);

        void OnDisable()
        {
            RoomModel.CancelWhenReady(BuildBest);
            Clear();
        }

        void Clear()
        {
            IsReady = false;
            m_Instance.Remove();
            if (m_Data != null) Destroy(m_Data);
        }

        /// <summary>
        /// Con la malla se rodea todo lo escaneado; si la sala está tan llena que el jugador queda encerrado,
        /// se tienen en cuenta solo los muebles reconocidos y lo que es tan alto como una columna.
        /// </summary>
        void BuildBest()
        {
            for (var scan = RoomModel.ScanMesh != null ? Scan.All : Scan.None; ; scan--)
            {
                Build(scan);
                if (scan == Scan.None || ReachableShare() >= MinReachableShare) break;
                Debug.Log($"[AULA] La malla deja poco suelo libre ({scan}): las rutas usan menos partes de ella.");
            }
            if (!IsReady) Debug.LogWarning("[AULA] No se han podido crear las rutas: los zombis irán en línea recta.");
            Ready?.Invoke();
        }

        /// <summary>Parte del suelo (0 a 1) desde la que se llega al jugador.</summary>
        static float ReachableShare()
        {
            if (!IsReady) return 0f;
            int reached = 0, total = 0;
            for (int i = 0; i < 60; i++)
            {
                if (RoomModel.Room.GenerateRandomPositionInRoom(0.2f, false) is not { } point) continue;
                total++;
                point.y = RoomModel.FloorY;
                if (TryNearest(point, 0.4f, out var near) && ReachesPlayer(near)) reached++;
            }
            return total > 0 ? (float)reached / total : 0f;
        }

        void Build(Scan scan)
        {
            Clear();
            float radius = GameSettings.Instance.zombieRadius;
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = radius;
            settings.agentHeight = 1f;
            settings.agentClimb = 0.05f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = radius / 4f;
            settings.minRegionArea = 0.2f;

            var sources = new List<NavMeshBuildSource>();
            var meshes = new List<Mesh>();
            foreach (var anchor in RoomModel.Room.Anchors)
                if (anchor.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR) && FloorMesh(anchor) is { } floor)
                {
                    meshes.Add(floor);
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Mesh, sourceObject = floor, transform = Matrix4x4.identity
                    });
                }

            // Las zonas prohibidas no guardan margen con el cuerpo del zombi: se agrandan aquí
            foreach (var item in RoomModel.Furniture)
            {
                float top = item.Center.y + item.Size.z * 0.5f, height = top - RoomModel.FloorY;
                float bottom = height - item.Size.z;
                if (bottom > HighestObstacle || height < 0.05f) continue;   // colgado del techo o una alfombra
                var center = new Vector3(item.Center.x, RoomModel.FloorY + height * 0.5f, item.Center.z);
                var size = new Vector3(item.Size.x + radius * 2f, item.Size.y + radius * 2f, height + 0.4f);
                sources.Add(Block(Matrix4x4.TRS(center, item.Transform.rotation, Vector3.one), size));
            }
            // Las columnas sueltas llegan como paredes interiores: planos, no muebles
            foreach (var anchor in RoomModel.Room.Anchors)
            {
                if (!anchor.HasAnyLabel(MRUKAnchor.SceneLabels.INNER_WALL_FACE) || anchor.PlaneRect is not { } face) continue;
                var center = anchor.transform.TransformPoint(face.center);
                sources.Add(Block(Matrix4x4.TRS(center, anchor.transform.rotation, Vector3.one),
                                  new Vector3(face.width + radius * 2f, face.height + 0.4f, radius * 2f)));
            }
            int cells = scan != Scan.None ? AddScanObstacles(sources, radius, scan == Scan.Tall) : 0;

            var bounds = RoomModel.Room.GetRoomBounds();
            bounds.Expand(2f);
            m_Data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            foreach (var mesh in meshes) Destroy(mesh);
            m_Instance = NavMesh.AddNavMeshData(m_Data);
            IsReady = m_Instance.valid && NavMesh.SamplePosition(RoomModel.Floor?.Center ?? Vector3.zero, out _, 10f, NavMesh.AllAreas);
            if (IsReady) Debug.Log($"[AULA] Rutas listas: {sources.Count} piezas, {cells} celdas ocupadas en la malla.");
        }

        static NavMeshBuildSource Block(Matrix4x4 transform, Vector3 size) => new()
        {
            shape = NavMeshBuildSourceShape.ModifierBox, transform = transform, size = size, area = NotWalkable
        };

        static Mesh FloorMesh(MRUKAnchor anchor)
        {
            if (anchor.PlaneBoundary2D.Count < 3) return null;
            Triangulator.TriangulatePoints(anchor.PlaneBoundary2D, new List<List<Vector2>>(), out var points, out var triangles);
            var vertices = Array.ConvertAll(points, p => anchor.transform.TransformPoint(p));
            // Las caras tienen que mirar hacia arriba para poder andar por ellas
            var up = Vector3.Cross(vertices[triangles[1]] - vertices[triangles[0]], vertices[triangles[2]] - vertices[triangles[0]]);
            if (up.y < 0f) Array.Reverse(triangles);
            return new Mesh { vertices = vertices, triangles = triangles };
        }

        /// <summary>Marca como ocupadas las celdas del suelo que tienen malla encima, a la altura del cuerpo. Con tallOnly, solo si sigue más arriba.</summary>
        static int AddScanObstacles(List<NavMeshBuildSource> sources, float radius, bool tallOnly)
        {
            var mesh = RoomModel.ScanMesh;
            var toWorld = RoomModel.Room.GlobalMeshAnchor.transform.localToWorldMatrix;
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = toWorld.MultiplyPoint3x4(vertices[i]);

            var samples = new Dictionary<Vector2Int, int>();
            var tall = new HashSet<Vector2Int>();
            float tallLow = RoomModel.FloorY + TallFrom, tallHigh = RoomModel.FloorY + Mathf.Min(TallTo, RoomModel.CeilingHeight - 0.3f);
            var triangles = mesh.triangles;
            float low = RoomModel.FloorY + LowestObstacle, high = RoomModel.FloorY + HighestObstacle, top = tallOnly ? tallHigh : high;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], ab = vertices[triangles[i + 1]] - a, ac = vertices[triangles[i + 2]] - a;
                if (Mathf.Max(a.y, a.y + ab.y, a.y + ac.y) < low || Mathf.Min(a.y, a.y + ab.y, a.y + ac.y) > top) continue;
                int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ab.magnitude, ac.magnitude) / (Cell * 0.5f)), 1, 100);
                for (int u = 0; u <= steps; u++)
                for (int v = 0; v <= steps - u; v++)
                {
                    var point = a + ab * ((float)u / steps) + ac * ((float)v / steps);
                    var cell = new Vector2Int(Mathf.FloorToInt(point.x / Cell), Mathf.FloorToInt(point.z / Cell));
                    if (tallOnly && point.y > tallLow && point.y < tallHigh) tall.Add(cell);
                    if (point.y < low || point.y > high) continue;
                    samples[cell] = samples.TryGetValue(cell, out int count) ? count + 1 : 1;
                }
            }

            int occupied = 0;
            var size = new Vector3(Cell + radius * 2f, 0.8f, Cell + radius * 2f);
            foreach (var pair in samples)
            {
                if (pair.Value < MinSamplesPerCell || (tallOnly && !tall.Contains(pair.Key))) continue;
                var center = new Vector3((pair.Key.x + 0.5f) * Cell, RoomModel.FloorY, (pair.Key.y + 0.5f) * Cell);
                sources.Add(Block(Matrix4x4.Translate(center), size));
                occupied++;
            }
            return occupied;
        }

        // ---------------------------------------------------------------- consultas

        /// <summary>Punto transitable más cercano, o false si no hay ninguno a esa distancia.</summary>
        public static bool TryNearest(Vector3 position, float distance, out Vector3 nearest)
        {
            bool found = NavMesh.SamplePosition(position, out var hit, distance, NavMesh.AllAreas);
            nearest = found ? hit.position : position;
            return found;
        }

        static readonly Lazy<NavMeshPath> s_Path = new(() => new NavMeshPath());

        /// <summary>Se puede ir andando desde ahí hasta el jugador (o hasta lo más cerca que deje la sala).</summary>
        public static bool ReachesPlayer(Vector3 from) =>
            TryNearest(Player.FloorPosition, 2f, out var target) && IsConnected(from, target);

        /// <summary>
        /// A dónde ir para llegar al jugador desde from. Si lo más cercano a él queda al otro lado de una columna o
        /// encerrado entre muebles, busca alrededor el punto más próximo al que sí se puede llegar.
        /// </summary>
        public static bool TryTarget(Vector3 from, out Vector3 target)
        {
            var player = Player.FloorPosition;
            bool any = TryNearest(player, 2f, out target);
            if (any && IsConnected(from, target)) return true;
            for (float away = 0.7f; away < 2.2f; away += 0.45f)
            for (int i = 0; i < 10; i++)
            {
                var point = player + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * away;
                if (!TryNearest(point, 0.2f, out var near) || !IsConnected(from, near)) continue;
                target = near;
                return true;
            }
            return false;
        }

        /// <summary>Hay camino andando entre dos puntos transitables.</summary>
        public static bool IsConnected(Vector3 from, Vector3 target) =>
            NavMesh.CalculatePath(from, target, NavMesh.AllAreas, s_Path.Value) &&
            s_Path.Value.status == NavMeshPathStatus.PathComplete;
    }
}
