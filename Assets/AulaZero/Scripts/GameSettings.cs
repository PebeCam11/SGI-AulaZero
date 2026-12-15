using System;
using UnityEngine;

namespace AulaZero
{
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

        [Header("Sala · depuración")]
        [Tooltip("Ver la sala detectada al empezar. Durante Play se cambia con la tecla M.")]
        public bool showRoomDebug;
        [Range(0f, 1f)] public float debugFillAlpha = 0.12f;
        [Range(0f, 1f)] public float debugEdgeAlpha = 0.9f;
        [Tooltip("Altura aproximada (m) de las letras de cada superficie.")]
        [Range(0.02f, 0.2f)] public float debugLabelHeight = 0.06f;

        [Header("Zombis · aparición")]
        [Tooltip("Zombis a la vez en la sala.")]
        [Range(0, 12)] public int maxZombies = 3;
        [Tooltip("Segundos desde que se detecta la sala hasta el primero.")]
        [Range(0f, 30f)] public float firstZombieDelay = 6f;
        [Tooltip("Segundos entre uno y el siguiente.")]
        [Range(0.5f, 30f)] public float zombieInterval = 4f;
        [Tooltip("Distancia mínima (m) al jugador al aparecer, si la sala lo permite.")]
        [Range(1f, 6f)] public float zombieMinSpawnDistance = 2.5f;

        [Header("Zombis · cuerpo")]
        [Tooltip("Altura del zombi respecto a la del techo.")]
        [Range(0.3f, 0.8f)] public float zombieCeilingRatio = 0.55f;
        [Range(0.5f, 1.5f)] public float zombieMinHeight = 0.9f;
        [Range(1f, 2f)] public float zombieMaxHeight = 1.6f;
        [Range(1f, 500f)] public float zombieHealth = 50f;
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

        [Header("Zombis · ataque")]
        [Tooltip("Vida que quita cada golpe.")]
        [Range(0f, 100f)] public float zombieDamage = 10f;
        [Tooltip("Segundos entre golpes.")]
        [Range(0.3f, 5f)] public float zombieAttackInterval = 1.5f;
        [Tooltip("Distancia (m) hasta la que alcanza un golpe.")]
        [Range(0.5f, 2.5f)] public float zombieAttackRange = 1.2f;

        [Header("Jugador")]
        [Range(10f, 500f)] public float playerHealth = 100f;
        [Tooltip("Segundos desde que muere hasta que reaparece.")]
        [Range(1f, 15f)] public float respawnSeconds = 5f;

        [Header("Portales")]
        [Tooltip("Portales en total que se buscan al detectar la sala, con las puertas y ventanas.")]
        [Range(0, 10)] public int autoPortals = 4;
        [Tooltip("Segundos de aviso (grieta, luz y gruñido) antes de abrirse.")]
        [Range(0.5f, 6f)] public float portalWarningSeconds = 2f;
        [Range(1f, 10f)] public float portalOpenSeconds = 3f;
        [Tooltip("Segundos de pinza apuntando a una pared para poner un portal.")]
        [Range(0.2f, 3f)] public float placePortalSeconds = 0.7f;
        [Tooltip("Segundos con la palma al cielo para cerrar o abrir todos.")]
        [Range(0.3f, 3f)] public float palmUpSeconds = 1f;

        [Header("Oclusión")]
        [Tooltip("Qué cosas reales tapan a los zombis.")]
        public OcclusionMode occlusion = OcclusionMode.RoomAndHands;

        [Header("Sangre")]
        [Tooltip("0 sin sangre, 1 normal, 2 mucha.")]
        [Range(0, 2)] public int bloodAmount = 1;
        [Tooltip("Manchas a la vez; al pasarse desaparecen las más antiguas.")]
        [Range(10, 200)] public int maxStains = 60;
        [Tooltip("Segundos que gotea una mancha del techo.")]
        [Range(0f, 60f)] public float ceilingDripSeconds = 10f;

        [Header("Disparo")]
        [Range(1f, 200f)] public float shotDamage = 25f;
        [Tooltip("Grados alrededor de la línea de tiro en los que también se acierta.")]
        [Range(0f, 20f)] public float aimAssistDegrees = 8f;
        [Tooltip("Segundos mínimos entre disparos con el pulgar.")]
        [Range(0.05f, 2f)] public float shotInterval = 0.2f;
        [Tooltip("Dispara solo mientras se apunta, sin bajar el pulgar.")]
        public bool autoFire;
        [Range(0.1f, 2f)] public float autoFireInterval = 0.4f;

        [Header("Panel de estado")]
        [Tooltip("Segundos que se ve el panel después de detectar la sala.")]
        [Range(1f, 60f)] public float panelSeconds = 6f;
        [Range(0.5f, 3f)] public float panelDistance = 1.3f;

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
        [Tooltip("Distancia (m) del pulgar al índice a la que dispara la pistola.")]
        [Range(0.01f, 0.1f)] public float thumbDownDistance = 0.035f;
        [Tooltip("Distancia a la que el pulgar vuelve a estar listo.")]
        [Range(0.01f, 0.1f)] public float thumbUpDistance = 0.05f;
        [Tooltip("Segundos sin ver ninguna mano antes de avisar.")]
        [Range(2f, 60f)] public float noHandsSeconds = 12f;

        [Header("Menú")]
        [Tooltip("Segundos con la palma izquierda hacia la cara para abrirlo o cerrarlo.")]
        [Range(0.2f, 3f)] public float menuPalmSeconds = 0.8f;
        [Range(0.3f, 1f)] public float menuDistance = 0.5f;

        [Header("Editor sin gafas")]
        [Tooltip("Sala de ejemplo de Meta: 0, 3 y 6 dormitorios; 1, 2, 5 y 7 salones; 4 vacía; 8 y 9 oficinas.\nSin puerta: 2, 4, 5, 6 y 8. La 1 tiene un lado abierto.")]
        [Range(0, 9)] public int testRoom = 9;
        [Range(1f, 2f)] public float eyeHeight = 1.6f;
        [Range(0.5f, 6f)] public float walkSpeed = 2f;
        [Range(0.02f, 0.5f)] public float lookSpeed = 0.12f;

        /// <summary>Se avisa al cambiar algún valor, desde el Inspector o con NotifyChanged.</summary>
        public event Action Changed;

        public void NotifyChanged() => Changed?.Invoke();
        void OnValidate() => Changed?.Invoke();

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
