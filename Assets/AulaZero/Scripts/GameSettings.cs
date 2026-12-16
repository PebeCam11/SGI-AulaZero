using System;
using UnityEngine;

namespace AulaZero
{
    public enum GameMode { Free, Waves }
    public enum BloodColor { Red, Green, Purple }
    public enum PowerColor { Blue, Red, Purple, Green, Gold }

    /// <summary>Valores propios de un tipo de zombi.</summary>
    [Serializable]
    public class ZombieTypeSettings
    {
        public string name;
        [Tooltip("Aparece en la partida.")]
        public bool active = true;
        [Range(1f, 500f)] public float health = 50f;
        [Tooltip("Multiplica la velocidad general.")]
        [Range(0.2f, 3f)] public float speed = 1f;
        [Tooltip("Color del contorno y de la silueta.")]
        public Color color = Color.green;
        [Tooltip("Oleada desde la que aparece. En modo libre salen todos.")]
        [Range(1, 20)] public int fromWave = 1;
        [Tooltip("Multiplica la altura.")]
        [Range(0.5f, 1.5f)] public float size = 1f;
        [Tooltip("Multiplica la anchura del cuerpo.")]
        [Range(0.5f, 2f)] public float width = 1f;
        [Tooltip("Multiplica el daño de cada golpe.")]
        [Range(0.2f, 5f)] public float damage = 1f;

        public ZombieTypeSettings(string name, float health, float speed, Color color, int fromWave, float size = 1f, float width = 1f, float damage = 1f)
        {
            (this.name, this.health, this.speed, this.color) = (name, health, speed, color);
            (this.fromWave, this.size, this.width, this.damage) = (fromWave, size, width, damage);
        }
    }

    /// <summary>
    /// Todos los números ajustables del juego. El asset está en Assets/AulaZero/Resources/GameSettings.asset
    /// y se puede modificar durante Play.
    /// </summary>
    [CreateAssetMenu(fileName = "GameSettings", menuName = "Aula Zero/Game Settings")]
    public class GameSettings : ScriptableObject
    {
        [Header("Sala · carga")]
        [Tooltip("Segundos que el editor espera a las gafas antes de usar la sala de prueba.")]
        [Range(0f, 15f)] public float headsetWait = 3f;
        [Tooltip("Segundos entre intentos de leer la sala de las gafas si falla.")]
        [Range(1f, 30f)] public float roomRetry = 5f;
        [Tooltip("Altura del techo (m) si las gafas no guardan techo ni paredes.")]
        [Range(1.5f, 5f)] public float defaultCeilingHeight = 2.6f;

        [Header("Sala · malla a la vista")]
        [Tooltip("Cómo se ve la malla capturada por las gafas al pulsar Play. Se cambia con la tecla M o desde el menú.")]
        public RoomViewMode roomView = RoomViewMode.Hidden;
        [Tooltip("Visibilidad de las líneas en la pantalla de inicio.")]
        [Range(0f, 1f)] public float meshAlphaStart = 0.9f;
        [Tooltip("Visibilidad durante la partida, en el modo completo.")]
        [Range(0f, 1f)] public float meshAlphaFull = 0.5f;
        [Tooltip("Visibilidad durante la partida, en el modo suave.")]
        [Range(0f, 1f)] public float meshAlphaSoft = 0.18f;
        [Tooltip("Segundos que tarda la onda que descubre la malla al detectar la sala.")]
        [Range(0.1f, 6f)] public float meshRevealSeconds = 2.5f;

        [Header("Sala · planos con nombre")]
        [Range(0f, 1f)] public float debugFillAlpha = 0.12f;
        [Range(0f, 1f)] public float debugEdgeAlpha = 0.9f;
        [Tooltip("Altura aproximada (m) de las letras de cada superficie.")]
        [Range(0.02f, 0.2f)] public float debugLabelHeight = 0.06f;

