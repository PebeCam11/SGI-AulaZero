using UnityEngine;
using UnityEngine.InputSystem;

namespace AulaZero
{
    public enum GamePhase { NoRoom, Start, Playing, Rest, Results }

    /// <summary>
    /// La partida de principio a fin: pantalla de inicio, modo libre u oleadas con descanso y dificultad creciente,
    /// jefe final, puntos con combo, resultados y reintentar. Pide los zombis a ZombieSpawner.
    /// </summary>
    public class GameDirector : MonoBehaviour
    {
        const float OvertimeSeconds = 10f;   // al acabarse el tiempo, lo que se espera a que caigan los últimos
        const float ReplaceDegrees = 50f;    // si el jugador se gira tanto, el panel vuelve delante

        public ZombieSpawner spawner;
        public PortalManager portals;
        public Blood blood;
        public Hud hud;

        static GameDirector s_Instance;

        UiPanel m_Start, m_Results;
        float m_FreeStart, m_NextSpawn, m_PhaseEnd, m_ComboUntil, m_RespawnAt, m_LookAway;
        bool m_BossPending, m_HasSpawned;
        string m_Accuracy = "";

        public static bool IsRunning => s_Instance != null && s_Instance.Phase is GamePhase.Playing or GamePhase.Rest;
        /// <summary>En pausa: la ha pedido el jugador o está el menú abierto. Zombis, portales y tiempo se paran.</summary>
        public static bool IsPaused => IsRunning && (s_Instance.PausedByPlayer || (GameMenu.IsOpen && GameSettings.Instance.menuPauses));
        public static float SpeedFactor => s_Instance == null ? 1f : 1f + (s_Instance.Level - 1) * GameSettings.Instance.speedPerLevel;
        public static float HealthFactor => s_Instance == null ? 1f : 1f + (s_Instance.Level - 1) * GameSettings.Instance.healthPerLevel;
        /// <summary>Los saltadores ya saltan los muebles.</summary>
        public static bool CanJump => s_Instance == null || s_Instance.Mode == GameMode.Free || s_Instance.Wave >= GameSettings.Instance.jumpFromWave;

        /// <summary>Comienzo suave: los zombis salen solo por los portales más lejanos.</summary>
        public static bool IsFirstRound => IsRunning && GameSettings.Instance.farFirstRound &&
            (s_Instance.Mode == GameMode.Waves ? s_Instance.Wave == 1
                                               : Time.time - s_Instance.m_FreeStart < GameSettings.Instance.farStartSeconds);

        /// <summary>Sigue en pausa aunque se cierre el menú.</summary>
        public bool PausedByPlayer { get; private set; }
        public GamePhase Phase { get; private set; }
        public GameMode Mode => GameSettings.Instance.gameMode;
        public int Wave { get; private set; }
        public int Level => GameSettings.Instance.startDifficulty + (Mode == GameMode.Waves ? Mathf.Max(0, Wave - 1) : 0);
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int Kills { get; private set; }
        public float SecondsLeft => Mathf.Max(0f, m_PhaseEnd - Time.time);
        public bool IsNewRecord { get; private set; }
        /// <summary>Panel de inicio o de resultados que está a la vista, o null.</summary>
        public UiPanel OpenPanel => Phase switch { GamePhase.Start => m_Start, GamePhase.Results => m_Results, _ => null };

        /// <summary>Zombis a la vez: sube con la dificultad y baja si el equipo no da más.</summary>
        public int MaxZombies => Mathf.Max(1, Mathf.RoundToInt((GameSettings.Instance.maxZombies + Level - 1) * PerformanceMonitor.ZombieFactor));

        static string RecordKey(GameMode mode) => $"AulaZero.Record.{mode}";
        static int RecordOf(GameMode mode) => PlayerPrefs.GetInt(RecordKey(mode), 0);
        public int Record => RecordOf(Mode);

        void Awake()
        {
            s_Instance = this;
        }

