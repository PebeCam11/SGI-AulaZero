using System.Collections.Generic;
using System.Linq;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Sitios por los que salen los zombis: puertas y ventanas de la sala, y portales en las paredes. El jugador los
    /// coloca manteniendo una pinza mientras apunta a una pared (sobre uno suyo, lo quita); si no hay ninguno suyo, se
    /// eligen solos. Con la palma al cielo se cierran todos unos segundos.
    /// </summary>
    public class PortalManager : MonoBehaviour
    {
        const float ExitDistance = 0.6f;     // de la pared al punto donde el zombi echa a andar (m)
        const float ExitTolerance = 0.35f;   // margen para que ese punto esté libre
        const float WallStep = 0.4f;         // separación de los sitios que se prueban en cada pared
        const float MinSpacing = 1f;
        const float MaxPlaceShift = 0.75f;   // cuánto se puede desplazar para encontrar hueco
        const float MaxPlaceDistance = 10f;

        public Material material;

        readonly List<Portal> m_Portals = new();
        Portal m_Last, m_ForBoss;
        LineRenderer m_Pointer;
        Material m_PointerMaterial;
        float m_PinchTime, m_PalmTime, m_SuppressedUntil, m_NextPalm;
        bool m_Open = true, m_PalmUsed;
        Vector3 m_Around;   // dónde estaba el jugador al repartir los automáticos

        /// <summary>Falso mientras el jugador los tiene todos cerrados, o un momento después del ataque definitivo.</summary>
        public bool AreOpen => m_Open && Time.time >= m_SuppressedUntil;
        /// <summary>Segundos que faltan para que se vuelvan a abrir solos.</summary>
        public float ClosedSeconds => Mathf.Max(0f, m_SuppressedUntil - Time.time);
        public int Count => m_Portals.Count;
        public IReadOnlyList<Portal> Portals => m_Portals;

        void Awake()
        {
            m_PointerMaterial = new Material(Shader.Find("Sprites/Default"));
            m_Pointer = new GameObject("Puntero").AddComponent<LineRenderer>();
            m_Pointer.transform.SetParent(transform, false);
            m_Pointer.sharedMaterial = m_PointerMaterial;
            m_Pointer.widthMultiplier = 0.006f;
            m_Pointer.enabled = false;
        }

        void OnDestroy() => Destroy(m_PointerMaterial);

        void OnEnable()
        {
            RoomNavMesh.Ready += Rebuild;
            if (RoomNavMesh.IsReady) Rebuild();
        }

        void OnDisable() => RoomNavMesh.Ready -= Rebuild;

        void Rebuild()
        {
            Remove(_ => true);
            if (!RoomNavMesh.IsReady) return;
            foreach (var door in RoomModel.Of(SurfaceType.Door)) AddOpening(door, PortalKind.Door);
            foreach (var window in RoomModel.Of(SurfaceType.Window)) AddOpening(window, PortalKind.Window);
            AddAutomatic();
            Debug.Log("[AULA] Portales: " + string.Join(", ", m_Portals.GroupBy(p => p.Kind).Select(g => $"{g.Key} {g.Count()}")));
        }

        void AddOpening(RoomSurface surface, PortalKind kind)
        {
            // El de una ventana se abre en la pared, debajo de ella: todos salen a ras de suelo
            float top = surface.Center.y + surface.Size.y * 0.5f - RoomModel.FloorY;
            TryAdd(kind, surface.Center, surface.Normal, kind == PortalKind.Door ? new Vector2(surface.Size.x, top) : WallSize);
        }

        /// <summary>Al empezar la partida, reparte de nuevo los automáticos con uno lo más lejos posible del jugador.</summary>
        public void Prepare()
        {
            if (!RoomNavMesh.IsReady || HasPlaced) return;
            Remove(p => p.Kind == PortalKind.Wall);
            if (GameSettings.Instance.farFirstRound) AddFarthest();
            AddAutomatic();
            m_Around = Player.FloorPosition;
        }

        /// <summary>
        /// El jugador ha cambiado de sitio: los automáticos que le quedan cerca, y uno más, pasan a otra pared. Los que
        /// están avisando o abiertos no se tocan, ni tampoco nada si el jugador ha puesto los suyos.
        /// </summary>
        void FollowPlayer()
        {
            var settings = GameSettings.Instance;
            if (!settings.portalsFollow || !GameDirector.IsRunning || !AreOpen || HasPlaced ||
                Flat(Player.FloorPosition - m_Around).magnitude < settings.portalFollowDistance) return;
            m_Around = Player.FloorPosition;
            Remove(p => p.Kind == PortalKind.Wall && !p.IsBusy && Away(p.Exit) < settings.zombieMinSpawnDistance);
            var rest = m_Portals.FindAll(p => p.Kind == PortalKind.Wall && !p.IsBusy);
            if (rest.Count > 1)
            {
                var one = rest[Random.Range(0, rest.Count)];
                Remove(p => p == one);
            }
            if (GameDirector.IsFirstRound) AddFarthest();
            AddAutomatic();
        }

        static float Away(Vector3 point) => Flat(point - Player.FloorPosition).magnitude;

        /// <summary>Uno en la pared más lejana, si ninguna puerta ni ventana está ya así de lejos.</summary>
        Portal AddFarthest()
        {
            float enough = m_Portals.Count > 0 ? m_Portals.Max(p => Away(p.Exit)) + GameSettings.Instance.farPortalMargin : 0f;
            foreach (var (position, normal) in WallSpots().OrderByDescending(s => Away(s.position + s.normal * ExitDistance)))
            {
                if (Away(position + normal * ExitDistance) <= enough) return null;
                if (TryAdd(PortalKind.Wall, position, normal, WallSize)) return m_Portals[^1];
            }
            return null;
        }

        static List<(Vector3 position, Vector3 normal)> WallSpots()
        {
            var spots = new List<(Vector3 position, Vector3 normal)>();
            foreach (var wall in RoomModel.Of(SurfaceType.Wall))
            {
                var along = wall.Transform.right;
                float half = wall.Size.x * 0.5f - 0.5f;
                for (float x = -half; x <= half; x += WallStep)
                {
                    var point = wall.Center + along * x;
                    spots.Add((new Vector3(point.x, RoomModel.FloorY, point.z), wall.Normal));
                }
            }
            return spots;
        }

        /// <summary>Portales en las paredes, repartidos, hasta llegar a los que pide GameSettings.</summary>
        void AddAutomatic()
        {
            // Primero los que no quedan al lado del jugador; si no bastan, cualquiera
            float near = GameSettings.Instance.zombieMinSpawnDistance;
            var spots = WallSpots();
            AddFrom(spots.FindAll(s => Away(s.position) >= near));
            AddFrom(spots);
        }

        void AddFrom(List<(Vector3 position, Vector3 normal)> spots)
        {
            for (int i = spots.Count; i > 0 && m_Portals.Count < GameSettings.Instance.autoPortals; i--)
            {
                int pick = Random.Range(0, i);
                var (position, normal) = spots[pick];
                spots[pick] = spots[i - 1];
                TryAdd(PortalKind.Wall, position, normal, WallSize);
            }
        }

        static Vector2 WallSize
        {
            get
            {
                float height = Zombie.HeightFor(RoomModel.CeilingHeight);
                return new Vector2(height * 0.75f, height * 1.2f);
            }
        }

        bool TryAdd(PortalKind kind, Vector3 position, Vector3 normal, Vector2 size)
        {
            normal = new Vector3(normal.x, 0f, normal.z).normalized;
            var floor = new Vector3(position.x, RoomModel.FloorY, position.z);
            if (m_Portals.Any(p => Flat(p.Base - floor).magnitude < MinSpacing)) return false;
            // Tiene que haber suelo libre delante y camino hasta el jugador
            if (!RoomNavMesh.TryNearest(floor + normal * ExitDistance, ExitTolerance, out var exit) ||
                !RoomNavMesh.ReachesPlayer(exit)) return false;
            exit.y = RoomModel.FloorY;
            m_Portals.Add(Portal.Create(transform, material, kind, floor, normal, exit, size));
            return true;
        }

        void Remove(System.Predicate<Portal> which)
        {
            foreach (var portal in m_Portals.FindAll(which)) Destroy(portal.gameObject);
            m_Portals.RemoveAll(which);
        }

        // ---------------------------------------------------------------- uso

        /// <summary>
        /// Elige un portal libre, sin repetir el último si hay otro. En la primera ronda, uno de los más
        /// lejanos; si están ocupados, el siguiente, siempre que tampoco quede cerca.
        /// </summary>
        public bool TryPick(out Portal portal)
        {
            portal = null;
            if (!AreOpen) return false;
            var free = m_Portals.FindAll(p => !p.IsBusy);
            if (GameDirector.IsFirstRound && m_Portals.Count > 0)
            {
                var settings = GameSettings.Instance;
                float far = m_Portals.Max(p => Away(p.Exit));
                free.RemoveAll(p => Away(p.Exit) < far * settings.farPortalShare);
                if (free.Count > 0)
                {
                    float best = free.Max(p => Away(p.Exit));
                    free.RemoveAll(p => Away(p.Exit) < best - settings.farPortalMargin);
                }
            }
            if (free.Count > 1) free.Remove(m_Last);
            portal = free.Count > 0 ? free[Random.Range(0, free.Count)] : null;
            if (portal != null) m_Last = portal;
            return portal != null;
        }

        /// <summary>
        /// El más lejano del jugador, esté donde esté ahora, para el jefe final. Si ninguno queda bastante lejos abre
        /// uno nuevo, aunque el jugador haya colocado los suyos.
        /// </summary>
        public bool TryPickFarthest(out Portal portal)
        {
            portal = null;
            if (!AreOpen || m_Portals.Count == 0) return false;
            if (m_ForBoss != null)
            {
                if (m_ForBoss.IsBusy) return false;
                Remove(p => p == m_ForBoss);
            }
            m_ForBoss = AddFarthest();
            var farthest = m_Portals.OrderByDescending(p => Away(p.Exit)).First();
            if (farthest.IsBusy) return false;   // se espera a que quede libre
            return portal = m_Last = farthest;
        }

        public void SetOpen(bool open)
        {
            m_Open = open;
            m_SuppressedUntil = m_NextPalm = 0f;
            if (!open) CloseAll();
        }

        public void CloseAll()
        {
            foreach (var portal in m_Portals) portal.Close();
        }

        /// <summary>Los cierra unos segundos.</summary>
        public void Suppress(float seconds)
        {
            m_SuppressedUntil = Time.time + seconds;
            CloseAll();
        }

        /// <summary>Pone un portal en la pared señalada o, si ya hay uno del jugador ahí, lo quita.</summary>
        public bool PlaceOrRemove(Ray ray)
        {
            if (!TryHitWall(ray, out var point, out var normal)) return false;
            var mine = m_Portals.Find(p => p.Kind == PortalKind.Placed && Flat(p.Base - point).magnitude < MinSpacing * 0.6f);
            if (mine != null) Remove(p => p == mine);
            else
            {
                // Los automáticos dejan sitio a los del jugador
                Remove(p => p.Kind == PortalKind.Wall);
                if (!TryPlaceNear(new Vector3(point.x, RoomModel.FloorY, point.z), normal))
                {
                    if (!HasPlaced) AddAutomatic();
                    return false;
                }
            }
            if (!HasPlaced) AddAutomatic();
            Sfx.Play(Sound.Portal, point, 0.6f);
            return true;
        }

        /// <summary>Si ahí no cabe (un mueble, otro portal), prueba hacia los lados de la pared.</summary>
        bool TryPlaceNear(Vector3 point, Vector3 normal)
        {
            var along = Vector3.Cross(Vector3.up, normal).normalized;
            for (float offset = 0f; offset <= MaxPlaceShift; offset += 0.15f)
            for (int side = -1; side <= 1; side += 2)
            {
                var spot = point + along * (offset * side);
                if (RoomModel.Room.IsPositionInRoom(spot + normal * 0.1f + Vector3.up * 0.5f, false) &&
                    TryAdd(PortalKind.Placed, spot, normal, WallSize)) return true;
            }
            return false;
        }

        public void RemovePlaced()
        {
            Remove(p => p.Kind == PortalKind.Placed);
            if (RoomNavMesh.IsReady) AddAutomatic();
        }

        bool HasPlaced => m_Portals.Exists(p => p.Kind == PortalKind.Placed);

        static bool TryHitWall(Ray ray, out Vector3 point, out Vector3 normal)
        {
            point = normal = default;
            var walls = new LabelFilter(MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE);
            if (!RoomModel.Room.Raycast(ray, MaxPlaceDistance, walls, out var hit)) return false;
            (point, normal) = (hit.point, hit.normal);
            return true;
        }

        void Update()
        {
            bool playing = RoomNavMesh.IsReady && Powers.Allowed && !ChargedBeam.IsCharging;
            if (playing) FollowPlayer();
            UpdatePlacing(playing);
            UpdatePalm(playing);
        }

        void UpdatePlacing(bool playing)
        {
            var hand = Hand.Right.Pinching ? Hand.Right : Hand.Left;
            bool pinching = playing && hand.Pinching && hand.State.hasPointer && hand.Pose != HandPose.Pistol && !hand.PalmToFace;
            float seconds = GameSettings.Instance.placePortalSeconds;
            if (!pinching) m_PinchTime = 0f;
            bool wall = TryHitWallIf(pinching, hand.State.pointer, out var point);
            m_Pointer.enabled = pinching && wall && m_PinchTime < seconds;
            if (!pinching || !wall) return;

            m_Pointer.SetPosition(0, hand.State.palm);
            m_Pointer.SetPosition(1, point);
            m_Pointer.startColor = m_Pointer.endColor = Color.Lerp(new Color(1f, 1f, 1f, 0.4f), new Color(0.8f, 0.2f, 1f, 1f), m_PinchTime / seconds);
            float before = m_PinchTime;
            m_PinchTime += Time.deltaTime;
            if (before < seconds && m_PinchTime >= seconds && !PlaceOrRemove(hand.State.pointer))
                Sfx.Play(Sound.Deny, point, 0.8f);   // ahí no cabe
        }

        static bool TryHitWallIf(bool condition, Ray ray, out Vector3 point)
        {
            point = default;
            return condition && TryHitWall(ray, out point, out _);
        }

        void UpdatePalm(bool playing)
        {
            float before = m_PalmTime, seconds = GameSettings.Instance.palmUpSeconds;
            bool palm = (Hand.Left.PalmUp && Hand.Left.Pose == HandPose.Open) || (Hand.Right.PalmUp && Hand.Right.Pose == HandPose.Open);
            // La palma que acaba de lanzar el ataque definitivo no cuenta hasta bajarla
            m_PalmUsed = Ultimate.UsesPalmUp || (m_PalmUsed && palm);
            m_PalmTime = playing && palm && !m_PalmUsed ? before + Time.deltaTime : 0f;
            if (before >= seconds || m_PalmTime < seconds) return;
            if (!AreOpen) SetOpen(true);
            else if (Time.time < m_NextPalm)
            {
                Sfx.PlayUi(Sound.Deny, 0.7f);
                return;
            }
            else
            {
                // Se abren solos: si no, un gesto sin querer dejaría la partida sin zombis
                Suppress(GameSettings.Instance.palmCloseSeconds);
                m_NextPalm = Time.time + GameSettings.Instance.palmCooldownSeconds;
            }
            Sfx.PlayUi(AreOpen ? Sound.Portal : Sound.Respawn, 0.7f);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
