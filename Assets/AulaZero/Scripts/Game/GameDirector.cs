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
        string m_ResultText = "";

        public static bool IsRunning => s_Instance != null && s_Instance.Phase is GamePhase.Playing or GamePhase.Rest;
        public static bool IsPaused { get; private set; }
        public static float SpeedFactor => s_Instance == null ? 1f : 1f + (s_Instance.Level - 1) * GameSettings.Instance.speedPerLevel;
        public static float HealthFactor => s_Instance == null ? 1f : 1f + (s_Instance.Level - 1) * GameSettings.Instance.healthPerLevel;
        /// <summary>Los saltadores ya saltan los muebles.</summary>
        public static bool CanJump => s_Instance == null || s_Instance.Mode == GameMode.Free || s_Instance.Wave >= GameSettings.Instance.jumpFromWave;

        /// <summary>Comienzo suave: los zombis salen solo por los portales más lejanos.</summary>
        public static bool IsFirstRound => IsRunning && GameSettings.Instance.farFirstRound &&
            (s_Instance.Mode == GameMode.Waves ? s_Instance.Wave == 1
                                               : Time.time - s_Instance.m_FreeStart < GameSettings.Instance.farStartSeconds);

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

        string RecordKey => $"AulaZero.Record.{Mode}";
        public int Record => PlayerPrefs.GetInt(RecordKey, 0);

        void Awake()
        {
            s_Instance = this;
            IsPaused = false;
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
                m_Start = new UiPanel("Panel de inicio", transform, new Vector2(1.05f, 0.8f), 12);
                var root = m_Start.Root;
                m_Start.AddText(root, "AULA ZERO: INVASIÓN", new Vector2(0f, 0.33f), TextAnchor.MiddleCenter, 0.06f);
                m_Start.AddValue(root, RoomModel.Summary, new Vector2(0f, 0.18f), TextAnchor.MiddleCenter, 0.03f).color = new Color(0.6f, 1f, 0.85f);
                m_Start.AddText(root, XRReady
                    ? "Pistola con la mano y golpe hacia arriba: disparar · Junta las manos y empuja: rayo\n" +
                      "Puño izquierdo delante: escudo · Puño al cielo y ábrelo: definitivo\nMenú: toca MENÚ en tu muñeca izquierda, o mírate la palma"
                    : "Clic: disparar · C: rayo · G: escudo · U: definitivo\nTab: menú · M: malla · WASD y botón derecho: moverse",
                    new Vector2(0f, 0.01f), TextAnchor.MiddleCenter, 0.024f);
                m_Start.AddText(root, "Apunta con la mano derecha y pellizca", new Vector2(0f, -0.11f), TextAnchor.MiddleCenter, 0.028f);
                m_Start.AddButton(root, new Rect(-0.495f, -0.36f, 0.32f, 0.18f), "MODO LIBRE", () => Begin(GameMode.Free), null, null, 0.036f);
                m_Start.AddButton(root, new Rect(-0.16f, -0.36f, 0.32f, 0.18f), "OLEADAS", () => Begin(GameMode.Waves), null, null, 0.036f);
                m_Start.AddButton(root, new Rect(0.175f, -0.36f, 0.32f, 0.18f), "MENÚ", GameMenu.OpenInFront, null, null, 0.036f);
            }
            Phase = GamePhase.Start;
            m_Start.IsVisible = true;
            PlaceInFront(m_Start);
        }

        static bool XRReady => UnityEngine.XR.XRSettings.isDeviceActive;

        void ShowResults()
        {
            SaveRecord();
            float accuracy = FingerGun.Shots > 0 ? 100f * FingerGun.Hits / FingerGun.Shots : 0f;
            m_ResultText = $"Oleada alcanzada: {Wave}\nPuntos: {Score}\n{(IsNewRecord ? "¡NUEVO RÉCORD!" : $"Récord: {Record}")}\n" +
                           $"Zombis eliminados: {Kills}\nPrecisión del disparo: {accuracy:0} %";
            StopGame();
            if (m_Results == null)
            {
                m_Results = new UiPanel("Panel de resultados", transform, new Vector2(0.95f, 0.75f), 12);
                var root = m_Results.Root;
                m_Results.AddText(root, "FIN DE LA PARTIDA", new Vector2(0f, 0.3f), TextAnchor.MiddleCenter, 0.055f);
                m_Results.AddValue(root, () => m_ResultText, new Vector2(0f, 0.06f), TextAnchor.MiddleCenter, 0.036f);
                m_Results.AddButton(root, new Rect(-0.44f, -0.33f, 0.42f, 0.16f), "REINTENTAR", () => Begin(Mode), null, null, 0.04f);
                m_Results.AddButton(root, new Rect(0.02f, -0.33f, 0.42f, 0.16f), "INICIO", ShowStart, null, null, 0.04f);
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
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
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
            PlayerPrefs.SetInt(RecordKey, Score);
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
            hud.Announce($"OLEADA {Wave}" + (boss ? "\n¡Llega el JEFE FINAL!" : Wave == settings.jumpFromWave ? "\n¡Ahora saltan los muebles!" : ""), 3f);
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
            if (!spawner.Request(new ZombieOrder { type = boss ? ZombieType.Walker : spawner.RandomType(), boss = boss }))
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
            hud.Popup(zombie.AimPoint(2) + Vector3.up * 0.15f, $"+{points}" + (Combo > 1 ? $"  x{Combo}" : ""), Combo > 1 || zombie.IsBoss);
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
