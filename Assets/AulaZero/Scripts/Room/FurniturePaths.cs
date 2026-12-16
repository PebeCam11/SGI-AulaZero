using UnityEngine;

namespace AulaZero
{
    /// <summary>Paso por encima de un mueble: del suelo de un lado al del otro.</summary>
    public struct Crossing
    {
        public Vector3 takeoff, edgeIn, edgeOut, landing;   // en el suelo; edgeIn y edgeOut, ya en el borde del mueble
        public float height;                                // del suelo a lo más alto del recorrido
    }

    /// <summary>
    /// Cómo usan los zombis los muebles reales: por dónde cruzarlos en la dirección del jugador y detrás de cuál
    /// esconderse. Las alturas se miden con rayos sobre la malla, así que cuentan también las cosas que haya encima.
    /// </summary>
    public static class FurniturePaths
    {
        const float Margin = 0.08f;          // además del radio del cuerpo, del borde al punto de salto
        const float FloorTolerance = 0.35f;
        const float LowestHeight = 0.2f;     // por debajo no merece la pena subirse
        const int Samples = 7;

        /// <summary>Primer mueble entre from y to que se puede cruzar, si lo hay.</summary>
        public static bool TryCross(Vector3 from, Vector3 to, float maxHeight, float maxWidth, out Crossing crossing)
        {
            crossing = default;
            float floor = RoomModel.FloorY, radius = GameSettings.Instance.zombieRadius + Margin;
            from.y = to.y = floor;
            float total = Vector3.Distance(from, to);
            if (total < 0.5f) return false;

            RoomSurface first = null;
            float enter = float.PositiveInfinity, exit = 0f;
            foreach (var item in RoomModel.Furniture)
            {
                float top = item.Center.y + item.Size.z * 0.5f - floor;
                if (top < LowestHeight || top - item.Size.z > 0.6f) continue;   // alfombra o colgado
                if (!CrossesBox(item, from, to, radius, out float a, out float b) || a < 0f || a >= enter) continue;
                (first, enter, exit) = (item, a, b);
            }
            if (first == null) return false;

            var direction = (to - from) / total;
            float width = (exit - enter) * total - radius * 2f;
            if (width > maxWidth || exit * total > total - 0.4f) return false;   // sin sitio para bajar antes del jugador
            crossing.takeoff = from + direction * (enter * total);
            crossing.landing = from + direction * (exit * total);
            crossing.edgeIn = crossing.takeoff + direction * radius;
            crossing.edgeOut = crossing.landing - direction * radius;

            crossing.height = HighestPoint(crossing.edgeIn, crossing.edgeOut, floor, maxHeight + 0.5f);
            if (crossing.height < LowestHeight || crossing.height > maxHeight) return false;
            if (!RoomNavMesh.TryNearest(crossing.takeoff, FloorTolerance, out var start) ||
                !RoomNavMesh.TryNearest(crossing.landing, FloorTolerance, out var end) ||
                !RoomNavMesh.IsConnected(from, start)) return false;
            (crossing.takeoff, crossing.landing) = (OnFloor(start), OnFloor(end));
            return true;
        }

        /// <summary>Sitio detrás de un mueble que quede oculto para el jugador, cerca de from.</summary>
        public static bool TryHide(Vector3 from, Vector3 head, out Vector3 spot)
        {
            spot = default;
            float best = 3.5f, radius = GameSettings.Instance.zombieRadius;
            foreach (var item in RoomModel.Furniture)
            {
                // Detrás de algo muy alto, como una columna, no asoma nada y parece que se ha quedado atascado
                if (item.Center.y + item.Size.z * 0.5f - RoomModel.FloorY is < 0.55f or > 1.5f) continue;
                var away = item.Center - head;
                away.y = 0f;
                away.Normalize();
                // Del centro al borde en esa dirección
                float extent = Mathf.Abs(Vector3.Dot(away, item.Transform.right)) * item.Size.x * 0.5f +
                               Mathf.Abs(Vector3.Dot(away, item.Transform.up)) * item.Size.y * 0.5f;
                var candidate = OnFloor(item.Center + away * (extent + radius + 0.1f));
                if (!RoomNavMesh.TryNearest(candidate, 0.3f, out candidate)) continue;
                candidate = OnFloor(candidate);
                float distance = Vector3.Distance(OnFloor(from), candidate);
                if (distance >= best || !RoomNavMesh.IsConnected(from, candidate)) continue;
                // Tiene que haber algo real entre el jugador y el zombi agachado
                var crouched = candidate + Vector3.up * 0.45f - head;
                if (!RoomHit.TryCast(new Ray(head, crouched), crouched.magnitude - 0.1f, out _)) continue;
                (spot, best) = (candidate, distance);
            }
            return best < 3.5f;
        }

        /// <summary>Altura de lo que haya debajo de un punto, para caer encima.</summary>
        public static float GroundBelow(Vector3 point) =>
            RoomHit.TryCast(new Ray(point + Vector3.up * 0.3f, Vector3.down), 4f, out var hit) ? Mathf.Max(hit.point.y, RoomModel.FloorY) : RoomModel.FloorY;

        static float HighestPoint(Vector3 a, Vector3 b, float floor, float from)
        {
            float highest = 0f;
            var side = Vector3.Cross(Vector3.up, (b - a).normalized) * (GameSettings.Instance.zombieRadius * 0.7f);
            for (int i = 0; i <= Samples; i++)
            for (int s = -1; s <= 1; s++)
            {
                var point = Vector3.Lerp(a, b, (float)i / Samples) + side * s + Vector3.up * from;
                if (RoomHit.TryCast(new Ray(point, Vector3.down), from, out var hit)) highest = Mathf.Max(highest, hit.point.y - floor);
            }
            return highest;
        }

        /// <summary>Tramo (0 a 1) del recorrido que pasa por la planta del mueble, agrandada con margen.</summary>
        static bool CrossesBox(RoomSurface item, Vector3 from, Vector3 to, float margin, out float enter, out float exit)
        {
            // En los ejes del ancla, X e Y son la planta y Z la altura
            Vector2 start = item.Transform.InverseTransformPoint(from) - item.Transform.InverseTransformPoint(item.Center);
            Vector2 end = item.Transform.InverseTransformPoint(to) - item.Transform.InverseTransformPoint(item.Center);
            (enter, exit) = (float.NegativeInfinity, float.PositiveInfinity);
            for (int axis = 0; axis < 2; axis++)
            {
                float half = item.Size[axis] * 0.5f + margin, delta = end[axis] - start[axis];
                if (Mathf.Abs(delta) < 1e-4f)
                {
                    if (Mathf.Abs(start[axis]) > half) return false;
                    continue;
                }
                float a = (-half - start[axis]) / delta, b = (half - start[axis]) / delta;
                enter = Mathf.Max(enter, Mathf.Min(a, b));
                exit = Mathf.Min(exit, Mathf.Max(a, b));
            }
            return enter < exit && enter <= 1f && exit > 0f;
        }

        static Vector3 OnFloor(Vector3 point) => new(point.x, RoomModel.FloorY, point.z);
    }
}