        void OnEnable()
        {
            RoomModel.WhenReady(ShowStart);
            Zombie.Killed += OnKilled;
        }

        void Start() => Player.Instance.Died += OnDied;

        void OnDisable()
        {
            RoomModel.CancelWhenReady(ShowStart);
            Zombie.Killed -= OnKilled;
        }

        // ---------------------------------------------------------------- paneles

        void ShowStart()
        {
            StopGame();
            if (m_Start == null)
            {
                m_Start = new UiPanel("Panel de inicio", transform, new Vector2(1.2f, 0.9f), 12);
                var root = m_Start.Root;
                m_Start.AddHeader("AULA ZERO", "I N V A S I Ó N", 0.085f);
                m_Start.AddValue(root, RoomModel.ShortSummary, new Vector2(0f, 0.205f), TextAnchor.MiddleCenter, 0.026f).color = new Color(0.6f, 1f, 0.85f);
                // Un gesto por tarjeta
                bool hands = XRReady;
                AddGesture(0, UiShapes.Crosshair(0.036f), new Color(1f, 0.85f, 0.35f), "DISPARO", hands ? "Pistola con la mano\ny golpe hacia arriba" : "Clic");
                AddGesture(1, UiShapes.Bolt(0.04f), new Color(0.4f, 0.85f, 1f), "RAYO", hands ? "Junta las manos,\nespera y empuja" : "Mantén C y suelta");
                AddGesture(2, UiShapes.Crest(0.037f), new Color(0.45f, 1f, 0.6f), "ESCUDO", hands ? "Puño izquierdo\ndelante de ti" : "Mantén G");
                AddGesture(3, UiShapes.Star(0.042f, 9), new Color(0.85f, 0.5f, 1f), "DEFINITIVO", hands ? "Puño al cielo\ny abre la mano" : "Mantén U y suelta");
                m_Start.AddText(root, hands ? "Durante la partida, menú y pausa: toca MENÚ en tu muñeca izquierda o mírate la palma" : "Tab: menú y pausa en la partida  ·  M: malla  ·  WASD y botón derecho: moverse",
                    new Vector2(0f, -0.125f), TextAnchor.MiddleCenter, 0.023f).color = new Color(0.75f, 0.78f, 0.9f);
                m_Start.AddButton(root, new Rect(-0.57f, -0.36f, 0.36f, 0.19f), "MODO LIBRE", () => Begin(GameMode.Free), null, null, 0.04f,
                    new Color(0.22f, 0.3f, 0.5f), () => $"Sin final  ·  Récord {RecordOf(GameMode.Free)}");
                m_Start.AddButton(root, new Rect(-0.19f, -0.36f, 0.46f, 0.19f), "OLEADAS", () => Begin(GameMode.Waves), null, null, 0.052f,
                    new Color(0.72f, 0.1f, 0.12f), () => $"Cada vez más zombis  ·  Récord {RecordOf(GameMode.Waves)}");
                m_Start.AddButton(root, new Rect(0.29f, -0.36f, 0.28f, 0.19f), "MENÚ", GameMenu.OpenInFront, null, null, 0.04f,
                    new Color(0.36f, 0.22f, 0.62f), () => "Ajustes del juego");
                m_Start.AddText(root, "Apunta con la mano derecha y pellizca para elegir", new Vector2(0f, -0.4f), TextAnchor.MiddleCenter, 0.023f).color = new Color(1f, 1f, 1f, 0.75f);
            }
            Phase = GamePhase.Start;
            m_Start.IsVisible = true;
            PlaceInFront(m_Start);
        }

        static readonly Color s_CardTop = new(0.17f, 0.18f, 0.29f, 0.95f), s_CardBottom = new(0.09f, 0.09f, 0.16f, 0.95f);