        [Header("Zombis · aparición")]
        [Tooltip("Zombis a la vez en la sala.")]
        [Range(0, 12)] public int maxZombies = 3;
        [Tooltip("Segundos desde que empieza la partida o la oleada hasta el primero.")]
        [Range(0f, 30f)] public float firstZombieDelay = 1.5f;
        [Tooltip("Segundos entre uno y el siguiente.")]
        [Range(0.5f, 30f)] public float zombieInterval = 2.5f;
        [Tooltip("Distancia mínima (m) al jugador al aparecer, si la sala lo permite.")]
        [Range(1f, 6f)] public float zombieMinSpawnDistance = 2.5f;
        [Tooltip("En la primera oleada, y al empezar el modo libre, salen solo por los portales más lejanos.")]
        public bool farFirstRound = true;
        [Tooltip("Segundos que dura ese comienzo en el modo libre.")]
        [Range(0f, 120f)] public float farStartSeconds = 30f;
        [Tooltip("Un portal vale como lejano si está como mucho estos metros más cerca que el más lejano.")]
        [Range(0f, 3f)] public float farPortalMargin = 0.5f;
        [Tooltip("Si los más lejanos están ocupados, valen los que estén al menos a esta parte de su distancia.")]
        [Range(0f, 1f)] public float farPortalShare = 0.7f;
        [Tooltip("Segundos casi sin moverse tras los que un zombi busca otro camino.")]
        [Range(0.5f, 10f)] public float zombieStuckSeconds = 1.5f;

        [Header("Zombis · cuerpo")]
        [Tooltip("Altura del zombi respecto a la del techo.")]
        [Range(0.3f, 0.8f)] public float zombieCeilingRatio = 0.55f;
        [Range(0.5f, 1.5f)] public float zombieMinHeight = 0.9f;
        [Range(1f, 2f)] public float zombieMaxHeight = 1.6f;
        [Tooltip("Metros por segundo.")]
        [Range(0.1f, 3f)] public float zombieSpeed = 0.6f;
        [Tooltip("Grados por segundo.")]
        [Range(30f, 720f)] public float zombieTurnSpeed = 180f;
        [Tooltip("Distancia (m) al jugador a la que se para.")]
        [Range(0.5f, 2f)] public float zombieStopDistance = 1f;
        [Tooltip("Radio (m) del cuerpo: margen que deja con los muebles.")]
        [Range(0.1f, 0.5f)] public float zombieRadius = 0.22f;
        [Range(0.2f, 3f)] public float zombieRiseSeconds = 0.9f;
        [Range(0.5f, 6f)] public float zombieDeathSeconds = 2.2f;

        [Header("Zombis · tipos (caminante, trepador, saltador, reptante, corredor, bruto)")]
        [Tooltip("En oleadas, cada tipo aparece a partir de la suya. Si no, salen todos desde el principio.")]
        public bool typesByWave = true;
        public ZombieTypeSettings[] zombieTypes =
        {
            new("Caminante", 50f, 1f, new Color(0.35f, 1f, 0.35f), 1),
            new("Trepador", 60f, 0.9f, new Color(1f, 0.6f, 0.15f), 2),
            new("Saltador", 35f, 1.2f, new Color(1f, 0.25f, 0.2f), 4),
            new("Reptante", 40f, 0.75f, new Color(0.75f, 0.4f, 1f), 2),
            new("Corredor", 30f, 1.9f, new Color(1f, 0.95f, 0.25f), 3, 0.95f, 0.85f, 0.7f),
            new("Bruto", 150f, 0.6f, new Color(0.25f, 0.6f, 1f), 5, 1.15f, 1.35f, 2f),
        };

        [Header("Zombis · muebles")]
        [Tooltip("Altura máxima (m) de los muebles a los que se sube el trepador.")]
        [Range(0.3f, 2f)] public float climbMaxHeight = 1.15f;
        [Tooltip("Metros por segundo al subir y bajar.")]
        [Range(0.1f, 2f)] public float climbSpeed = 0.7f;
        [Range(0.3f, 2f)] public float jumpMaxHeight = 1f;
        [Tooltip("Ancho máximo (m) del mueble que salta el saltador.")]
        [Range(0.5f, 4f)] public float jumpMaxWidth = 2.2f;
        [Tooltip("Oleada desde la que saltan. En modo libre saltan siempre.")]
        [Range(1, 20)] public int jumpFromWave = 4;
        [Tooltip("Probabilidad de esconderse detrás de un mueble cuando el jugador los mira.")]
        [Range(0f, 1f)] public float hideChance = 0.35f;
        [Range(0.5f, 10f)] public float hideSeconds = 3f;

