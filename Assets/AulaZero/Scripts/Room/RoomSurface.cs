using Meta.XR.MRUtilityKit;
using UnityEngine;
using Labels = Meta.XR.MRUtilityKit.MRUKAnchor.SceneLabels;

namespace AulaZero
{
    public enum SurfaceType { Other, Floor, Ceiling, Wall, Door, Window, WallArt, Table, Seat, Storage, Bed, Screen, Lamp, Plant }

    /// <summary>
    /// Un plano (suelo, pared, puerta…) o una caja (mueble) de la sala. La posición se lee del ancla,
    /// así que sigue siendo válida si las gafas recolocan la sala.
    /// </summary>
    public class RoomSurface
    {
        readonly Vector3 m_LocalCenter;

        public SurfaceType Type { get; }
        /// <summary>Mueble con volumen: los zombis tienen que rodearlo.</summary>
        public bool IsFurniture { get; }
        /// <summary>Metros en los ejes del ancla. Plano: (ancho, alto, 0). Mueble: (ancho, fondo, altura).</summary>
        public Vector3 Size { get; }
        public float Area => Size.x * Size.y;

        public Transform Transform { get; }
        public Vector3 Center => Transform.TransformPoint(m_LocalCenter);
        /// <summary>Plano: hacia el interior de la sala. Mueble: hacia arriba.</summary>
        public Vector3 Normal => Transform.forward;

        RoomSurface(MRUKAnchor anchor)
        {
            Transform = anchor.transform;
            Type = TypeOf(anchor.Label);
            if (anchor.VolumeBounds is Bounds box)
            {
                IsFurniture = true;
                Size = box.size;
                m_LocalCenter = box.center;
            }
            else
            {
                var rect = anchor.PlaneRect.Value;
                Size = new Vector3(rect.width, rect.height, 0f);
                m_LocalCenter = rect.center;
            }
        }

        /// <summary>Devuelve null para la malla completa, las paredes invisibles y lo que no tiene tamaño.</summary>
        public static RoomSurface From(MRUKAnchor anchor)
        {
            if (anchor == null || anchor.HasAnyLabel(Labels.GLOBAL_MESH | Labels.INVISIBLE_WALL_FACE)) return null;
            return anchor.VolumeBounds.HasValue || anchor.PlaneRect.HasValue ? new RoomSurface(anchor) : null;
        }

        static SurfaceType TypeOf(Labels label)
        {
            if ((label & Labels.FLOOR) != 0) return SurfaceType.Floor;
            if ((label & Labels.CEILING) != 0) return SurfaceType.Ceiling;
            if ((label & Labels.DOOR_FRAME) != 0) return SurfaceType.Door;
            if ((label & Labels.WINDOW_FRAME) != 0) return SurfaceType.Window;
            if ((label & Labels.WALL_ART) != 0) return SurfaceType.WallArt;
            if ((label & (Labels.WALL_FACE | Labels.INNER_WALL_FACE)) != 0) return SurfaceType.Wall;
            if ((label & Labels.TABLE) != 0) return SurfaceType.Table;
            if ((label & Labels.COUCH) != 0) return SurfaceType.Seat;
            if ((label & Labels.STORAGE) != 0) return SurfaceType.Storage;
            if ((label & Labels.BED) != 0) return SurfaceType.Bed;
            if ((label & Labels.SCREEN) != 0) return SurfaceType.Screen;
            if ((label & Labels.LAMP) != 0) return SurfaceType.Lamp;
            if ((label & Labels.PLANT) != 0) return SurfaceType.Plant;
            return SurfaceType.Other;
        }
    }
}
