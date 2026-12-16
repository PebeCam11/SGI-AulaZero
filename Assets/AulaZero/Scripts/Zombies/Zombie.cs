using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace AulaZero
{
    /// <summary>Mismo orden que GameSettings.zombieTypes.</summary>
    public enum ZombieType { Walker, Climber, Jumper, Crawler, Runner, Brute }

    public enum ZombieState { Inactive, Rising, Emerging, Walking, Attacking, Climbing, Jumping, Hiding, Dying }

    /// <summary>Qué zombi hay que sacar.</summary>
    public struct ZombieOrder
    {
        public ZombieType type;
        public bool boss;
    }

    /// <summary>
    /// Zombi: sale de un portal (o se levanta del suelo), va hasta el jugador, le pega de cerca, recibe daño y muere.
    /// Según su tipo rodea los muebles, se sube a ellos o los salta, y puede esconderse detrás cuando lo miran.
    /// Lo crea y lo reutiliza ZombieSpawner.
    /// </summary>
    [RequireComponent(typeof(ZombieAnimator), typeof(CapsuleCollider), typeof(NavMeshAgent))]
    public class Zombie : MonoBehaviour, IDamageable
    {
        const float ModelHeight = 1.6f;      // altura de las mallas con escala 1
        const float RouteSeconds = 0.3f;     // cada cuánto se recalcula la ruta
        const float OverFurniture = 0.6f;    // lo que se estira si un mueble no le deja acercarse más
        const float CrouchSeconds = 0.5f, LandSeconds = 0.4f;
        const float SightHeight = 1.4f;      // por encima de las mesas: lo que tape ahí es una columna o una pared
        const float PassSeconds = 2.5f;      // atascado con otros zombis, los atraviesa durante ese tiempo
        const float LostSeconds = 10f;       // sin ruta y sin acercarse, atraviesa lo que haya: la oleada tiene que poder acabar
        const float TrailStep = 0.45f;       // herido, deja una gota de sangre cada tantos metros
        const float GazeDegrees = 12f, HideNearest = 2.5f, HideFarthest = 7f;

        [Header("Aspecto")]
        public Renderer[] renderers;
        public MeshFilter head;
        public MeshFilter torso;
        public Mesh[] heads;
        public Mesh[] torsos;

        static readonly int s_Skin = Shader.PropertyToID("_SkinColor");
        static readonly int s_Shirt = Shader.PropertyToID("_ShirtColor");
        static readonly int s_Pants = Shader.PropertyToID("_PantsColor");
        static readonly int s_Flash = Shader.PropertyToID("_Flash");
        static readonly int s_Clip = Shader.PropertyToID("_ClipPlane");
        static readonly int s_Outline = Shader.PropertyToID("_OutlineColor");
        static readonly int s_Dissolve = Shader.PropertyToID("_Dissolve");
        static readonly int s_Blood = Shader.PropertyToID("_Blood");
        static readonly int s_BloodColor = Shader.PropertyToID("_BloodColor");
        static readonly Vector4 s_NoClip = new(0f, 0f, 0f, 1f);

        static readonly Color s_BossColor = new(1f, 0.1f, 0.05f);
        static readonly Color s_SkinTone = new(0.45f, 0.62f, 0.38f);
        // Por tipo: el corredor, pálido; el bruto, azulado
        static readonly Color[] s_SkinTints = { Color.white, Color.white, Color.white, new(1f, 0.85f, 1.05f), new(1.35f, 1.1f, 1.2f), new(0.7f, 0.85f, 1.25f) };
        static readonly Color[] s_Shirts =
        {
            new(0.45f, 0.35f, 0.32f), new(0.27f, 0.34f, 0.50f), new(0.50f, 0.46f, 0.38f),
            new(0.53f, 0.19f, 0.19f), new(0.24f, 0.24f, 0.26f), new(0.35f, 0.43f, 0.29f),
        };
        static readonly Color[] s_Trousers =
        {
            new(0.21f, 0.27f, 0.43f), new(0.35f, 0.28f, 0.20f), new(0.27f, 0.27f, 0.27f), new(0.27f, 0.30f, 0.20f),
        };

        // Rumbos que prueba, por orden, cuando va sin ruta y se encuentra algo delante
        static readonly float[] s_Detours = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 125f, -125f };

        static readonly List<Zombie> s_Active = new();

        ZombieAnimator m_Animator;
        CapsuleCollider m_Collider;
        NavMeshAgent m_Agent;
        MaterialPropertyBlock m_Block;
        BossBar m_Bar;
        JumpFx m_JumpFx;
        Action<Zombie> m_Finished;
        float m_StateTime, m_SpeedFactor, m_Flash, m_NextRoute, m_NextAttack, m_Reach, m_NextMoan;
        Vector3 m_EmergeFrom, m_EmergeTo;
        float m_Closest, m_LastProgress, m_LastMove, m_PassUntil, m_NextSight, m_Detour, m_Side, m_Trail;
        bool m_Sees, m_AsCloseAsPossible;
        Vector3 m_Checkpoint;
        Crossing m_Crossing;
        readonly Vector3[] m_ClimbPath = new Vector3[4];
        int m_ClimbStep;
        bool m_GoingToCross, m_GoingToHide, m_Ash;
        Vector3 m_HideSpot;
        float m_NextCross, m_CrossUntil, m_NextHide, m_HideUntil, m_JumpSeconds;

        /// <summary>Un zombi ha muerto por un golpe.</summary>
        public static event Action<Zombie, DamageInfo> Killed;
        /// <summary>Zombis en la sala, también los que están muriendo.</summary>
        public static IReadOnlyList<Zombie> Active => s_Active;

        public static int AliveCount
        {
            get
            {
                int count = 0;
                foreach (var zombie in s_Active) if (zombie.IsAlive) count++;
                return count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Active.Clear();
            Killed = null;
        }

        public ZombieType Type { get; private set; }
        public bool IsBoss { get; private set; }
        public ZombieState State { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        /// <summary>Altura en metros, de pie.</summary>
        public float Height { get; private set; }
        public bool IsAlive => State is not (ZombieState.Inactive or ZombieState.Dying);
        /// <summary>De 0 a 1 al levantarse, salir del portal, saltar o morir.</summary>
        public float Progress => Mathf.Clamp01(m_StateTime / (State switch
        {
            ZombieState.Dying => GameSettings.Instance.zombieDeathSeconds,
            ZombieState.Emerging => Vector3.Distance(m_EmergeFrom, m_EmergeTo) / Speed,
            ZombieState.Jumping => CrouchSeconds + m_JumpSeconds + LandSeconds,
            _ => GameSettings.Instance.zombieRiseSeconds,
        }));
        /// <summary>Momento del salto: de −1 a 0 se agacha, de 0 a 1 vuela y de 1 a 2 cae y se levanta.</summary>
        public float JumpStage => m_StateTime < CrouchSeconds ? m_StateTime / CrouchSeconds - 1f
            : m_StateTime < CrouchSeconds + m_JumpSeconds ? (m_StateTime - CrouchSeconds) / m_JumpSeconds
            : 1f + Mathf.Clamp01((m_StateTime - CrouchSeconds - m_JumpSeconds) / LandSeconds);
        /// <summary>Anchura del cuerpo respecto a la normal.</summary>
        public float BodyWidth => IsBoss ? 1f : Stats.width;
        /// <summary>Está en el aire, en mitad de un salto.</summary>
        public bool IsAirborne => State == ZombieState.Jumping && m_StateTime > CrouchSeconds && m_StateTime < CrouchSeconds + m_JumpSeconds;
        /// <summary>Trepa o baja por el lado de un mueble.</summary>
        public bool IsOnSide => State == ZombieState.Climbing && m_ClimbStep != 2;

        float Speed => GameSettings.Instance.zombieSpeed * Stats.speed * m_SpeedFactor * GameDirector.SpeedFactor;
        ZombieTypeSettings Stats => GameSettings.Instance.zombieTypes[(int)Type];
        bool Crawls => Type == ZombieType.Crawler;

        void Awake()
        {
            m_Animator = GetComponent<ZombieAnimator>();
            m_Collider = GetComponent<CapsuleCollider>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_Agent.updatePosition = m_Agent.updateRotation = false;
            m_Block = new MaterialPropertyBlock();
        }

        void OnEnable() => s_Active.Add(this);
        void OnDisable() => s_Active.Remove(this);

        /// <summary>Altura según el techo de la sala, dentro de los límites de GameSettings.</summary>
        public static float HeightFor(float ceilingHeight)
        {
            var settings = GameSettings.Instance;
            return Mathf.Clamp(ceilingHeight * settings.zombieCeilingRatio, settings.zombieMinHeight, settings.zombieMaxHeight);
        }

        /// <summary>Los retira a todos sin sangre ni contar como eliminados; con ash, deshaciéndose en ceniza.</summary>
        public static void RemoveAll(bool ash = false)
        {
            for (int i = s_Active.Count - 1; i >= 0; i--)
            {
                var zombie = s_Active[i];
                if (!ash) zombie.Finish();
                else if (zombie.IsAlive) zombie.Die(true);
            }
        }

        /// <summary>Punto del cuerpo para apuntar: 0 pecho, 2 cabeza.</summary>
        public Vector3 AimPoint(int index) => Crawls
            ? transform.position + Vector3.up * (Height * 0.16f) + transform.forward * (Height * 0.22f * index)
            : transform.position + Vector3.up * (Height * (0.5f + 0.2f * index));

        /// <summary>El punto está dentro del cuerpo: de cerca, la mano se mete en él.</summary>
        public bool Contains(Vector3 point) => (m_Collider.ClosestPoint(point) - point).sqrMagnitude < 0.0001f;

        /// <summary>Distancia al jugador por el suelo.</summary>
        public float Away => Flat(Player.FloorPosition - transform.position).magnitude;

        /// <summary>Hay alguno vivo a menos de esa distancia del jugador.</summary>
        public static bool AnyWithin(float distance)
        {
            foreach (var zombie in s_Active) if (zombie.IsAlive && zombie.Away < distance) return true;
            return false;
        }

        // ---------------------------------------------------------------- aparición

        /// <summary>Se levanta del suelo. finished se llama cuando ya se puede volver a usar.</summary>
        public void Rise(ZombieOrder order, Vector3 position, Action<Zombie> finished)
        {
            Prepare(order, position, finished);
            transform.rotation = Facing(Player.FloorPosition - position);
            Enter(ZombieState.Rising);
            m_Animator.Restart();
        }

        /// <summary>Sale por un hueco de la pared: lo que aún está detrás del plano de la pared no se ve.</summary>
        public void Emerge(ZombieOrder order, Vector3 wallPoint, Vector3 normal, Vector3 exit, Action<Zombie> finished)
        {
            // El cuerpo entero empieza detrás: el reptante va tumbado y ocupa más
            float behind = order.type == ZombieType.Crawler && !order.boss ? 0.9f : order.boss ? 0.65f : 0.45f;
            m_EmergeFrom = wallPoint - normal * behind;
            m_EmergeTo = exit;
            Prepare(order, m_EmergeFrom, finished);
            transform.rotation = Facing(normal);
            m_Block.SetVector(s_Clip, new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, wallPoint)));
            ShowBlock();
            Enter(ZombieState.Emerging);
            m_Animator.Restart();
        }

        void Prepare(ZombieOrder order, Vector3 position, Action<Zombie> finished)
        {
            var settings = GameSettings.Instance;
            m_Finished = finished;
            IsBoss = order.boss;
            Type = order.boss ? ZombieType.Walker : order.type;
            Health = MaxHealth = Stats.health * GameDirector.HealthFactor * (IsBoss ? settings.bossHealthFactor : 1f);
            Height = HeightFor(RoomModel.CeilingHeight) * (IsBoss ? settings.bossSizeFactor : Stats.size * Random.Range(0.94f, 1.06f));
            Height = Mathf.Min(Height, RoomModel.CeilingHeight * 0.92f);
            m_SpeedFactor = IsBoss ? 0.8f : Random.Range(0.9f, 1.1f);
            m_Flash = 0f;
            m_GoingToCross = m_GoingToHide = m_Ash = false;
            m_NextCross = 0f;
            m_NextHide = Time.time + Random.Range(1f, 3f);
            m_NextMoan = Time.time + Random.Range(2f, 6f);
            m_Agent.enabled = false;
            // Más finos que su margen con los muebles y con distinta prioridad: en un paso estrecho, uno cede
            m_Agent.radius = settings.zombieRadius * 0.8f;
            m_Agent.avoidancePriority = Random.Range(20, 80);
            m_Side = Random.value < 0.5f ? 1f : -1f;
            m_PassUntil = m_Trail = 0f;
            m_Collider.enabled = true;
            // El reptante va tumbado a lo largo de su dirección
            m_Collider.direction = Crawls ? 2 : 1;
            m_Collider.center = Crawls ? new Vector3(0f, 0.25f, 0.1f) : new Vector3(0f, ModelHeight * 0.5f, 0f);
            m_Collider.height = ModelHeight;
            transform.localScale = Vector3.one * (Height / ModelHeight);
            transform.position = position;

            head.sharedMesh = heads[Random.Range(0, heads.Length)];
            torso.sharedMesh = torsos[Random.Range(0, torsos.Length)];
            m_Block.SetColor(s_Skin, s_SkinTone * s_SkinTints[(int)Type] * Random.Range(0.85f, 1.1f));
            m_Block.SetColor(s_Shirt, s_Shirts[Random.Range(0, s_Shirts.Length)]);
            m_Block.SetColor(s_Pants, s_Trousers[Random.Range(0, s_Trousers.Length)]);
            m_Block.SetColor(s_Outline, IsBoss ? s_BossColor : Stats.color);
            m_Block.SetVector(s_Clip, s_NoClip);
            m_Block.SetFloat(s_Flash, 0f);
            m_Block.SetFloat(s_Dissolve, 0f);
            m_Block.SetFloat(s_Blood, 0f);
            var blood = GameSettings.ColorOf(settings.bloodColor);
            blood.a = Random.value;   // semilla: cada uno se mancha por un sitio
            m_Block.SetColor(s_BloodColor, blood);
            ShowBlock();
            gameObject.SetActive(true);
            if (!IsBoss) return;
            if (m_Bar == null) m_Bar = new GameObject("Vida del jefe").AddComponent<BossBar>();
            m_Bar.Show(this);
            Sfx.Play(Sound.BossRoar, position);
        }

        // ---------------------------------------------------------------- daño

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return;
            Health -= info.amount;
            m_Flash = 1f;
            Blood.Hit(info.point, info.direction, Health <= 0f);
            int gore = GameSettings.Instance.gore;
            m_Block.SetFloat(s_Blood, gore == 0 ? 0f : Mathf.Clamp01(1f - Health / MaxHealth) * (0.3f + 0.23f * gore));
            if (Health > 0f)
            {
                if (gore > 1) Blood.Bleed(torso.transform, transform.InverseTransformPoint(info.point), transform, 0.5f, 0.5f);
                if (!IsBoss) m_Animator.Hit();   // al jefe no lo frenan los golpes
                return;
            }
            if (gore > 1) TearApart(info, gore);
            Die(gore == 0);
            Killed?.Invoke(this, info);
        }

        /// <summary>Al morir: si el golpe da en la cabeza, revienta; si no, con el gore al máximo puede perder un brazo.</summary>
        void TearApart(DamageInfo info, int gore)
        {
            var flesh = renderers[0].sharedMaterial;
            bool headshot = Vector3.Distance(info.point, head.transform.position) < 0.28f * Height;
            if (headshot || (gore == 3 && Random.value < 0.3f))
            {
                var neck = head.transform.position;
                m_Animator.Lose(m_Animator.head);
                Blood.Chunks(neck, info.direction, gore == 3 ? 9 : 5, flesh);
                Blood.Bleed(m_Animator.torso, transform.InverseTransformPoint(neck), transform, 1.8f, 1.6f);
            }
            else
            {
                Blood.Chunks(info.point, info.direction, gore == 3 ? 6 : 3, flesh);
                Blood.Bleed(m_Animator.torso, transform.InverseTransformPoint(info.point), transform, 1.4f, 1f);
            }
            if (gore < 3 || Random.value > 0.6f) return;
            var arm = Random.value < 0.5f ? m_Animator.forearmL : m_Animator.forearmR;
            Blood.Limb(arm, info.direction, m_Block);
            m_Animator.Lose(arm);
            Blood.Bleed(arm, Vector3.zero, arm, 1.2f, 0.8f);
        }

        void Die(bool ash)
        {
            m_Ash = ash;
            m_Collider.enabled = false;   // los muertos no paran los disparos
            m_Agent.enabled = false;
            Enter(ZombieState.Dying);
        }

        void Finish()
        {
            Enter(ZombieState.Inactive);
            m_Agent.enabled = false;
            gameObject.SetActive(false);
            m_Finished(this);
        }

        // ---------------------------------------------------------------- comportamiento

        void Enter(ZombieState state)
        {
            if (State == ZombieState.Jumping && state != ZombieState.Jumping)
            {
                m_JumpFx.End();
                m_Block.SetColor(s_Outline, Stats.color);
                ShowBlock();
            }
            State = state;
            m_StateTime = 0f;
        }

        void Update()
        {
            m_StateTime += Time.deltaTime;
            if (m_Flash > 0f)
            {
                m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime * 6f);
                m_Block.SetFloat(s_Flash, m_Flash);
                ShowBlock();
            }
            if (Time.time > m_NextMoan && IsAlive)
            {
                m_NextMoan = Time.time + Random.Range(4f, 9f);
                Sfx.Play(Sound.Moan, transform.position + Vector3.up * Height, 0.6f, IsBoss ? 0.6f : Random.Range(0.85f, 1.2f));
            }

            switch (State)
            {
                case ZombieState.Rising when Progress >= 1f: StartWalking(); break;
                case ZombieState.Emerging: ComeOut(Progress); break;
                case ZombieState.Walking: Walk(); break;
                case ZombieState.Attacking: Attack(); break;
                case ZombieState.Climbing: Climb(); break;
                case ZombieState.Jumping: Jump(); break;
                case ZombieState.Hiding:
                    Turn(Player.FloorPosition - transform.position);
                    if (Time.time >= m_HideUntil) StartWalking();
                    break;
                case ZombieState.Dying: Fall(); break;
            }
        }

        void ComeOut(float t)
        {
            var position = Vector3.Lerp(m_EmergeFrom, m_EmergeTo, t);
            // Desde una ventana avanza a su altura y cae al suelo en el último tramo
            float fall = Mathf.InverseLerp(0.65f, 1f, t);
            position.y = Mathf.Lerp(m_EmergeFrom.y, m_EmergeTo.y, fall * fall);
            transform.position = position;
            if (t < 1f) return;
            m_Block.SetVector(s_Clip, s_NoClip);
            ShowBlock();
            StartWalking();
        }

        void StartWalking()
        {
            Enter(ZombieState.Walking);
            m_NextRoute = 0f;
            m_Closest = float.MaxValue;
            m_LastProgress = m_LastMove = Time.time;
            m_Checkpoint = transform.position;
            m_GoingToCross = m_GoingToHide = false;
            if (!RoomNavMesh.IsReady || !RoomNavMesh.TryNearest(transform.position, 0.6f, out var start)) return;
            m_Agent.enabled = true;
            m_Agent.Warp(start);
        }

        void Walk()
        {
            var settings = GameSettings.Instance;
            var toPlayer = Player.FloorPosition - transform.position;
            float distance = Flat(toPlayer).magnitude;
            Vector3 position;
            // Con una columna en medio aún no ha llegado: tiene que rodearla
            bool arrived = distance <= settings.zombieStopDistance && (!m_Agent.enabled || SeesPlayer());
            bool routeEnded = false;
            if (distance < m_Closest - 0.2f) (m_Closest, m_LastProgress) = (distance, Time.time);
            float step = Mathf.Min(0.25f, Speed * 0.35f * settings.zombieStuckSeconds);
            if (Flat(transform.position - m_Checkpoint).magnitude > step) (m_Checkpoint, m_LastMove) = (transform.position, Time.time);
            else if (m_Agent.enabled && Time.time - m_LastMove > settings.zombieStuckSeconds) Unstick();
            if (m_PassUntil > 0f && Time.time > m_PassUntil)
            {
                m_PassUntil = 0f;
                m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            }
            Trail();

            if (m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                if (Time.time >= m_NextRoute)
                {
                    m_NextRoute = Time.time + RouteSeconds;
                    Decide(distance);
                }
                m_Agent.speed = Speed * m_Animator.Gait;
                position = m_Agent.nextPosition;
                routeEnded = m_Agent.hasPath && !m_Agent.pathPending && m_Agent.remainingDistance < 0.15f;
                if (m_GoingToCross && Flat(m_Crossing.takeoff - position).magnitude < 0.2f)
                {
                    StartCrossing();
                    return;
                }
                if (m_GoingToHide)
                {
                    if (Flat(m_HideSpot - position).magnitude < 0.2f)
                    {
                        m_HideUntil = Time.time + settings.hideSeconds * Random.Range(0.7f, 1.3f);
                        m_Agent.enabled = false;
                        Enter(ZombieState.Hiding);
                        return;
                    }
                }
                // Los muebles no siempre dejan llegar más cerca
                else if (routeEnded && !arrived && !m_GoingToCross)
                {
                    if (distance <= settings.zombieAttackRange + OverFurniture) arrived = true;
                    else m_Agent.enabled = false;   // sin camino hasta el jugador: va sin ruta
                }
                Turn(m_Agent.desiredVelocity.sqrMagnitude > 0.01f ? m_Agent.desiredVelocity : toPlayer);
            }
            else
            {
                if (Time.time >= m_NextRoute)
                {
                    m_NextRoute = Time.time + RouteSeconds;
                    // En cuanto haya camino, vuelve a él
                    if (RoomNavMesh.IsReady && RoomNavMesh.TryNearest(transform.position, 0.4f, out var start) && RoomNavMesh.TryTarget(start, out _))
                    {
                        StartWalking();
                        return;
                    }
                    m_Detour = Time.time - m_LastProgress > LostSeconds ? 0f : FindDetour(toPlayer);
                }
                Turn(Quaternion.Euler(0f, m_Detour, 0f) * toPlayer);
                position = transform.position + transform.forward * (Speed * m_Animator.Gait * Time.deltaTime);
            }
            position.y = RoomModel.FloorY;
            transform.position = position;

            if (!arrived) return;
            Enter(ZombieState.Attacking);
            m_AsCloseAsPossible = routeEnded || !m_Agent.enabled;
            m_Reach = Mathf.Max(settings.zombieAttackRange, distance) + 0.1f;   // margen para no alternar andar y atacar
            m_NextAttack = settings.zombieAttackInterval * 0.5f;
            if (m_Agent.enabled && m_Agent.isOnNavMesh) m_Agent.ResetPath();
        }

        /// <summary>Nada alto entre el zombi y el jugador. Se comprueba unas pocas veces por segundo.</summary>
        bool SeesPlayer()
        {
            if (Time.time < m_NextSight) return m_Sees;
            m_NextSight = Time.time + RouteSeconds;
            var from = new Vector3(transform.position.x, RoomModel.FloorY + SightHeight, transform.position.z);
            var way = Flat(Player.FloorPosition - from);
            return m_Sees = way.magnitude < 0.2f || !RoomHit.TryCast(new Ray(from, way), way.magnitude - 0.1f, out _);
        }

        /// <summary>No avanza: deja de esquivar a los demás un momento, olvida el mueble que iba a cruzar y busca la ruta otra vez.</summary>
        void Unstick()
        {
            m_LastMove = Time.time;
            m_PassUntil = Time.time + PassSeconds;
            m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            m_GoingToCross = m_GoingToHide = false;
            m_NextCross = m_NextHide = Time.time + 4f;
            m_NextRoute = 0f;
            if (RoomNavMesh.TryNearest(transform.position, 0.6f, out var free)) m_Agent.Warp(free);
        }

        /// <summary>Sin ruta, giro (grados) respecto a la línea recta que lleva al primer rumbo despejado.</summary>
        float FindDetour(Vector3 toPlayer)
        {
            var way = Flat(toPlayer).normalized;
            float radius = GameSettings.Instance.zombieRadius;
            foreach (float angle in s_Detours)
            {
                var direction = Quaternion.Euler(0f, angle * m_Side, 0f) * way;
                var side = Vector3.Cross(Vector3.up, direction) * radius;
                var from = new Vector3(transform.position.x, RoomModel.FloorY, transform.position.z);
                if (RoomHit.TryCast(new Ray(from + Vector3.up * 0.4f, direction), 0.6f, out _) ||
                    RoomHit.TryCast(new Ray(from + Vector3.up + side, direction), 0.6f, out _) ||
                    RoomHit.TryCast(new Ray(from + Vector3.up - side, direction), 0.6f, out _)) continue;
                if (angle != 0f) m_Side *= Mathf.Sign(angle);   // sigue rodeando por el mismo lado
                return angle == 0f ? 0f : Mathf.Abs(angle) * m_Side;
            }
            return 0f;
        }

        /// <summary>Malherido, va dejando un rastro de sangre.</summary>
        void Trail()
        {
            if (GameSettings.Instance.gore < 2 || Health > MaxHealth * 0.65f) return;
            m_Trail += Speed * Time.deltaTime;
            if (m_Trail < TrailStep) return;
            m_Trail = 0f;
            Blood.Drip(transform.position + Vector3.up * 0.3f + Random.insideUnitSphere * 0.12f);
        }

        /// <summary>Elige a dónde va: a cruzar un mueble, a esconderse o hasta el jugador.</summary>
        void Decide(float distance)
        {
            var settings = GameSettings.Instance;
            if (m_GoingToHide && m_Agent.SetDestination(m_HideSpot)) return;
            if (TryGoHide(distance)) return;
            // Al llegar al borde ya no se puede volver a calcular el paso: mantiene el elegido un rato
            if (m_GoingToCross && Time.time < m_CrossUntil && m_Agent.SetDestination(m_Crossing.takeoff)) return;
            if (m_GoingToCross) m_NextCross = Time.time + 1.5f;

            m_GoingToCross = false;
            bool climbs = Type == ZombieType.Climber && !IsBoss, jumps = Type == ZombieType.Jumper && GameDirector.CanJump;
            if ((climbs || jumps) && Time.time >= m_NextCross &&
                FurniturePaths.TryCross(transform.position, Player.FloorPosition, climbs ? settings.climbMaxHeight : settings.jumpMaxHeight,
                                        climbs ? 10f : settings.jumpMaxWidth, out m_Crossing))
            {
                m_GoingToCross = true;
                m_CrossUntil = Time.time + 1f + 1.5f * Flat(m_Crossing.takeoff - transform.position).magnitude / Speed;
                m_Agent.SetDestination(m_Crossing.takeoff);
            }
            else if (RoomNavMesh.TryTarget(transform.position, out var target)) m_Agent.SetDestination(target);
            else m_Agent.enabled = false;   // encerrado: va sin ruta, esquivando lo que encuentre
        }

        /// <summary>Si el jugador lo mira desde media distancia, puede ir a agacharse detrás de un mueble.</summary>
        bool TryGoHide(float distance)
        {
            if (IsBoss || Type == ZombieType.Jumper || Time.time < m_NextHide || distance < HideNearest || distance > HideFarthest) return false;
            var eyes = Camera.main.transform;
            if (Vector3.Angle(eyes.forward, AimPoint(0) - eyes.position) > GazeDegrees) return false;
            m_NextHide = Time.time + 4f;
            if (Random.value >= GameSettings.Instance.hideChance) return false;
            if (!FurniturePaths.TryHide(transform.position, eyes.position, out m_HideSpot)) return false;
            m_NextHide = Time.time + 20f;
            m_GoingToHide = true;
            m_GoingToCross = false;
            m_Agent.SetDestination(m_HideSpot);
            return true;
        }

        // ---------------------------------------------------------------- por encima de los muebles

        void StartCrossing()
        {
            m_GoingToCross = false;
            m_NextCross = Time.time + 1.5f;
            m_Agent.enabled = false;
            m_Crossing.takeoff = transform.position;
            transform.rotation = Facing(m_Crossing.landing - m_Crossing.takeoff);
            if (Type == ZombieType.Climber)
            {
                var up = Vector3.up * m_Crossing.height;
                m_ClimbPath[0] = m_Crossing.takeoff + up;
                m_ClimbPath[1] = m_Crossing.edgeIn + up;
                m_ClimbPath[2] = m_Crossing.edgeOut + up;
                m_ClimbPath[3] = m_Crossing.landing;
                m_ClimbStep = 0;
                Enter(ZombieState.Climbing);
                return;
            }
            m_JumpSeconds = 0.55f + 0.16f * Vector3.Distance(m_Crossing.takeoff, m_Crossing.landing);
            if (m_JumpFx == null) m_JumpFx = JumpFx.Create(transform, m_Animator.forearmL, m_Animator.forearmR);
            m_JumpFx.Begin(m_Crossing.landing, Stats.color);
            Enter(ZombieState.Jumping);
            Sfx.Play(Sound.Growl, transform.position + Vector3.up, 0.7f, 1.9f);
        }

        void Climb()
        {
            float speed = m_ClimbStep == 2 ? Speed * m_Animator.Gait : GameSettings.Instance.climbSpeed;
            var goal = m_ClimbPath[m_ClimbStep];
            transform.position = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
            Turn(m_Crossing.landing - m_Crossing.takeoff);
            if ((transform.position - goal).sqrMagnitude > 0.0001f) return;
            if (++m_ClimbStep >= m_ClimbPath.Length) StartWalking();
        }

        void Jump()
        {
            float before = m_StateTime - Time.deltaTime, air = CrouchSeconds + m_JumpSeconds;
            m_JumpFx.Tick(JumpStage);
            if (m_StateTime <= CrouchSeconds)
            {
                // Avisa: el contorno late cada vez más deprisa
                float charge = m_StateTime / CrouchSeconds;
                m_Block.SetColor(s_Outline, Color.Lerp(Stats.color, Color.white, charge * (0.5f + 0.5f * Mathf.Sin(charge * charge * 30f))));
                ShowBlock();
            }
            else if (before <= CrouchSeconds)
            {
                m_Block.SetColor(s_Outline, Stats.color);
                ShowBlock();
                Sfx.Play(Sound.Jump, transform.position);
                Blood.Dust(m_Crossing.takeoff, 0.15f, 14);
            }
            if (before <= air && m_StateTime > air)
            {
                Sfx.Play(Sound.Land, m_Crossing.landing);
                Blood.Dust(m_Crossing.landing, 0.25f, 30);
            }
            float t = Mathf.Clamp01((m_StateTime - CrouchSeconds) / m_JumpSeconds);
            var position = Vector3.Lerp(m_Crossing.takeoff, m_Crossing.landing, t);
            // Sube y baja deprisa, para pasar el borde del mueble sin meterse en él
            float arc = 1f - Mathf.Pow(Mathf.Abs(2f * t - 1f), 3f);
            position.y = RoomModel.FloorY + arc * (m_Crossing.height + 0.2f);
            // y encima un arco más alto, si el techo lo permite
            position.y += Mathf.Sin(t * Mathf.PI) * Mathf.Clamp(RoomModel.CeilingHeight - Height * 0.85f - m_Crossing.height - 0.2f, 0f, 0.3f);
            transform.position = position;
            if (Progress >= 1f) StartWalking();
        }

        // ---------------------------------------------------------------- ataque y muerte

        void Attack()
        {
            var settings = GameSettings.Instance;
            var toPlayer = Player.FloorPosition - transform.position;
            Turn(toPlayer);
            if (Flat(toPlayer).magnitude > m_Reach || (!m_AsCloseAsPossible && !SeesPlayer()))
            {
                StartWalking();
                return;
            }
            if (m_StateTime < m_NextAttack || !Player.Instance.IsAlive || !GameDirector.IsRunning) return;
            m_NextAttack = m_StateTime + settings.zombieAttackInterval;
            m_Animator.Strike();
            Player.Instance.TakeDamage(new DamageInfo(settings.zombieDamage * (IsBoss ? settings.bossDamageFactor : Stats.damage),
                                                      Camera.main.transform.position, Flat(toPlayer).normalized));
        }

        void Fall()
        {
            if (m_Ash)
            {
                m_Block.SetFloat(s_Dissolve, Progress);
                ShowBlock();
            }
            // Si muere en el aire o encima de un mueble, cae sobre lo que haya debajo
            var position = transform.position;
            if (position.y > RoomModel.FloorY + 0.01f)
            {
                position.y = Mathf.MoveTowards(position.y, FurniturePaths.GroundBelow(position), Time.deltaTime * 4f);
                transform.position = position;
            }
            if (Progress >= 1f) Finish();
        }

        // ---------------------------------------------------------------- ayudas

        void Turn(Vector3 direction) => transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Facing(direction), GameSettings.Instance.zombieTurnSpeed * Time.deltaTime);

        Quaternion Facing(Vector3 direction)
        {
            direction = Flat(direction);
            return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : transform.rotation;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void ShowBlock()
        {
            foreach (var part in renderers) part.SetPropertyBlock(m_Block);
        }
    }
}