        [Header("Zombis · visibilidad")]
        [Tooltip("Distancia (m) a los ojos a la que empiezan a ser transparentes.")]
        [Range(0.2f, 2f)] public float nearFadeStart = 0.9f;
        [Tooltip("Distancia (m) a la que casi no se ven.")]
        [Range(0.05f, 1f)] public float nearFadeEnd = 0.35f;
        [Tooltip("Silueta del zombi cuando lo tapa un mueble; 0 la quita.")]
        [Range(0f, 1f)] public float hiddenSilhouette = 0.55f;

        [Header("Jefe final")]
        [Tooltip("Aparece cada tantas oleadas.")]
        [Range(1, 10)] public int bossEveryWaves = 3;
        [Range(1f, 30f)] public float bossHealthFactor = 10f;
        [Range(1f, 10f)] public float bossDamageFactor = 2.5f;
        [Range(1f, 2f)] public float bossSizeFactor = 1.45f;
        [Range(0, 5000)] public int bossPoints = 1000;

        [Header("Zombis · ataque")]
        [Tooltip("Vida que quita cada golpe.")]
        [Range(0f, 100f)] public float zombieDamage = 10f;
        [Tooltip("Segundos entre golpes.")]
        [Range(0.3f, 5f)] public float zombieAttackInterval = 1.5f;
        [Tooltip("Distancia (m) hasta la que alcanza un golpe.")]
        [Range(0.5f, 2.5f)] public float zombieAttackRange = 1.2f;

        [Header("Jugador")]
        [Range(10f, 500f)] public float playerHealth = 100f;
        [Tooltip("Segundos sin recibir daño para empezar a recuperarse.")]
        [Range(0f, 20f)] public float regenDelay = 4f;
        [Tooltip("Vida recuperada por segundo.")]
        [Range(0f, 50f)] public float regenPerSecond = 4f;
        [Tooltip("Parte de la vida que se recupera al eliminar un zombi.")]
        [Range(0f, 1f)] public float killHeal = 0.05f;
        [Tooltip("Y al eliminar al jefe final.")]
        [Range(0f, 1f)] public float bossHeal = 0.2f;
        [Tooltip("Segundos que se ve la marca roja que dice de qué lado ha venido un golpe; 0 la quita.")]
        [Range(0f, 5f)] public float damageMarkSeconds = 1.6f;
        [Tooltip("En modo libre, segundos desde que muere hasta que reaparece.")]
        [Range(1f, 15f)] public float respawnSeconds = 5f;

        [Header("Partida")]
        public GameMode gameMode = GameMode.Waves;
        [Range(10f, 180f)] public float waveSeconds = 30f;
        [Range(2f, 60f)] public float restSeconds = 5f;
        [Tooltip("Dificultad de la primera oleada y del modo libre.")]
        [Range(1, 10)] public int startDifficulty = 1;
        [Tooltip("Por nivel de dificultad: aumento del ritmo de aparición.")]
        [Range(0f, 1f)] public float spawnRatePerLevel = 0.25f;
        [Range(0f, 1f)] public float speedPerLevel = 0.08f;
        [Range(0f, 1f)] public float healthPerLevel = 0.15f;
        [Range(0, 1000)] public int killPoints = 100;
        [Tooltip("Segundos para encadenar el siguiente y subir el combo.")]
        [Range(0.5f, 10f)] public float comboSeconds = 3f;
        [Range(1, 10)] public int maxCombo = 5;

