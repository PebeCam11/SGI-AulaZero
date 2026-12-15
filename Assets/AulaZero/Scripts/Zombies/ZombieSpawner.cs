using UnityEngine;
using UnityEngine.Pool;

namespace AulaZero
{
    /// <summary>
    /// Decide cuándo sale un zombi y por dónde: abre un portal y, cuando está abierto, lo hace salir. Si en la sala
    /// no cabe ningún portal, aparece en el suelo libre. Reutiliza los que mueren.
    /// </summary>
    public class ZombieSpawner : MonoBehaviour
    {
        const int PositionTries = 40;
        const float WallMargin = 0.35f;

        public Zombie prefab;
        public PortalManager portals;

        ObjectPool<Zombie> m_Pool;
        float m_NextSpawn;
        int m_Coming;   // portales que se están abriendo para un zombi

        /// <summary>Zombis creados en total: no pasa del máximo simultáneo, porque se reutilizan.</summary>
        public int CreatedCount => m_Pool.CountAll;

        void Awake() => m_Pool = new ObjectPool<Zombie>(() => Instantiate(prefab, transform));

        void OnEnable() => RoomModel.WhenReady(StartWaiting);
        void OnDisable() => RoomModel.CancelWhenReady(StartWaiting);

        void StartWaiting() => m_NextSpawn = Time.time + GameSettings.Instance.firstZombieDelay;

        void Update()
        {
            var settings = GameSettings.Instance;
            if (!RoomModel.IsReady || !Player.IsPlaying || !portals.AreOpen)
            {
                m_NextSpawn = Mathf.Max(m_NextSpawn, Time.time + 1f);
                return;
            }
            if (Time.time < m_NextSpawn || Zombie.Active.Count + m_Coming >= settings.maxZombies) return;
            m_NextSpawn = Time.time + settings.zombieInterval;

            if (portals.TryPick(out var portal))
            {
                m_Coming++;
                portal.Open(opened =>
                {
                    m_Coming--;
                    if (opened && Player.IsPlaying) m_Pool.Get().Emerge(portal.Base, portal.Normal, portal.Exit, m_Pool.Release);
                });
            }
            else if (portals.Count == 0 && TryFindFloor(out var position)) m_Pool.Get().Rise(position, m_Pool.Release);
        }

        /// <summary>Punto del suelo libre, si es posible con camino hasta el jugador. Prefiere los lejanos y delante del jugador, para verlos salir.</summary>
        static bool TryFindFloor(out Vector3 best)
        {
            var head = Camera.main.transform;
            float bestScore = float.NegativeInfinity;
            best = default;
            for (int i = 0; i < PositionTries; i++)
            {
                if (RoomModel.Room.GenerateRandomPositionInRoom(WallMargin, false) is not { } point) continue;
                point.y = RoomModel.FloorY;
                if (RoomNavMesh.IsReady && (!RoomNavMesh.TryNearest(point, 0.2f, out point))) continue;
                point.y = RoomModel.FloorY;
                var away = point - Player.FloorPosition;
                // Si en la sala no cabe la distancia mínima, vale el punto más lejano
                float score = away.magnitude + Vector3.Dot(away.normalized, head.forward) -
                              (away.magnitude < GameSettings.Instance.zombieMinSpawnDistance ? 100f : 0f) -
                              (RoomNavMesh.IsReady && !RoomNavMesh.ReachesPlayer(point) ? 1000f : 0f);
                if (score > bestScore) (best, bestScore) = (point, score);
            }
            return bestScore > float.NegativeInfinity;
        }
    }
}
