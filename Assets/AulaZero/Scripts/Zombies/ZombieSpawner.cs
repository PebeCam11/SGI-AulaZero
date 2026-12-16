using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace AulaZero
{
    /// <summary>
    /// Saca los zombis que le pide GameDirector: abre un portal y, cuando está abierto, el zombi sale por él. Si en la
    /// sala no cabe ningún portal, aparece en el suelo libre. Reutiliza los que mueren.
    /// </summary>
    public class ZombieSpawner : MonoBehaviour
    {
        const int PositionTries = 40;
        const float WallMargin = 0.35f;

        static readonly int s_NearFade = Shader.PropertyToID("_ZombieNearFade");
        static readonly int s_Silhouette = Shader.PropertyToID("_ZombieSilhouette");

        public Zombie prefab;
        public PortalManager portals;

        readonly List<ZombieType> m_Types = new();   // los que quedan por salir en esta ronda, en orden
        int m_Wave;   // 0 en modo libre
        ObjectPool<Zombie> m_Pool;

        /// <summary>Zombis creados en total: no pasa del máximo simultáneo, porque se reutilizan.</summary>
        public int CreatedCount => m_Pool.CountAll;
        /// <summary>Portales que se están abriendo para un zombi.</summary>
        public int Coming { get; private set; }
        public bool BossComing { get; private set; }

        void Awake() => m_Pool = new ObjectPool<Zombie>(() => Instantiate(prefab, transform));

        void OnEnable()
        {
            GameSettings.Instance.Changed += ApplyVisibility;
            ApplyVisibility();
        }

        void OnDisable() => GameSettings.Instance.Changed -= ApplyVisibility;

        static void ApplyVisibility()
        {
            var settings = GameSettings.Instance;
            Shader.SetGlobalVector(s_NearFade, new Vector4(settings.nearFadeEnd, settings.nearFadeStart));
            Shader.SetGlobalFloat(s_Silhouette, settings.hiddenSilhouette);
        }

        /// <summary>Puede salir en la oleada actual: cuanto más avanzan, más tipos.</summary>
        bool CanAppear(ZombieTypeSettings type) =>
            type.active && (m_Wave == 0 || !GameSettings.Instance.typesByWave || type.fromWave <= m_Wave);

        bool IsNew(ZombieTypeSettings type) =>
            m_Wave > 1 && GameSettings.Instance.typesByWave && type.active && type.fromWave == m_Wave;

        /// <summary>Tipos que pueden salir ahora.</summary>
        public int TypeCount
        {
            get
            {
                int count = 0;
                foreach (var type in GameSettings.Instance.zombieTypes) if (CanAppear(type)) count++;
                return count;
            }
        }

        /// <summary>Empieza una oleada, o el modo libre con 0. Devuelve el anuncio de los tipos que se estrenan, o "".</summary>
        public string StartWave(int wave)
        {
            m_Wave = wave;
            m_Types.Clear();
            var names = new List<string>();
            var types = GameSettings.Instance.zombieTypes;
            for (int i = 0; i < types.Length; i++)
            {
                if (!IsNew(types[i])) continue;
                names.Add(types[i].name);
                m_Types.Add((ZombieType)i);   // los nuevos salen los primeros
            }
            return names.Count == 0 ? "" : $"{(names.Count > 1 ? "¡Nuevos" : "¡Nuevo")}: {string.Join(" y ", names)}!";
        }

        /// <summary>
        /// El siguiente tipo. Salen por rondas: no se repite ninguno hasta que han salido todos los que pueden. Si están
        /// todos quitados, caminante.
        /// </summary>
        public ZombieType NextType()
        {
            var types = GameSettings.Instance.zombieTypes;
            m_Types.RemoveAll(type => !CanAppear(types[(int)type]));   // se pueden quitar desde el menú
            if (m_Types.Count == 0)
            {
                for (int i = 0; i < types.Length; i++) if (CanAppear(types[i])) m_Types.Insert(Random.Range(0, m_Types.Count + 1), (ZombieType)i);
                if (m_Types.Count == 0) return ZombieType.Walker;
            }
            var next = m_Types[0];
            m_Types.RemoveAt(0);
            return next;
        }

        /// <summary>Pide un zombi. Devuelve false si ahora no puede salir por ningún sitio.</summary>
        public bool Request(ZombieOrder order)
        {
            if (order.boss ? portals.TryPickFarthest(out var portal) : portals.TryPick(out portal))
            {
                Coming++;
                BossComing |= order.boss;
                portal.Open(opened =>
                {
                    Coming--;
                    if (order.boss) BossComing = false;
                    if (opened && GameDirector.IsRunning)
                        m_Pool.Get().Emerge(order, portal.Base, portal.Normal, portal.Exit, m_Pool.Release);
                });
                return true;
            }
            if (portals.Count > 0 || !TryFindFloor(order.boss, out var position)) return false;
            SpawnAt(order, position);
            return true;
        }

        /// <summary>Lo levanta del suelo en un punto concreto.</summary>
        public Zombie SpawnAt(ZombieOrder order, Vector3 position)
        {
            var zombie = m_Pool.Get();
            zombie.Rise(order, position, m_Pool.Release);
            return zombie;
        }

        /// <summary>
        /// Punto del suelo libre, si es posible con camino hasta el jugador. Prefiere los lejanos y delante del
        /// jugador, para verlos salir; para el jefe final solo cuenta la distancia.
        /// </summary>
        static bool TryFindFloor(bool boss, out Vector3 best)
        {
            var head = Camera.main.transform;
            float bestScore = float.NegativeInfinity;
            best = default;
            for (int i = 0; i < PositionTries; i++)
            {
                if (RoomModel.Room.GenerateRandomPositionInRoom(WallMargin, false) is not { } point) continue;
                point.y = RoomModel.FloorY;
                if (RoomNavMesh.IsReady && !RoomNavMesh.TryNearest(point, 0.2f, out point)) continue;
                point.y = RoomModel.FloorY;
                var away = point - Player.FloorPosition;
                // Si en la sala no cabe la distancia mínima, vale el punto más lejano
                float score = away.magnitude + (boss ? 0f : Vector3.Dot(away.normalized, head.forward)) -
                              (away.magnitude < GameSettings.Instance.zombieMinSpawnDistance ? 100f : 0f) -
                              (RoomNavMesh.IsReady && !RoomNavMesh.ReachesPlayer(point) ? 1000f : 0f);
                if (score > bestScore) (best, bestScore) = (point, score);
            }
            return bestScore > float.NegativeInfinity;
        }
    }
}