        [Header("Portales")]
        [Tooltip("Portales en total que se buscan al detectar la sala, con las puertas y ventanas.")]
        [Range(0, 10)] public int autoPortals = 4;
        [Tooltip("Al moverse el jugador por la sala, los portales automáticos cambian de sitio.")]
        public bool portalsFollow = true;
        [Tooltip("Metros que tiene que moverse para que cambien.")]
        [Range(0.5f, 5f)] public float portalFollowDistance = 1.5f;
        [Tooltip("Segundos de aviso (grieta, luz y gruñido) antes de abrirse.")]
        [Range(0.5f, 6f)] public float portalWarningSeconds = 1.5f;
        [Range(1f, 10f)] public float portalOpenSeconds = 3f;
        [Tooltip("Segundos que los cierra la palma al cielo; después se abren solos.")]
        [Range(1f, 30f)] public float palmCloseSeconds = 6f;
        [Tooltip("Segundos desde que se cierran con la palma hasta que se puede repetir.")]
        [Range(1f, 60f)] public float palmCooldownSeconds = 20f;
        [Tooltip("Parte del óvalo que queda bajo el suelo. Más, base más ancha y pegada al suelo.")]
        [Range(0f, 0.45f)] public float portalSunk = 0.25f;
        [Tooltip("Segundos de pinza apuntando a una pared para poner un portal.")]
        [Range(0.2f, 3f)] public float placePortalSeconds = 0.7f;
        [Tooltip("Segundos con la palma al cielo para cerrar o abrir todos.")]
        [Range(0.3f, 3f)] public float palmUpSeconds = 1f;

        [Header("Oclusión")]
        [Tooltip("Qué cosas reales tapan a los zombis.")]
        public OcclusionMode occlusion = OcclusionMode.RoomAndHands;

        [Header("Gore")]
        [Tooltip("0 ceniza, sin sangre; 1 poca y se borra sola; 2 normal, se borra en cada oleada; 3 mucha y permanente.")]
        [Range(0, 3)] public int gore = 3;
        public BloodColor bloodColor = BloodColor.Red;
        [Tooltip("Segundos que duran las manchas con el nivel 1.")]
        [Range(1f, 60f)] public float lowGoreStainSeconds = 10f;
        [Tooltip("Manchas a la vez; al pasarse desaparecen las más antiguas.")]
        [Range(10, 200)] public int maxStains = 120;
        [Tooltip("Trozos que quedan por el suelo a la vez, con los niveles 2 y 3.")]
        [Range(0, 80)] public int maxChunks = 40;
        [Tooltip("Segundos que duran los trozos.")]
        [Range(1f, 120f)] public float chunkSeconds = 20f;
        [Tooltip("Segundos que gotea una mancha del techo.")]
        [Range(0f, 60f)] public float ceilingDripSeconds = 10f;

        [Header("Disparo")]
        [Range(1f, 200f)] public float shotDamage = 25f;
        [Tooltip("Grados alrededor de la línea de tiro en los que también se acierta.")]
        [Range(0f, 20f)] public float aimAssistDegrees = 8f;
        [Tooltip("Distancia (m) al jugador desde la que un zombi cuenta como cercano: la ayuda crece hasta la de cerca.")]
        [Range(0.5f, 4f)] public float closeRange = 2f;
        [Tooltip("Grados de ayuda con los zombis pegados al jugador.")]
        [Range(0f, 60f)] public float closeAssistDegrees = 35f;
        [Tooltip("Con un zombi cerca, parte del golpe hacia arriba que basta para disparar.")]
        [Range(0.3f, 1f)] public float closeRecoilShare = 0.7f;
        [Tooltip("Segundos mínimos entre disparos con el gesto.")]
        [Range(0.05f, 2f)] public float shotInterval = 0.2f;
        [Tooltip("Dispara solo mientras se apunta, sin hacer el gesto.")]
        public bool autoFire;
        [Range(0.1f, 2f)] public float autoFireInterval = 0.4f;

        [Header("Poderes")]
        public PowerColor powerColor = PowerColor.Blue;
        [Tooltip("Segundos sin poderes después de cerrar el menú.")]
        [Range(0f, 2f)] public float powersAfterMenuSeconds = 0.5f;

