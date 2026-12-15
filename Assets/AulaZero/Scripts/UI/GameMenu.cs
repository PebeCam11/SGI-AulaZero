using System;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Menú de la muñeca: se abre al mirarse la palma izquierda (no con el puño) y se pulsa con un pellizco de la mano
    /// derecha. Se cierra solo, poco después de girar la muñeca. Cinco pestañas: Modo, Zombis, Gore, Poderes y Depurar;
    /// cada opción cambia GameSettings y dura hasta salir de Play.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GameMenu : MonoBehaviour
    {
        const float Width = 0.32f, RowHeight = 0.027f, ButtonHeight = 0.023f, Padding = 0.012f, TabHeight = 0.03f;
        const int Rows = 10;
        const float Height = TabHeight + Rows * RowHeight + Padding * 3f;
        const float AboveHand = 0.05f;
        const float StayFace = 0.35f;        // abierto, basta con que la palma mire más o menos a la cara
        const float PinchWaitSeconds = 0.5f; // si la derecha está pulsando, espera esto más antes de cerrarse

        static readonly string[] s_Tabs = { "Modo", "Zombis", "Gore", "Poderes", "Depurar" };
        static float s_BlockedUntil;

        public GameDirector director;
        public PortalManager portals;
        public Blood blood;

        readonly Transform[] m_Pages = new Transform[s_Tabs.Length];
        UiPanel m_Panel;
        Transform m_Page;
        int m_Tab;
        float m_RowY, m_PalmTime, m_AwayTime;

        public static bool IsOpen { get; private set; }
        /// <summary>Con el menú abierto o recién cerrado, los gestos no son poderes.</summary>
        public static bool BlocksPowers => IsOpen || Time.unscaledTime < s_BlockedUntil;
        public UiPanel Panel => m_Panel;

        /// <summary>También después de elegir en otro panel: el pellizco no debe hacer nada más.</summary>
        public static void BlockPowers() => s_BlockedUntil = Time.unscaledTime + GameSettings.Instance.powersAfterMenuSeconds;

        void Awake()
        {
            IsOpen = false;
            s_BlockedUntil = 0f;
        }

        void OnDisable()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            // Lo cambiado en el menú vale para esta partida: no debe quedarse en el asset
            GameSettings.Instance.RestoreDefaults();
        }

        // ---------------------------------------------------------------- contenido

        void Build()
        {
            var settings = GameSettings.Instance;
            m_Panel = new UiPanel("Panel del menú", transform, new Vector2(Width, Height), 20);
            float tabWidth = (Width - Padding * 2f) / s_Tabs.Length;
            for (int i = 0; i < s_Tabs.Length; i++)
            {
                int tab = i;
                var rect = new Rect(-Width * 0.5f + Padding + tabWidth * i + 0.0015f, Height * 0.5f - Padding - TabHeight, tabWidth - 0.003f, TabHeight);
                m_Panel.AddButton(m_Panel.Root, rect, s_Tabs[i], () => ShowTab(tab), null, () => m_Tab == tab);
                m_Pages[i] = new GameObject($"Página {s_Tabs[i]}").transform;
                m_Pages[i].SetParent(m_Panel.Root, false);
            }

            StartPage(0);
            Choice("Partida", () => GameDirector.IsRunning ? "En marcha · Parar" : "Empezar", director.ToggleGame);
            Choice("Modo de juego", () => settings.gameMode == GameMode.Waves ? "Oleadas" : "Libre",
                () => director.SetMode(settings.gameMode == GameMode.Waves ? GameMode.Free : GameMode.Waves));
            Number("Duración de la oleada (s)", () => settings.waveSeconds, v => settings.waveSeconds = v, 10f, 10f, 180f, "0");
            Number("Descanso (s)", () => settings.restSeconds, v => settings.restSeconds = v, 2f, 2f, 60f, "0");
            Number("Dificultad inicial", () => settings.startDifficulty, v => settings.startDifficulty = Mathf.RoundToInt(v), 1f, 1f, 10f, "0");
            Number("Volumen (%)", () => settings.volume * 100f, v => settings.volume = v / 100f, 10f, 0f, 100f, "0");
            Choice("Pausa", () => GameDirector.IsPaused ? "Seguir" : "Pausar", () => director.SetPaused(!GameDirector.IsPaused));
            Buttons(("Reiniciar partida", director.Restart), ("Valores iniciales", () =>
            {
                var mode = settings.gameMode;   // restaurarlo a media partida cambiaría de modo
                settings.RestoreDefaults();
                settings.gameMode = mode;
            }));

            StartPage(1);
            for (int i = 0; i < settings.zombieTypes.Length; i++)
            {
                // El array cambia al restaurar los valores: se consulta cada vez
                int type = i;
                Choice(settings.zombieTypes[i].name, () => settings.zombieTypes[type].active ? "Aparece" : "No aparece",
                    () => settings.zombieTypes[type].active = !settings.zombieTypes[type].active);
            }
            Number("Zombis a la vez", () => settings.maxZombies, v => settings.maxZombies = Mathf.RoundToInt(v), 1f, 1f, 12f, "0");
            Number("Segundos entre zombis", () => settings.zombieInterval, v => settings.zombieInterval = v, 0.5f, 0.5f, 15f, "0.0");
            Number("Velocidad (m/s)", () => settings.zombieSpeed, v => settings.zombieSpeed = v, 0.1f, 0.2f, 2f, "0.0");
            Number("Tamaño (% del techo)", () => settings.zombieCeilingRatio * 100f, v => settings.zombieCeilingRatio = v / 100f, 5f, 30f, 80f, "0");
            Number("Daño", () => settings.zombieDamage, v => settings.zombieDamage = v, 5f, 0f, 50f, "0");
            Buttons(("Jefe final", director.CallBoss), ("Eliminar todos", () => Zombie.RemoveAll(true)));

            StartPage(2);
            Number("Nivel de gore", () => settings.gore, v => settings.gore = Mathf.RoundToInt(v), 1f, 0f, 3f, "0");
            Note(() => settings.gore switch
            {
                0 => "Sin sangre: se deshacen en ceniza",
                1 => "Pocas gotas; las manchas se borran solas",
                2 => "Salpicaduras; se limpia en cada oleada",
                _ => "Chorros, charcos y manchas permanentes"
            });
            Choice("Color de la sangre", () => settings.bloodColor switch
            {
                BloodColor.Green => "Verde", BloodColor.Purple => "Morada", _ => "Roja"
            }, () => settings.bloodColor = (BloodColor)(((int)settings.bloodColor + 1) % 3));
            Number("Máximo de manchas", () => settings.maxStains, v => settings.maxStains = Mathf.RoundToInt(v), 20f, 20f, 200f, "0");
            Number("Goteo del techo (s)", () => settings.ceilingDripSeconds, v => settings.ceilingDripSeconds = v, 5f, 0f, 60f, "0");
            Buttons(("Limpiar la sala", blood.Clear));

            StartPage(3);
            Choice("Color de la energía", () => settings.powerColor switch
            {
                PowerColor.Red => "Roja", PowerColor.Purple => "Morada", PowerColor.Green => "Verde", PowerColor.Gold => "Dorada", _ => "Azul"
            }, () => settings.powerColor = (PowerColor)(((int)settings.powerColor + 1) % 5));
            Choice("Disparo", () => settings.autoFire ? "Automático" : "Con el pulgar", () => settings.autoFire = !settings.autoFire);
            Number("Ayuda al apuntar (°)", () => settings.aimAssistDegrees, v => settings.aimAssistDegrees = v, 2f, 0f, 20f, "0");
            Number("Daño del disparo", () => settings.shotDamage, v => settings.shotDamage = v, 5f, 5f, 200f, "0");
            Number("Carga del rayo (s)", () => settings.beamChargeSeconds, v => settings.beamChargeSeconds = v, 0.2f, 0.4f, 4f, "0.0");
            Number("Empuje del rayo (m/s)", () => settings.beamPushSpeed, v => settings.beamPushSpeed = v, 0.1f, 0.3f, 2f, "0.0");
            Number("Duración del escudo (s)", () => settings.shieldSeconds, v => settings.shieldSeconds = v, 1f, 1f, 30f, "0");
            Number("Definitivo: zombis", () => settings.ultimateKills, v => settings.ultimateKills = Mathf.RoundToInt(v), 1f, 1f, 50f, "0");
            Buttons(("Cargar el definitivo", () => Ultimate.Instance.Add(1f)));

            StartPage(4);
            Choice("Malla del aula", () => settings.roomView switch
            {
                RoomViewMode.Hidden => "Oculta", RoomViewMode.Soft => "Suave", RoomViewMode.Labels => "Con nombres", _ => "Completa"
            }, () => settings.roomView = (RoomViewMode)(((int)settings.roomView + 1) % 4));
            Choice("Lo real tapa", () => settings.occlusion switch
            {
                OcclusionMode.None => "Nada", OcclusionMode.Room => "La sala", _ => "Sala y manos"
            }, () => settings.occlusion = (OcclusionMode)(((int)settings.occlusion + 1) % 3));
            Choice("Silueta tras los muebles", () => settings.hiddenSilhouette > 0f ? "Sí" : "No",
                () => settings.hiddenSilhouette = settings.hiddenSilhouette > 0f ? 0f : 0.55f);
            Choice("Ver postura de las manos", () => settings.showHandPose ? "Sí" : "No", () => settings.showHandPose = !settings.showHandPose);
            Choice("Ver rendimiento", () => settings.showPerformance ? "Sí" : "No", () => settings.showPerformance = !settings.showPerformance);
            Choice("Ahorro automático", () => settings.adaptivePerformance ? "Sí" : "No", () => settings.adaptivePerformance = !settings.adaptivePerformance);
            Choice("Portales", () => portals.AreOpen ? "Abiertos" : "Cerrados", () => portals.SetOpen(!portals.AreOpen));
            Buttons(("Quitar los colocados", portals.RemovePlaced));
            ShowTab(0);
        }

        void ShowTab(int tab)
        {
            m_Tab = tab;
            for (int i = 0; i < m_Pages.Length; i++) m_Pages[i].gameObject.SetActive(i == tab);
        }

        // ---------------------------------------------------------------- filas

        void StartPage(int tab)
        {
            m_Page = m_Pages[tab];
            m_RowY = Height * 0.5f - Padding * 2f - TabHeight - RowHeight * 0.5f;
        }

        Rect Cell(float x, float width) => new(x - width * 0.5f + 0.0015f, m_RowY - ButtonHeight * 0.5f, width - 0.003f, ButtonHeight);

        void Label(string label) => m_Panel.AddText(m_Page, label, new Vector2(-Width * 0.5f + Padding, m_RowY), TextAnchor.MiddleLeft, 0.0115f);

        void Number(string label, Func<float> get, Action<float> set, float step, float min, float max, string format)
        {
            Label(label);
            m_Panel.AddButton(m_Page, Cell(0.055f, 0.04f), $"− {label}", () => set(Mathf.Clamp(get() - step, min, max)), () => "−", null, 0.015f);
            m_Panel.AddValue(m_Page, () => get().ToString(format), new Vector2(0.0925f, m_RowY), TextAnchor.MiddleCenter, 0.0125f);
            m_Panel.AddButton(m_Page, Cell(0.128f, 0.04f), $"+ {label}", () => set(Mathf.Clamp(get() + step, min, max)), () => "+", null, 0.015f);
            m_RowY -= RowHeight;
        }

        void Choice(string label, Func<string> get, Action next)
        {
            Label(label);
            m_Panel.AddButton(m_Page, Cell(0.0925f, 0.111f), label, next, get);
            m_RowY -= RowHeight;
        }

        void Note(Func<string> text)
        {
            m_Panel.AddValue(m_Page, text, new Vector2(0f, m_RowY), TextAnchor.MiddleCenter, 0.0105f).color = new Color(0.7f, 0.75f, 0.85f);
            m_RowY -= RowHeight;
        }

        void Buttons(params (string label, Action action)[] buttons)
        {
            float width = (Width - Padding * 2f) / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
                m_Panel.AddButton(m_Page, Cell(-Width * 0.5f + Padding + width * (i + 0.5f), width), buttons[i].label, buttons[i].action);
            m_RowY -= RowHeight;
        }

        // ---------------------------------------------------------------- abrir y cerrar

        void Update()
        {
            var hand = Hand.Left;
            float dt = Time.unscaledDeltaTime;
            var settings = GameSettings.Instance;
            if (!IsOpen)
            {
                // Con las dos manos juntas o el ataque definitivo en la mano no se abre
                bool looking = RoomModel.IsReady && hand.PalmToFace && !ChargedBeam.IsCharging && !Ultimate.UsesPalmUp;
                m_PalmTime = looking ? m_PalmTime + dt : 0f;
                if (m_PalmTime >= settings.menuPalmSeconds) Open();
                return;
            }

            bool facing = hand.State.tracked && hand.Pose != HandPose.Fist && hand.Face > StayFace;
            m_AwayTime = facing ? 0f : m_AwayTime + dt;
            float wait = settings.menuCloseSeconds + (Hand.Right.Pinching ? PinchWaitSeconds : 0f);
            if (m_AwayTime > wait)
            {
                Close();
                return;
            }
            if (facing) Place(1f - Mathf.Exp(-10f * dt));
            m_Panel.Tick(Hand.Right, settings.menuMagnet);
        }

        void Open()
        {
            if (m_Panel == null) Build();
            IsOpen = true;
            m_AwayTime = 0f;
            m_Panel.IsVisible = true;
            Place(1f);
            Sfx.Play(Sound.Click, m_Panel.Root.position, 0.6f);
        }

        void Close()
        {
            IsOpen = false;
            m_PalmTime = 0f;
            m_Panel.IsVisible = false;
            BlockPowers();
            Sfx.Play(Sound.Click, m_Panel.Root.position, 0.4f);
        }

        /// <summary>Encima de la mano izquierda, para que no la tape, siguiéndola con suavidad.</summary>
        void Place(float follow)
        {
            var head = Camera.main.transform.position;
            var goal = Hand.Left.State.palm + Vector3.up * (AboveHand + Height * 0.5f);
            m_Panel.Root.position = Vector3.Lerp(m_Panel.Root.position, goal, follow);
            WorldText.Face(m_Panel.Root, head);
        }
    }
}
