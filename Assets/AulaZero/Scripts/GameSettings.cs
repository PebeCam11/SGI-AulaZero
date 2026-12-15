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
        public bool showRoomDebug = true;
        [Range(0f, 1f)] public float debugFillAlpha = 0.12f;
        [Range(0f, 1f)] public float debugEdgeAlpha = 0.9f;
        [Tooltip("Altura aproximada (m) de las letras de cada superficie.")]
        [Range(0.02f, 0.2f)] public float debugLabelHeight = 0.06f;

        [Header("Panel de estado")]
        [Tooltip("Segundos que se ve el panel después de detectar la sala.")]
        [Range(1f, 60f)] public float panelSeconds = 12f;
        [Range(0.5f, 3f)] public float panelDistance = 1.3f;

        [Header("Manos")]
        [Tooltip("Fuerza de la pinza (0 a 1) a partir de la cual se activa.")]
        [Range(0f, 1f)] public float pinchActivate = 0.9f;
        [Tooltip("Fuerza por debajo de la cual se suelta.")]
        [Range(0f, 1f)] public float pinchRelease = 0.6f;
        [Tooltip("Segundos de pinza mantenida para ver u ocultar la depuración de la sala.")]
        [Range(0.1f, 2f)] public float debugPinchSeconds = 0.6f;
        [Tooltip("Segundos sin ver ninguna mano antes de avisar.")]
        [Range(2f, 60f)] public float noHandsSeconds = 12f;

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