        [Header("Rayo cargado")]
        [Tooltip("Segundos con las dos manos juntas para la carga completa.")]
        [Range(0.2f, 5f)] public float beamChargeSeconds = 1.2f;
        [Tooltip("Carga mínima para poder lanzarlo.")]
        [Range(0f, 1f)] public float beamMinCharge = 0.35f;
        [Range(1f, 500f)] public float beamMinDamage = 60f;
        [Range(1f, 500f)] public float beamMaxDamage = 150f;
        [Range(0.05f, 1f)] public float beamRadius = 0.25f;
        [Tooltip("Distancia (m) entre las palmas para empezar a cargar.")]
        [Range(0.1f, 0.6f)] public float beamHandsDistance = 0.28f;
        [Tooltip("Separación (m) que cancela la carga.")]
        [Range(0.2f, 1f)] public float beamCancelDistance = 0.45f;
        [Tooltip("Velocidad (m/s) de las manos hacia delante que lo lanza.")]
        [Range(0.2f, 3f)] public float beamPushSpeed = 0.7f;

        [Header("Escudo")]
        [Tooltip("Segundos que aguanta seguido.")]
        [Range(1f, 30f)] public float shieldSeconds = 4f;
        [Tooltip("Segundos para recargarlo entero.")]
        [Range(1f, 30f)] public float shieldRechargeSeconds = 6f;
        [Tooltip("Grados a cada lado de la dirección del puño que protege.")]
        [Range(10f, 180f)] public float shieldDegrees = 75f;

        [Header("Ataque definitivo")]
        [Tooltip("Segundos para llenar la barra solo con el tiempo.")]
        [Range(5f, 300f)] public float ultimateSeconds = 90f;
        [Tooltip("Zombis para llenar la barra solo con eliminaciones.")]
        [Range(1, 100)] public int ultimateKills = 15;
        [Tooltip("Segundos con el puño al cielo antes de poder abrir la mano.")]
        [Range(0.1f, 3f)] public float ultimateHoldSeconds = 0.5f;
        [Tooltip("Parte de la vida que quita al jefe final.")]
        [Range(0f, 1f)] public float ultimateBossShare = 0.35f;
        [Tooltip("Segundos que quedan cerrados los portales.")]
        [Range(0f, 20f)] public float ultimatePortalSeconds = 3f;

        [Header("Sonido")]
        [Range(0f, 1f)] public float volume = 0.6f;

        [Header("Rendimiento")]
        [Tooltip("Con pocos FPS baja el máximo de zombis y de manchas.")]
        public bool adaptivePerformance = true;
        public bool showPerformance;
        [Tooltip("Parte de la frecuencia de las gafas por debajo de la cual se ahorra.")]
        [Range(0.5f, 1f)] public float lowFpsShare = 0.85f;

        [Header("Paneles")]
        [Range(0.5f, 3f)] public float panelDistance = 1.3f;
        [Tooltip("Grados alrededor de una opción en los que también se elige.")]
        [Range(0f, 30f)] public float panelMagnetDegrees = 12f;

        [Header("Manos")]
        [Tooltip("Fuerza de la pinza (0 a 1) a partir de la cual se activa.")]
        [Range(0f, 1f)] public float pinchActivate = 0.9f;
        [Tooltip("Fuerza por debajo de la cual se suelta.")]
        [Range(0f, 1f)] public float pinchRelease = 0.6f;
        [Tooltip("Distancia (m) entre pulgar e índice que activa la pinza si las gafas no dan la fuerza.")]
        [Range(0.01f, 0.1f)] public float pinchActivateDistance = 0.035f;
        [Range(0.01f, 0.1f)] public float pinchReleaseDistance = 0.05f;
        [Tooltip("Un dedo está estirado por encima de este valor (0 cerrado, 1 recto).")]
        [Range(0.5f, 1f)] public float fingerOpen = 0.68f;
        [Tooltip("Un dedo está cerrado por debajo de este valor.")]
        [Range(0f, 0.5f)] public float fingerClosed = 0.4f;
        [Tooltip("Grados que tiene que subir de golpe el índice para disparar. Menos, más sensible.")]
        [Range(4f, 45f)] public float recoilDegrees = 12f;
        [Tooltip("Segundos en los que tiene que subirlos.")]
        [Range(0.05f, 0.5f)] public float recoilSeconds = 0.15f;
        [Tooltip("Grados que hay que bajar la mano para poder disparar otra vez.")]
        [Range(1f, 30f)] public float recoilResetDegrees = 6f;
        [Tooltip("Si la palma se mueve más (m) durante el golpe, es que se levanta el brazo y no dispara.")]
        [Range(0.02f, 0.5f)] public float recoilMaxMove = 0.12f;
        [Tooltip("Segundos sin ver ninguna mano antes de avisar.")]
        [Range(2f, 60f)] public float noHandsSeconds = 12f;

