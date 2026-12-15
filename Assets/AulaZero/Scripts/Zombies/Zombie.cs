using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace AulaZero
{
    public enum ZombieState { Inactive, Rising, Emerging, Walking, Attacking, Dying }

    /// <summary>
    /// Zombi base: sale de un portal (o se levanta del suelo), va hasta el jugador rodeando los muebles, le pega de
    /// cerca, recibe daño y muere. Lo crea y lo reutiliza ZombieSpawner.
    /// </summary>
    [RequireComponent(typeof(ZombieAnimator), typeof(CapsuleCollider), typeof(NavMeshAgent))]
    public class Zombie : MonoBehaviour, IDamageable
    {
        const float ModelHeight = 1.6f;      // altura de las mallas con escala 1
        const float RouteSeconds = 0.3f;     // cada cuánto se recalcula la ruta
        const float OverFurniture = 0.6f;    // lo que se estira si un mueble no le deja acercarse más
        const float InsideDistance = 0.45f;  // lo que empieza por detrás de la pared al salir de un portal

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
        static readonly Vector4 s_NoClip = new(0f, 0f, 0f, 1f);

        static readonly Color s_SkinTone = new(0.45f, 0.62f, 0.38f);
        static readonly Color[] s_Shirts =
        {
            new(0.45f, 0.35f, 0.32f), new(0.27f, 0.34f, 0.50f), new(0.50f, 0.46f, 0.38f),
            new(0.53f, 0.19f, 0.19f), new(0.24f, 0.24f, 0.26f), new(0.35f, 0.43f, 0.29f),
        };
        static readonly Color[] s_Trousers =
        {
            new(0.21f, 0.27f, 0.43f), new(0.35f, 0.28f, 0.20f), new(0.27f, 0.27f, 0.27f), new(0.27f, 0.30f, 0.20f),
        };

        static readonly List<Zombie> s_Active = new();

        ZombieAnimator m_Animator;
        CapsuleCollider m_Collider;
        NavMeshAgent m_Agent;
        MaterialPropertyBlock m_Block;
        Action<Zombie> m_Finished;
        float m_StateTime, m_SpeedFactor, m_Flash, m_NextRoute, m_NextAttack, m_Reach;
        Vector3 m_EmergeFrom, m_EmergeTo;

        /// <summary>Zombis en la sala, también los que están muriendo.</summary>
        public static IReadOnlyList<Zombie> Active => s_Active;

        public ZombieState State { get; private set; }
        public float Health { get; private set; }
        /// <summary>Altura en metros.</summary>
        public float Height { get; private set; }
        public bool IsAlive => State is not (ZombieState.Inactive or ZombieState.Dying);
        /// <summary>De 0 a 1 al levantarse, salir del portal o morir.</summary>
        public float Progress => Mathf.Clamp01(m_StateTime / (State switch
        {
            ZombieState.Dying => GameSettings.Instance.zombieDeathSeconds,
            ZombieState.Emerging => Vector3.Distance(m_EmergeFrom, m_EmergeTo) / Speed,
            _ => GameSettings.Instance.zombieRiseSeconds,
        }));
        float Speed => GameSettings.Instance.zombieSpeed * m_SpeedFactor;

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

        /// <summary>Los retira a todos sin sangre ni contar como eliminados.</summary>
        public static void RemoveAll()
        {
            for (int i = s_Active.Count - 1; i >= 0; i--) s_Active[i].Finish();
        }

        // ---------------------------------------------------------------- aparición

        /// <summary>Se levanta del suelo. finished se llama cuando ya se puede volver a usar.</summary>
        public void Rise(Vector3 position, Action<Zombie> finished)
        {
            Prepare(position, finished);
            transform.rotation = Facing(Player.FloorPosition - position);
            Enter(ZombieState.Rising);
            m_Animator.Restart();
        }

        /// <summary>Sale por un hueco de la pared: lo que aún está detrás del plano de la pared no se ve.</summary>
        public void Emerge(Vector3 wallPoint, Vector3 normal, Vector3 exit, Action<Zombie> finished)
        {
            m_EmergeFrom = wallPoint - normal * InsideDistance;
            m_EmergeTo = exit;
            Prepare(m_EmergeFrom, finished);
            transform.rotation = Facing(normal);
            m_Block.SetVector(s_Clip, new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, wallPoint)));
            ShowBlock();
            Enter(ZombieState.Emerging);
            m_Animator.Restart();
        }

        void Prepare(Vector3 position, Action<Zombie> finished)
        {
            var settings = GameSettings.Instance;
            m_Finished = finished;
            Health = settings.zombieHealth;
            Height = HeightFor(RoomModel.CeilingHeight) * Random.Range(0.94f, 1.06f);
            m_SpeedFactor = Random.Range(0.9f, 1.12f);
            m_Flash = 0f;
            m_Agent.enabled = false;
            m_Collider.enabled = true;
            transform.localScale = Vector3.one * (Height / ModelHeight);
            transform.position = position;

            head.sharedMesh = heads[Random.Range(0, heads.Length)];
            torso.sharedMesh = torsos[Random.Range(0, torsos.Length)];
            m_Block.SetColor(s_Skin, s_SkinTone * Random.Range(0.85f, 1.1f));
            m_Block.SetColor(s_Shirt, s_Shirts[Random.Range(0, s_Shirts.Length)]);
            m_Block.SetColor(s_Pants, s_Trousers[Random.Range(0, s_Trousers.Length)]);
            m_Block.SetVector(s_Clip, s_NoClip);
            m_Block.SetFloat(s_Flash, 0f);
            ShowBlock();
            gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- daño

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return;
            Health -= info.amount;
            m_Flash = 1f;
            Blood.Hit(info.point, info.direction, Health <= 0f);
            if (Health > 0f)
            {
                m_Animator.Hit();
                return;
            }
            Player.Instance.Kills++;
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

            switch (State)
            {
                case ZombieState.Rising when Progress >= 1f:
                    StartWalking();
                    break;
                case ZombieState.Emerging:
                    ComeOut(Progress);
                    break;
                case ZombieState.Walking:
                    Walk();
                    break;
                case ZombieState.Attacking:
                    Attack();
                    break;
                case ZombieState.Dying when Progress >= 1f:
                    Finish();
                    break;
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
            bool arrived = distance <= settings.zombieStopDistance;

            if (m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                if (Time.time >= m_NextRoute)
                {
                    m_NextRoute = Time.time + RouteSeconds;
                    if (RoomNavMesh.TryNearest(Player.FloorPosition, 2f, out var target)) m_Agent.SetDestination(target);
                }
                m_Agent.speed = Speed * m_Animator.Gait;
                position = m_Agent.nextPosition;
                // Los muebles no siempre dejan llegar más cerca
                bool routeEnded = m_Agent.hasPath && !m_Agent.pathPending && m_Agent.remainingDistance < 0.15f;
                if (routeEnded && !arrived)
                {
                    if (distance <= settings.zombieAttackRange + OverFurniture) arrived = true;
                    else m_Agent.enabled = false;   // sin camino hasta el jugador: va derecho
                }
                Turn(m_Agent.desiredVelocity.sqrMagnitude > 0.01f ? m_Agent.desiredVelocity : toPlayer);
            }
            else
            {
                Turn(toPlayer);
                position = transform.position + transform.forward * (Speed * m_Animator.Gait * Time.deltaTime);
            }
            position.y = RoomModel.FloorY;
            transform.position = position;

            if (!arrived) return;
            Enter(ZombieState.Attacking);
            m_Reach = Mathf.Max(settings.zombieAttackRange, distance) + 0.1f;   // margen para no alternar andar y atacar
            m_NextAttack = settings.zombieAttackInterval * 0.5f;
            if (m_Agent.enabled && m_Agent.isOnNavMesh) m_Agent.ResetPath();
        }

        void Attack()
        {
            var settings = GameSettings.Instance;
            var toPlayer = Player.FloorPosition - transform.position;
            Turn(toPlayer);
            if (Flat(toPlayer).magnitude > m_Reach)
            {
                StartWalking();
                return;
            }
            if (m_StateTime < m_NextAttack || !Player.Instance.IsAlive) return;
            m_NextAttack = m_StateTime + settings.zombieAttackInterval;
            m_Animator.Strike();
            Player.Instance.TakeDamage(new DamageInfo(settings.zombieDamage, Camera.main.transform.position, Flat(toPlayer).normalized));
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