        void AddGesture(int index, Mesh icon, Color color, string name, string gesture)
        {
            const float width = 0.275f;
            float x = (index - 1.5f) * (width + 0.013f);
            m_Start.AddCard(new Rect(x - width * 0.5f, -0.09f, width, 0.26f), 0.022f, s_CardTop, s_CardBottom);
            m_Start.AddIcon(icon, new Vector2(x, 0.105f), color);
            var title = m_Start.AddText(m_Start.Root, name, new Vector2(x, 0.032f), TextAnchor.MiddleCenter, 0.026f);
            title.fontStyle = FontStyle.Bold;
            title.color = color;
            m_Start.AddText(m_Start.Root, gesture, new Vector2(x, -0.035f), TextAnchor.MiddleCenter, 0.023f);
        }

        void AddStat(int index, string name, System.Func<string> value)
        {
            const float width = 0.29f;
            float x = (index - 1) * (width + 0.02f);
            m_Results.AddCard(new Rect(x - width * 0.5f, -0.13f, width, 0.15f), 0.022f, s_CardTop, s_CardBottom);
            m_Results.AddValue(m_Results.Root, value, new Vector2(x, -0.035f), TextAnchor.MiddleCenter, 0.055f).fontStyle = FontStyle.Bold;
            m_Results.AddText(m_Results.Root, name, new Vector2(x, -0.095f), TextAnchor.MiddleCenter, 0.024f).color = new Color(0.75f, 0.78f, 0.9f);
        }

        static bool XRReady => UnityEngine.XR.XRSettings.isDeviceActive;

        void ShowResults()
        {
            SaveRecord();
            float accuracy = FingerGun.Shots > 0 ? 100f * FingerGun.Hits / FingerGun.Shots : 0f;
            m_Accuracy = $"{accuracy:0} %";
            StopGame();
            if (m_Results == null)
            {
                m_Results = new UiPanel("Panel de resultados", transform, new Vector2(1f, 0.84f), 12);
                var root = m_Results.Root;
                m_Results.AddHeader("FIN DE LA PARTIDA", "", 0.07f);
                m_Results.AddValue(root, () => $"{Score} puntos", new Vector2(0f, 0.135f), TextAnchor.MiddleCenter, 0.075f).fontStyle = FontStyle.Bold;
                m_Results.AddValue(root, () => IsNewRecord ? "¡NUEVO RÉCORD!" : $"Récord: {Record}", new Vector2(0f, 0.065f), TextAnchor.MiddleCenter, 0.032f).color = new Color(1f, 0.85f, 0.4f);
                AddStat(0, "Oleada alcanzada", () => $"{Wave}");
                AddStat(1, "Zombis eliminados", () => $"{Kills}");
                AddStat(2, "Precisión", () => m_Accuracy);
                m_Results.AddButton(root, new Rect(-0.455f, -0.365f, 0.5f, 0.17f), "REINTENTAR", () => Begin(Mode), null, null, 0.046f, new Color(0.72f, 0.1f, 0.12f));
                m_Results.AddButton(root, new Rect(0.075f, -0.365f, 0.38f, 0.17f), "INICIO", ShowStart, null, null, 0.046f, new Color(0.22f, 0.3f, 0.5f));
            }
            Phase = GamePhase.Results;
            m_Results.IsVisible = true;
            PlaceInFront(m_Results);
            Sfx.PlayUi(Sound.GameOver);
        }

        void PlaceInFront(UiPanel panel)
        {
            var head = Camera.main.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = head.up;
            panel.Root.position = head.position + forward.normalized * GameSettings.Instance.panelDistance + Vector3.down * 0.08f;
            WorldText.Face(panel.Root, head.position);
        }

        void UpdatePanel(UiPanel panel)
        {
            var head = Camera.main.transform;
            var way = Vector3.ProjectOnPlane(panel.Root.position - head.position, Vector3.up);
            bool away = Vector3.Angle(way, Vector3.ProjectOnPlane(head.forward, Vector3.up)) > ReplaceDegrees || way.magnitude > 2.5f;
            m_LookAway = away ? m_LookAway + Time.unscaledDeltaTime : 0f;
            if (m_LookAway > 0.8f) PlaceInFront(panel);

            panel.Animate();
            if (GameMenu.IsOpen) return;
            float magnet = GameSettings.Instance.panelDistance * Mathf.Tan(GameSettings.Instance.panelMagnetDegrees * Mathf.Deg2Rad);
            panel.Tick(Hand.Right, magnet);
            if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) panel.PressFirst();
        }

