using System;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// El jugador: vida que se recupera sola, borde rojo del lado del que viene cada golpe, muerte y reaparición. Su posición es la de la
    /// cabeza. Junto a la muñeca izquierda se ven la vida, el escudo y la carga del ataque definitivo.
    /// </summary>
    public class Player : MonoBehaviour, IDamageable
    {
        public Material vignetteMaterial;

        static readonly int s_Strength = Shader.PropertyToID("_Strength"), s_Hit = Shader.PropertyToID("_Hit");

        Transform m_Wrist;
        Gauge m_HealthBar, m_ShieldBar, m_UltimateBar;
        Material m_Vignette;
        float m_Hurt, m_LastDamage;
        Vector3 m_HurtFrom = Vector3.forward;   // hacia quien ha dado el último golpe

        public static Player Instance { get; private set; }
        /// <summary>Se puede disparar: hay partida, sin pausa y con vida.</summary>
        public static bool IsPlaying => Instance != null && Instance.IsAlive && GameDirector.IsRunning && Time.timeScale > 0f;

        public event Action Died;
        /// <summary>Un golpe ha quitado vida. DamageInfo.direction va de quien lo da al jugador.</summary>
        public event Action<DamageInfo> Hurt;

        public float Health { get; private set; }
        public bool IsAlive => Health > 0f;
        public float HealthShare => Health / GameSettings.Instance.playerHealth;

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
            m_Wrist = new GameObject("Barras de la muñeca").transform;
            m_Wrist.SetParent(transform, false);
            m_HealthBar = new Gauge("Vida", m_Wrist, 0.016f);
            m_ShieldBar = new Gauge("Escudo", m_Wrist, 0f);
            m_UltimateBar = new Gauge("Definitivo", m_Wrist, -0.016f);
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
            if (!IsAlive || info.amount <= 0f || Shield.Instance.TryBlock(info.direction)) return;
            Health = Mathf.Max(0f, Health - info.amount);
            m_Hurt = 1f;
            m_LastDamage = Time.time;
            m_HurtFrom = -info.direction;
            // Se oye del lado del que viene
            if (IsAlive) Sfx.Play(Sound.Hurt, Camera.main.transform.position + m_HurtFrom * 0.7f);
            else Sfx.PlayUi(Sound.Death);
            Hurt?.Invoke(info);
            if (!IsAlive) Died?.Invoke();
        }

        /// <summary>Grados hacia la derecha desde la mirada hasta una dirección: 0 delante, ±180 detrás.</summary>
        public static float SideOf(Vector3 direction) => Vector3.SignedAngle(
            Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up), Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);

        /// <summary>Recupera una parte de la vida total. Devuelve los puntos que ha ganado.</summary>
        public float Heal(float share)
        {
            if (!IsAlive) return 0f;
            float before = Health, full = GameSettings.Instance.playerHealth;
            Health = Mathf.Min(full, Health + full * share);
            return Health - before;
        }

        /// <summary>Vida completa.</summary>
        public void Revive()
        {
            Health = GameSettings.Instance.playerHealth;
            m_Hurt = 0f;
            Shield.Instance.Refill();
        }

        void Update()
        {
            var settings = GameSettings.Instance;
            if (IsAlive && Time.time - m_LastDamage > settings.regenDelay)
                Health = Mathf.Min(settings.playerHealth, Health + settings.regenPerSecond * Time.deltaTime);

            m_Hurt = Mathf.MoveTowards(m_Hurt, 0f, Time.deltaTime * 1.1f);
            // Con poca vida queda un borde rojo que late
            float low = Mathf.InverseLerp(0.4f, 0f, HealthShare) * (0.45f + 0.15f * Mathf.Sin(Time.time * 6f));
            // El golpe solo enciende el borde de su lado: arriba, delante; abajo, detrás
            float side = SideOf(m_HurtFrom) * Mathf.Deg2Rad;
            m_Vignette.SetVector(s_Hit, new Vector4(Mathf.Sin(side), Mathf.Cos(side), IsAlive ? m_Hurt : 0f));
            m_Vignette.SetFloat(s_Strength, IsAlive ? low : GameDirector.IsRunning ? 1.4f : 0.5f);
        }

        void LateUpdate()
        {
            var hand = Hand.Left;
            bool show = hand.State.tracked && GameDirector.IsRunning && !GameMenu.IsOpen;
            m_Wrist.gameObject.SetActive(show);
            if (!show) return;
            m_HealthBar.Set(HealthShare, HealthShare > 0.3f ? new Color(0.3f, 0.9f, 0.4f) : Color.red);
            m_ShieldBar.Set(Shield.Instance.Energy, new Color(0.4f, 0.75f, 1f));
            bool ready = Ultimate.Instance.IsReady;
            m_UltimateBar.Set(Ultimate.Instance.Charge, ready && Mathf.Repeat(Time.time * 2f, 1f) < 0.5f ? Color.white : new Color(1f, 0.75f, 0.2f));
            m_Wrist.position = hand.State.wrist + Vector3.up * 0.09f;
            WorldText.Face(m_Wrist, Camera.main.transform.position);
        }

        /// <summary>Barra con nombre.</summary>
        class Gauge
        {
            const float Width = 0.07f, Thickness = 0.009f;
            readonly Transform m_Fill;
            readonly Material m_Material;
            readonly float m_Y;

            public Gauge(string name, Transform parent, float y)
            {
                m_Y = y;
                var label = WorldText.Create(name, parent, 0.011f);
                label.text = name;
                label.anchor = TextAnchor.MiddleRight;
                label.transform.localPosition = new Vector3(-0.005f, y, 0f);
                var back = WorldText.CreateBackground("Fondo", parent, new Color(0f, 0f, 0f, 0.7f), 1).transform;
                back.localPosition = new Vector3(Width * 0.5f, y, 0f);
                back.localScale = new Vector3(Width + 0.003f, Thickness + 0.003f, 1f);
                var fill = WorldText.CreateBackground("Barra", parent, Color.white, 2);
                (m_Fill, m_Material) = (fill.transform, fill.sharedMaterial);
            }

            public void Set(float share, Color color)
            {
                m_Fill.localScale = new Vector3(Width * share, Thickness, 1f);
                m_Fill.localPosition = new Vector3(Width * share * 0.5f, m_Y, 0f);
                m_Material.color = color;
            }
        }
    }
}
