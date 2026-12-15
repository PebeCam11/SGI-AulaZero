using UnityEngine;
using UnityEngine.Pool;

namespace AulaZero
{
    /// <summary>Hace aparecer zombis en el suelo libre de la sala, lejos del jugador, y reutiliza los que mueren.</summary>
    public class ZombieSpawner : MonoBehaviour
    {
        const int PositionTries = 40;
        const float Margin = 0.35f;   // espacio libre (m) alrededor del zombi al aparecer

        public Zombie prefab;

        ObjectPool<Zombie> m_Pool;
        float m_NextSpawn;

        /// <summary>Zombis en la sala, contando los que están muriendo.</summary>
        public int ActiveCount => m_Pool.CountActive;
        /// <summary>Zombis creados en total: no pasa del máximo simultáneo, porque se reutilizan.</summary>
        public int CreatedCount => m_Pool.CountAll;

        void Awake() => m_Pool = new ObjectPool<Zombie>(() => Instantiate(prefab, transform));

        void OnEnable() => RoomModel.WhenReady(StartWaiting);
        void OnDisable() => RoomModel.CancelWhenReady(StartWaiting);

        void StartWaiting() => m_NextSpawn = Time.time + GameSettings.Instance.firstZombieDelay;

        void Update()
        {
            var settings = GameSettings.Instance;
            if (!RoomModel.IsReady || Time.time < m_NextSpawn || ActiveCount >= settings.maxZombies) return;
            m_NextSpawn = Time.time + settings.zombieInterval;
            if (TryFindPosition(out var position)) Spawn(position);
            else Debug.LogWarning("[AULA] No hay suelo libre para un zombi.");
        }

        public Zombie Spawn(Vector3 position)
        {
            var zombie = m_Pool.Get();
            zombie.Activate(position, m_Pool.Release);
            return zombie;
        }

        /// <summary>Punto del suelo sin muebles. Prefiere los lejanos y delante del jugador, para verlos salir.</summary>
        public static bool TryFindPosition(out Vector3 best)
        {
            var head = Camera.main.transform;
            float minimum = GameSettings.Instance.zombieMinSpawnDistance;
            float bestScore = float.NegativeInfinity;
            best = default;
            for (int i = 0; i < PositionTries; i++)
            {
                if (RoomModel.Room.GenerateRandomPositionInRoom(Margin, false) is not { } point) continue;
                point.y = RoomModel.FloorY;
                if (IsOverFurniture(point)) continue;
                var away = point - head.position;
                away.y = 0f;
                float distance = away.magnitude;
                // Si en la sala no cabe la distancia mínima, vale el punto más lejano
                float score = distance + Vector3.Dot(away.normalized, head.forward) - (distance < minimum ? 100f : 0f);
                if (score > bestScore) (best, bestScore) = (point, score);
            }
            return bestScore > float.NegativeInfinity;
        }

        static bool IsOverFurniture(Vector3 point)
        {
            foreach (var item in RoomModel.Furniture)
            {
                // Ejes del mueble: X ancho, Y fondo, Z altura
                var local = Quaternion.Inverse(item.Transform.rotation) * (point - item.Center);
                if (Mathf.Abs(local.x) < item.Size.x * 0.5f + Margin && Mathf.Abs(local.y) < item.Size.y * 0.5f + Margin) return true;
            }
            return false;
        }
    }
}
