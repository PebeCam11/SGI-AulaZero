using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AulaZero
{
    public enum ZombieState { Inactive, Rising, Walking, Reaching, Dying }

    /// <summary>
    /// Zombi base: se levanta del suelo, camina en línea recta hacia el jugador, recibe daño y muere.
    /// Lo crea y lo reutiliza ZombieSpawner.
    /// </summary>
    [RequireComponent(typeof(ZombieAnimator), typeof(CapsuleCollider))]
    public class Zombie : MonoBehaviour, IDamageable
    {
        const float ModelHeight = 1.6f;   // altura de las mallas con escala 1

        [Header("Aspecto")]
        public Renderer[] bodyRenderers;
        public MeshFilter head;
        public MeshFilter torso;
        public Mesh[] heads;
        public Mesh[] torsos;

        static readonly int s_Skin = Shader.PropertyToID("_SkinColor");
        static readonly int s_Shirt = Shader.PropertyToID("_ShirtColor");
        static readonly int s_Pants = Shader.PropertyToID("_PantsColor");
        static readonly int s_Flash = Shader.PropertyToID("_Flash");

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
        MaterialPropertyBlock m_Block;
        Action<Zombie> m_Finished;
        float m_StateTime, m_Speed, m_FlashLeft;

        public ZombieState State { get; private set; }
        public float Health { get; private set; }
        /// <summary>Altura en metros.</summary>
        public float Height { get; private set; }
        public bool IsAlive => State is ZombieState.Rising or ZombieState.Walking or ZombieState.Reaching;
        /// <summary>De 0 a 1, al levantarse o al morir.</summary>
        public float Progress => Mathf.Clamp01(m_StateTime / (State == ZombieState.Dying
            ? GameSettings.Instance.zombieDeathSeconds : GameSettings.Instance.zombieRiseSeconds));

        void Awake()
        {
            m_Animator = GetComponent<ZombieAnimator>();
            m_Collider = GetComponent<CapsuleCollider>();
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

        /// <summary>Lo pone en juego, nuevo o reutilizado. finished se llama cuando ya se puede volver a usar.</summary>
        public void Activate(Vector3 position, Action<Zombie> finished)
        {
            var settings = GameSettings.Instance;
            m_Finished = finished;
            Health = settings.zombieHealth;
            Height = HeightFor(RoomModel.CeilingHeight) * Random.Range(0.94f, 1.06f);
            m_Speed = settings.zombieSpeed * Random.Range(0.9f, 1.12f);
            m_FlashLeft = 0f;
            m_Collider.enabled = true;
            transform.localScale = Vector3.one * (Height / ModelHeight);
            transform.position = position;
            transform.rotation = FacingPlayer();

            head.sharedMesh = heads[Random.Range(0, heads.Length)];
            torso.sharedMesh = torsos[Random.Range(0, torsos.Length)];
            m_Block.SetColor(s_Skin, s_SkinTone * Random.Range(0.85f, 1.1f));
            m_Block.SetColor(s_Shirt, s_Shirts[Random.Range(0, s_Shirts.Length)]);
            m_Block.SetColor(s_Pants, s_Trousers[Random.Range(0, s_Trousers.Length)]);
            ShowFlash(0f);

            gameObject.SetActive(true);
            Enter(ZombieState.Rising);
            m_Animator.Restart();
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return;
            Health -= info.amount;
            m_FlashLeft = 1f;
            if (Health > 0f)
            {
                m_Animator.Hit();
                return;
            }
            m_Collider.enabled = false;   // los muertos no paran los disparos
            Enter(ZombieState.Dying);
        }

        void Enter(ZombieState state)
        {
            State = state;
            m_StateTime = 0f;
        }

        void Update()
        {
            m_StateTime += Time.deltaTime;
            if (m_FlashLeft > 0f) ShowFlash(m_FlashLeft = Mathf.MoveTowards(m_FlashLeft, 0f, Time.deltaTime * 6f));

            switch (State)
            {
                case ZombieState.Rising when Progress >= 1f:
                    Enter(ZombieState.Walking);
                    break;
                case ZombieState.Walking:
                case ZombieState.Reaching:
                    Approach();
                    break;
                case ZombieState.Dying when Progress >= 1f:
                    Enter(ZombieState.Inactive);
                    gameObject.SetActive(false);
                    m_Finished(this);
                    break;
            }
        }

        void Approach()
        {
            var settings = GameSettings.Instance;
            // Margen para no alternar entre andar y parar justo en el límite
            float limit = settings.zombieStopDistance + (State == ZombieState.Reaching ? 0.2f : 0f);
            var wanted = ToPlayer().magnitude > limit ? ZombieState.Walking : ZombieState.Reaching;
            if (wanted != State) Enter(wanted);

            transform.rotation = Quaternion.RotateTowards(transform.rotation, FacingPlayer(), settings.zombieTurnSpeed * Time.deltaTime);
            var velocity = Separation() * m_Speed;
            if (State == ZombieState.Walking) velocity += transform.forward * (m_Speed * m_Animator.Gait);
            var position = transform.position + velocity * Time.deltaTime;
            position.y = RoomModel.FloorY;
            transform.position = position;
        }

        /// <summary>Empuje para no quedar encima de otros zombis.</summary>
        Vector3 Separation()
        {
            float radius = GameSettings.Instance.zombieSeparation;
            var push = Vector3.zero;
            foreach (var other in s_Active)
            {
                if (other == this || !other.IsAlive) continue;
                var away = Flat(transform.position - other.transform.position);
                float distance = away.magnitude;
                if (distance < radius && distance > 0.001f) push += away / distance * (1f - distance / radius);
            }
            return Vector3.ClampMagnitude(push, 1f);
        }

        Vector3 ToPlayer() => Flat(Camera.main.transform.position - transform.position);

        Quaternion FacingPlayer()
        {
            var direction = ToPlayer();
            return direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : transform.rotation;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void ShowFlash(float amount)
        {
            m_Block.SetFloat(s_Flash, amount);
            foreach (var body in bodyRenderers) body.SetPropertyBlock(m_Block);
        }
    }
}