        [Tooltip("Escribe junto a cada mano la postura reconocida.")]
        public bool showHandPose;

        [Header("Menú de la muñeca")]
        [Tooltip("Con el menú abierto se paran los zombis y el tiempo. Si no, se puede cambiar todo con la partida en marcha.")]
        public bool menuPauses = true;
        [Tooltip("Segundos mirándose la palma izquierda para abrirlo.")]
        [Range(0.05f, 3f)] public float menuPalmSeconds = 0.3f;
        [Tooltip("Segundos de espera antes de cerrarlo al girar la muñeca.")]
        [Range(0f, 2f)] public float menuCloseSeconds = 0.35f;
        [Tooltip("Distancia (m) del índice derecho al rótulo MENÚ de la muñeca para abrirlo o cerrarlo.")]
        [Range(0.02f, 0.1f)] public float menuTouch = 0.04f;
        [Tooltip("Distancia (m) a la que se queda el menú abierto tocando el rótulo o desde el inicio.")]
        [Range(0.35f, 1.5f)] public float menuDistance = 0.55f;
        [Tooltip("Distancia (m) a la que un botón atrae el pellizco.")]
        [Range(0f, 0.1f)] public float menuMagnet = 0.035f;

        [Header("Editor sin gafas")]
        [Tooltip("Aula escaneada de ejemplo, con malla como la de las gafas: 0 y 1 oficinas, 2 salón, 3 dormitorio. Con −1 se usa testRoom.")]
        [Range(-1, 3)] public int testScan = 2;
        [Tooltip("Sala de ejemplo de Meta: 0, 3 y 6 dormitorios; 1, 2, 5 y 7 salones; 4 vacía; 8 y 9 oficinas.\nSin puerta: 2, 4, 5, 6 y 8. La 1 tiene un lado abierto.")]
        [Range(0, 9)] public int testRoom = 9;
        [Range(1f, 2f)] public float eyeHeight = 1.6f;
        [Range(0.5f, 6f)] public float walkSpeed = 2f;
        [Range(0.02f, 0.5f)] public float lookSpeed = 0.12f;

        /// <summary>Se avisa al cambiar algún valor, desde el Inspector o con NotifyChanged.</summary>
        public event Action Changed;

        public void NotifyChanged() => Changed?.Invoke();
        void OnValidate() => Changed?.Invoke();

        public static Color ColorOf(PowerColor color) => color switch
        {
            PowerColor.Red => new Color(1f, 0.3f, 0.2f), PowerColor.Purple => new Color(0.75f, 0.35f, 1f),
            PowerColor.Green => new Color(0.3f, 1f, 0.45f), PowerColor.Gold => new Color(1f, 0.78f, 0.25f),
            _ => new Color(0.35f, 0.8f, 1f)
        };

        public static Color ColorOf(BloodColor color) => color switch
        {
            BloodColor.Green => new Color(0.12f, 0.42f, 0.03f, 0.95f), BloodColor.Purple => new Color(0.32f, 0.04f, 0.45f, 0.95f),
            _ => new Color(0.5f, 0.005f, 0.01f, 0.97f)
        };

        static GameSettings s_Instance;
        static string s_Initial;   // valores al pulsar Play

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Remember() => s_Initial = JsonUtility.ToJson(Instance);

        /// <summary>Vuelve a los valores que había al pulsar Play.</summary>
        public void RestoreDefaults()
        {
            JsonUtility.FromJsonOverwrite(s_Initial, this);
            NotifyChanged();
        }

        public static GameSettings Instance
        {
            get
            {
                if (s_Instance == null) s_Instance = Resources.Load<GameSettings>("GameSettings");
                if (s_Instance == null)
                {
                    Debug.LogError("[AULA] Falta Assets/AulaZero/Resources/GameSettings.asset: se usan valores por defecto.");
                    s_Instance = CreateInstance<GameSettings>();
                }
                return s_Instance;
            }
        }
    }
}
