using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// El jugador: vida, viñeta roja al recibir daño, muerte y reaparición. Su posición es la de la cabeza.
    /// Junto a la muñeca izquierda se ven la vida y los zombis eliminados.
    /// </summary>
    public class Player : MonoBehaviour, IDamageable
    {
        public Material vignetteMaterial;
        public StatusPanel panel;

        static readonly int s_Strength = Shader.PropertyToID("_Strength");

        TextMesh m_Wrist;
        Material m_Vignette;
        float m_Hurt, m_RespawnAt;

        public static Player Instance { get; private set; }
        /// <summary>Se puede disparar y salen zombis: vivo y sin el menú abierto.</summary>
        public static bool IsPlaying => Instance != null && Instance.IsAlive && Time.timeScale > 0f;

        public float Health { get; private set; }
        public bool IsAlive => Health > 0f;
        public int Kills { get; set; }

        /// <summary>Posición de la cabeza a la altura del suelo.</summary>
        public static Vector3 FloorPosition
        {
            get
            {
                var head = Camera.main.transform.position;
                return new Vector3(head.x, RoomModel.FloorY, head.z);
            }
        }

        void Awake()
        {
            Instance = this;
            Health = GameSettings.Instance.playerHealth;
            m_Vignette = new Material(vignetteMaterial);
            CreateVignette();
            m_Wrist = WorldText.Create("Vida en la muñeca", transform, 0.018f);
        }

        void OnDestroy() => Destroy(m_Vignette);

        // El shader ocupa toda la vista de cada ojo; la malla solo aporta las cuatro esquinas
        void CreateVignette()
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
                bounds = new Bounds(Vector3.zero, Vector3.one * 10000f)
            };
            var view = new GameObject("Viñeta");
            view.transform.SetParent(transform, false);
            view.AddComponent<MeshFilter>().mesh = mesh;
            view.AddComponent<MeshRenderer>().sharedMaterial = m_Vignette;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive || info.amount <= 0f) return;
            Health = Mathf.Max(0f, Health - info.amount);
            m_Hurt = 0.8f;
            if (IsAlive)
            {
                Sfx.Play(Sfx.Hurt, Camera.main.transform.position);
                return;
            }
            m_RespawnAt = Time.time + GameSettings.Instance.respawnSeconds;
            Sfx.Play(Sfx.Death, Camera.main.transform.position);
            Zombie.RemoveAll();
            panel.Show($"HAS MUERTO\nZombis eliminados: {Kills}\nReapareces en {GameSettings.Instance.respawnSeconds:0} s", true);
        }

        /// <summary>Vida completa, contador a cero y sala sin zombis.</summary>
        public void Restart()
        {
            Health = GameSettings.Instance.playerHealth;
            Kills = 0;
            m_Hurt = 0f;
            Zombie.RemoveAll();
            panel.HideAfter(0f);
            Sfx.Play(Sfx.Respawn, Camera.main.transform.position);
        }

        void Update()
        {
            if (!IsAlive && Time.time >= m_RespawnAt) Restart();

            m_Hurt = Mathf.MoveTowards(m_Hurt, 0f, Time.deltaTime * 1.5f);
            // Con poca vida queda un borde rojo fijo
            float low = Mathf.InverseLerp(0.5f, 0f, Health / GameSettings.Instance.playerHealth) * 0.6f;
            m_Vignette.SetFloat(s_Strength, IsAlive ? Mathf.Max(m_Hurt, low) : 1.4f);
        }

        void LateUpdate()
        {
            var hand = Hand.Left;
            bool show = hand.State.tracked && RoomModel.IsReady;
            m_Wrist.gameObject.SetActive(show);
            if (!show) return;
            m_Wrist.text = $"Vida {Health:0}\nEliminados {Kills}";
            m_Wrist.color = Health > GameSettings.Instance.playerHealth * 0.3f ? Color.white : Color.red;
            m_Wrist.transform.position = hand.State.wrist + Vector3.up * 0.09f;
            WorldText.Face(m_Wrist.transform, Camera.main.transform.position);
        }
    }
}
