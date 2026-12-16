using System;
using System.Collections.Generic;
using System.Linq;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// La sala donde se juega: planos, muebles y malla. La rellena RoomLoader y la consultan los demás sistemas.
    /// </summary>
    public static class RoomModel
    {
        static readonly List<RoomSurface> s_Surfaces = new();
        static event Action s_Ready;

        public static IReadOnlyList<RoomSurface> Surfaces => s_Surfaces;
        /// <summary>Sala de MRUK, para rayos y consultas de posición. Null hasta que hay sala.</summary>
        public static MRUKRoom Room { get; private set; }
        /// <summary>Es la sala de ejemplo del editor, no la de las gafas.</summary>
        public static bool IsTestRoom { get; private set; }
        /// <summary>Malla completa escaneada, o null si la sala no la trae.</summary>
        public static Mesh ScanMesh { get; private set; }
        public static bool IsReady => Room != null;

        // Los datos estáticos sobreviven entre ejecuciones si el editor no recarga el dominio.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Clear();
            s_Ready = null;
        }

        internal static void Clear()
        {
            s_Surfaces.Clear();
            Room = null;
            ScanMesh = null;
            IsTestRoom = false;
        }

        internal static void Set(MRUKRoom room, bool isTestRoom)
        {
            Clear();
            IsTestRoom = isTestRoom;
            foreach (var anchor in room.Anchors)
                if (RoomSurface.From(anchor) is { } surface) s_Surfaces.Add(surface);
            var mesh = room.GlobalMeshAnchor != null ? room.GlobalMeshAnchor.GlobalMesh : null;
            ScanMesh = mesh != null && mesh.vertexCount > 0 ? mesh : null;
            Room = room;
        }

        /// <summary>Avisa a los demás sistemas, cuando la sala ya tiene también sus colisiones.</summary>
        internal static void NotifyReady() => s_Ready?.Invoke();

        /// <summary>Llama a action cuando haya sala; si ya la hay, en el momento.</summary>
        public static void WhenReady(Action action)
        {
            s_Ready += action;
            if (IsReady) action();
        }

        public static void CancelWhenReady(Action action) => s_Ready -= action;

        // ---------------------------------------------------------------- consultas

        public static IEnumerable<RoomSurface> Of(SurfaceType type) => s_Surfaces.Where(s => s.Type == type);
        public static IEnumerable<RoomSurface> Furniture => s_Surfaces.Where(s => s.IsFurniture);

        static RoomSurface Largest(SurfaceType type) => Of(type).OrderByDescending(s => s.Area).FirstOrDefault();

        public static RoomSurface Floor => Largest(SurfaceType.Floor);
        /// <summary>Puerta más grande (entrada de los zombis), o null.</summary>
        public static RoomSurface MainDoor => Largest(SurfaceType.Door);

        public static float FloorY => Floor?.Center.y ?? 0f;

        /// <summary>Metros del suelo al techo; sin techo, la pared más alta; sin paredes, el valor de GameSettings.</summary>
        public static float CeilingHeight
        {
            get
            {
                var ceiling = Largest(SurfaceType.Ceiling);
                if (ceiling != null && Floor != null) return ceiling.Center.y - FloorY;
                float wall = Of(SurfaceType.Wall).Select(w => w.Size.y).DefaultIfEmpty(0f).Max();
                return wall > 0f ? wall : GameSettings.Instance.defaultCeilingHeight;
            }
        }

        /// <summary>Resumen de lo detectado, para el panel y la consola.</summary>
        /// <summary>En una línea, para la pantalla de inicio.</summary>
        public static string ShortSummary()
        {
            if (!IsReady) return "Sin sala";
            var floor = Floor;
            string size = floor != null ? $"  ·  {Mathf.Max(floor.Size.x, floor.Size.y):0.0} × {Mathf.Min(floor.Size.x, floor.Size.y):0.0} m" : "";
            return $"{(IsTestRoom ? "Sala de prueba" : "Aula detectada")}{size}  ·  {Furniture.Count()} muebles";
        }

        public static string Summary()
        {
            if (!IsReady) return "Sin sala";
            var floor = Floor;
            string size = floor != null
                ? $"{Mathf.Max(floor.Size.x, floor.Size.y):0.00} × {Mathf.Min(floor.Size.x, floor.Size.y):0.00} m, altura {CeilingHeight:0.00} m"
                : "Sin suelo detectado";
            string mesh = ScanMesh != null ? $"{ScanMesh.GetIndexCount(0) / 3} triángulos" : "no incluida";
            return $"{(IsTestRoom ? "SALA DE PRUEBA" : "SALA DE LAS GAFAS")}\n{size}\n" +
                   $"Paredes: {Of(SurfaceType.Wall).Count()}   Muebles: {Furniture.Count()}   Puerta: {(MainDoor != null ? "sí" : "no")}\n" +
                   $"Malla: {mesh}";
        }
    }
}