        // ---------------------------------------------------------------- partida

        public void Begin(GameMode mode)
        {
            StopGame();
            GameSettings.Instance.gameMode = mode;
            GameSettings.Instance.NotifyChanged();
            GameMenu.BlockPowers();
            Score = Kills = Wave = 0;
            Combo = 1;
            IsNewRecord = false;
            FingerGun.ResetStats();
            Player.Instance.Revive();
            Ultimate.Instance.Empty();
            blood.Clear();
            portals.Prepare();
            portals.SetOpen(true);
            if (mode == GameMode.Waves)
            {
                StartWave();
                return;
            }
            Phase = GamePhase.Playing;
            spawner.StartWave(0);
            m_FreeStart = Time.time;
            m_HasSpawned = false;
            m_NextSpawn = Time.time + GameSettings.Instance.firstZombieDelay;
            hud.Announce("MODO LIBRE", 2f);
            Sfx.PlayUi(Sound.Horn, 0.8f);
        }

        /// <summary>Quita los zombis y los paneles; no cambia de pantalla.</summary>
        void StopGame()
        {
            SetPaused(false);
            Phase = GamePhase.NoRoom;
            m_BossPending = false;
            portals.CloseAll();
            Zombie.RemoveAll(true);
            if (m_Start != null) m_Start.IsVisible = false;
            if (m_Results != null) m_Results.IsVisible = false;
            hud.Clear();
        }

        public void ToggleGame()
        {
            if (!IsRunning)
            {
                Begin(Mode);
                return;
            }
            SaveRecord();
            ShowStart();
        }

        public void Restart() => Begin(Mode);

        /// <summary>Cambiar el modo durante la partida la reinicia.</summary>
        public void SetMode(GameMode mode)
        {
            if (IsRunning) Begin(mode);
            else GameSettings.Instance.gameMode = mode;
        }

        public void SetPaused(bool paused)
        {
            if (paused && !IsRunning) return;
            PausedByPlayer = paused;
            ApplyPause();
        }

        static void ApplyPause()
        {
            float scale = IsPaused ? 0f : 1f;
            if (Time.timeScale != scale) Time.timeScale = scale;
        }

        /// <summary>Hace aparecer al jefe final en cuanto se pueda.</summary>
        public void CallBoss()
        {
            if (IsRunning) m_BossPending = true;
        }

        void SaveRecord()
        {
            IsNewRecord = Score > Record;
            if (!IsNewRecord) return;
            PlayerPrefs.SetInt(RecordKey(Mode), Score);
            PlayerPrefs.Save();
        }

        void StartWave()
        {
            var settings = GameSettings.Instance;
            Wave++;
            Phase = GamePhase.Playing;
            m_PhaseEnd = Time.time + settings.waveSeconds;
            m_NextSpawn = Time.time + settings.firstZombieDelay;
            m_HasSpawned = false;
            if (settings.gore < 3 && Wave > 1) blood.Clear();
            bool boss = Wave % settings.bossEveryWaves == 0;
            m_BossPending |= boss;
            string news = spawner.StartWave(Wave);
            hud.Announce($"OLEADA {Wave}" + (news != "" ? $"\n{news}" : "") + (boss ? "\n¡Llega el JEFE FINAL!" : ""), 3f);
            Sfx.PlayUi(Sound.Horn);
        }

        void EndWave()
        {
            Phase = GamePhase.Rest;
            Zombie.RemoveAll(true);
            m_PhaseEnd = Time.time + GameSettings.Instance.restSeconds;
            hud.Announce($"OLEADA {Wave} SUPERADA", 3f);
            Sfx.PlayUi(Sound.WaveDone);
        }

        void Update()
        {
            ApplyPause();   // el menú se abre y se cierra por su cuenta
            if (Phase is GamePhase.Start or GamePhase.Results) UpdatePanel(OpenPanel);
            if (!IsRunning || IsPaused) return;
            if (Combo > 1 && Time.time > m_ComboUntil) Combo = 1;

            if (!Player.Instance.IsAlive)
            {
                float wait = m_RespawnAt - Time.time;
                hud.Announce($"HAS CAÍDO\nVuelves en {Mathf.CeilToInt(Mathf.Max(0f, wait))}", 0.2f);
                if (wait > 0f) return;
                Player.Instance.Revive();
                m_HasSpawned = false;
                m_NextSpawn = Time.time + GameSettings.Instance.firstZombieDelay;
                Sfx.PlayUi(Sound.Respawn);
                return;
            }

            if (Phase == GamePhase.Rest)
            {
                if (Time.time >= m_PhaseEnd) StartWave();
                return;
            }
            bool timeIsUp = Mode == GameMode.Waves && Time.time >= m_PhaseEnd;
            if (timeIsUp && !m_BossPending)
            {
                bool boss = spawner.BossComing, others = spawner.Coming > 0;
                foreach (var zombie in Zombie.Active)
                {
                    if (!zombie.IsAlive) continue;
                    boss |= zombie.IsBoss;
                    others = true;
                }
                // La oleada no acaba hasta que cae el jefe
                if (!boss)
                {
                    if (!others || Time.time >= m_PhaseEnd + OvertimeSeconds) EndWave();
                    return;
                }
                // y mientras tanto siguen saliendo los demás
            }
            Spawn();
        }

        void Spawn()
        {
            if (!portals.AreOpen) return;
            // Con la sala vacía no se espera al siguiente turno
            bool empty = m_HasSpawned && Zombie.AliveCount + spawner.Coming == 0;
            if (Time.time < m_NextSpawn && !empty) return;
            bool boss = m_BossPending;
            if (!boss && Zombie.AliveCount + spawner.Coming >= MaxZombies) return;
            if (!spawner.Request(new ZombieOrder { type = boss ? ZombieType.Walker : spawner.NextType(), boss = boss }))
            {
                m_NextSpawn = Time.time + 0.5f;
                m_HasSpawned = false;   // el reintento sí espera
                return;
            }
            m_HasSpawned = true;
            if (boss) m_BossPending = false;
            m_NextSpawn = Time.time + GameSettings.Instance.zombieInterval / (1f + (Level - 1) * GameSettings.Instance.spawnRatePerLevel);
        }

        // ---------------------------------------------------------------- puntos y muerte

        void OnKilled(Zombie zombie, DamageInfo info)
        {
            if (!IsRunning) return;
            var settings = GameSettings.Instance;
            Combo = Kills > 0 && Time.time <= m_ComboUntil ? Mathf.Min(Combo + 1, settings.maxCombo) : 1;
            m_ComboUntil = Time.time + settings.comboSeconds;
            Kills++;
            int points = settings.killPoints * Level * Combo + (zombie.IsBoss ? settings.bossPoints : 0);
            Score += points;
            float healed = Player.Instance.Heal(zombie.IsBoss ? settings.bossHeal : settings.killHeal);
            hud.Popup(zombie.AimPoint(2) + Vector3.up * 0.15f, $"+{points}" + (Combo > 1 ? $"  x{Combo}" : "") +
                      (healed >= 0.5f ? $"\n<color=#6BF285>+{healed:0} vida</color>" : ""), Combo > 1 || zombie.IsBoss);
            Sfx.PlayUi(Sound.Combo, 0.6f, 1f + 0.15f * (Combo - 1));
        }

        void OnDied()
        {
            if (!IsRunning) return;
            if (Mode == GameMode.Waves)
            {
                ShowResults();
                return;
            }
            SaveRecord();
            m_RespawnAt = Time.time + GameSettings.Instance.respawnSeconds;
            portals.CloseAll();
            Zombie.RemoveAll(true);
        }
    }
}
