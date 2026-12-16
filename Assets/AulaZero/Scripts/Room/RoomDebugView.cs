using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AulaZero
{
    public enum RoomViewMode { Hidden, Soft, Full, Labels }

    /// <summary>
    /// La sala que han capturado las gafas, oculta al pulsar Play y a la vista si se pide: la malla completa, que aparece con una
    /// onda desde el jugador, y en el modo Labels también cada plano y mueble con su nombre y medidas. Si el escaneo no
    /// trae malla se ven los planos y los muebles. El modo está en GameSettings.roomView (tecla M o el menú). Oculta,
    /// la sala conserva sus colisiones.
    /// </summary>
    public class RoomDebugView : MonoBehaviour
    {
        const float WaveReach = 9f;   // hasta dónde llega la onda (m)

        public Material surfaceMaterial;
        [Tooltip("Malla completa de las gafas.")]
        public EffectMesh scanMesh;
        [Tooltip("Planos y muebles reales de respaldo: no se dibujan, solo dan colisiones.")]
        public EffectMesh realPlanes;

        static readonly int s_Color = Shader.PropertyToID("_Color");
        static readonly int s_FillAlpha = Shader.PropertyToID("_FillAlpha");
        static readonly int s_EdgeAlpha = Shader.PropertyToID("_EdgeAlpha");
        static readonly int s_Mesh = Shader.PropertyToID("_AulaMesh");
        static readonly int s_Wave = Shader.PropertyToID("_AulaWave");
        static readonly int s_Levels = Shader.PropertyToID("_AulaLevels");

        static readonly Dictionary<SurfaceType, (string name, Color color)> s_Style = new()
        {
            { SurfaceType.Floor, ("Suelo", new Color(0.20f, 0.85f, 0.35f)) },
            { SurfaceType.Ceiling, ("Techo", new Color(0.70f, 0.40f, 1.00f)) },
            { SurfaceType.Wall, ("Pared", new Color(0.25f, 0.55f, 1.00f)) },
            { SurfaceType.Door, ("Puerta", new Color(1.00f, 0.95f, 0.20f)) },
            { SurfaceType.Window, ("Ventana", new Color(0.30f, 0.95f, 0.95f)) },
            { SurfaceType.WallArt, ("Cuadro", new Color(0.90f, 0.75f, 0.60f)) },
            { SurfaceType.Table, ("Mesa", new Color(1.00f, 0.60f, 0.15f)) },
            { SurfaceType.Seat, ("Sofá", new Color(1.00f, 0.30f, 0.30f)) },
            { SurfaceType.Storage, ("Mueble", new Color(0.75f, 0.50f, 0.30f)) },
            { SurfaceType.Bed, ("Cama", new Color(1.00f, 0.50f, 0.80f)) },
            { SurfaceType.Screen, ("Pantalla", new Color(0.55f, 0.70f, 0.85f)) },
            { SurfaceType.Lamp, ("Lámpara", new Color(1.00f, 0.85f, 0.50f)) },
            { SurfaceType.Plant, ("Planta", new Color(0.50f, 0.80f, 0.25f)) },
            { SurfaceType.Other, ("Otro", new Color(0.80f, 0.80f, 0.80f)) },
        };

        readonly List<GameObject> m_Planes = new();
        readonly List<(TextMesh text, RoomSurface surface)> m_Labels = new();
        GameSettings m_Settings;
        Vector3 m_WaveCenter;
        float m_WaveStart;

        /// <summary>La malla (o los planos, si no la hay) se está dibujando.</summary>
        public bool IsVisible => RoomModel.IsReady && m_Settings.roomView != RoomViewMode.Hidden;
        /// <summary>Visibilidad actual de las líneas, de 0 a 1.</summary>
        public float MeshAlpha { get; private set; }

        void OnEnable()
        {
            m_Settings = GameSettings.Instance;
            m_Settings.Changed += Apply;
            RoomModel.WhenReady(Build);
        }

        void OnDisable()
        {
            m_Settings.Changed -= Apply;
            RoomModel.CancelWhenReady(Build);
            Clear();
        }

        void Clear()
        {
            foreach (var plane in m_Planes) Destroy(plane);
            foreach (var (text, _) in m_Labels) if (text != null) Destroy(text.gameObject);
            m_Planes.Clear();
            m_Labels.Clear();
        }

        void Build()
        {
            Clear();
            foreach (var surface in RoomModel.Surfaces)
            {
                var (name, color) = s_Style[surface.Type];
                var size = surface.Size;

                var visual = GameObject.CreatePrimitive(surface.IsFurniture ? PrimitiveType.Cube : PrimitiveType.Quad);
                visual.name = $"Plano {name}";
                Destroy(visual.GetComponent<Collider>());
                // Hijo del ancla para moverse con ella
                visual.transform.SetParent(surface.Transform, false);
                visual.transform.position = surface.Center;
                visual.transform.localScale = surface.IsFurniture ? size : new Vector3(size.x, size.y, 1f);
                var block = new MaterialPropertyBlock();
                block.SetColor(s_Color, color);
                var renderer = visual.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = surfaceMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.SetPropertyBlock(block);
                m_Planes.Add(visual);

                var label = WorldText.Create($"Etiqueta {name}", surface.Transform, m_Settings.debugLabelHeight);
                label.text = $"{name}\n{size.x:0.00}×{size.y:0.00} m" + (surface.IsFurniture ? $", alto {size.z:0.00} m" : "");
                label.color = color;
                m_Labels.Add((label, surface));
            }
            Shader.SetGlobalVector(s_Levels, new Vector4(RoomModel.FloorY, RoomModel.FloorY + RoomModel.CeilingHeight));
            Reveal();
            Apply();
        }

        /// <summary>La malla se descubre con una onda que sale del jugador.</summary>
        public void Reveal()
        {
            m_WaveCenter = Camera.main.transform.position;
            m_WaveStart = Time.unscaledTime;
            if (IsVisible) Sfx.PlayUi(Sound.Scan, 0.8f);
        }

        void Apply()
        {
            if (!Application.isPlaying) return;
            bool visible = m_Settings.roomView != RoomViewMode.Hidden, labels = m_Settings.roomView == RoomViewMode.Labels;
            scanMesh.HideMesh = !visible;
            realPlanes.HideMesh = true;
            Shader.SetGlobalFloat(s_FillAlpha, m_Settings.debugFillAlpha);
            Shader.SetGlobalFloat(s_EdgeAlpha, m_Settings.debugEdgeAlpha);
            // Al salir de Play algunos ya se han destruido
            foreach (var plane in m_Planes) if (plane != null) plane.SetActive(visible && (labels || RoomModel.ScanMesh == null));
            foreach (var (text, _) in m_Labels)
            {
                if (text == null) continue;
                text.gameObject.SetActive(labels);
                WorldText.SetHeight(text, m_Settings.debugLabelHeight);
            }
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
            {
                m_Settings.roomView = (RoomViewMode)(((int)m_Settings.roomView + 1) % 4);
                m_Settings.NotifyChanged();
            }

            // Entera antes de jugar; durante la partida, más discreta
            float goal = !IsVisible ? 0f
                : !GameDirector.IsRunning ? m_Settings.meshAlphaStart
                : m_Settings.roomView == RoomViewMode.Soft ? m_Settings.meshAlphaSoft : m_Settings.meshAlphaFull;
            MeshAlpha = Mathf.MoveTowards(MeshAlpha, goal, Time.unscaledDeltaTime);
            float wave = (Time.unscaledTime - m_WaveStart) / m_Settings.meshRevealSeconds * WaveReach;
            Shader.SetGlobalFloat(s_Mesh, MeshAlpha);
            Shader.SetGlobalVector(s_Wave, new Vector4(m_WaveCenter.x, m_WaveCenter.y, m_WaveCenter.z, wave > WaveReach ? 1000f : wave));
        }

        void LateUpdate()
        {
            if (m_Settings.roomView != RoomViewMode.Labels) return;
            foreach (var (text, surface) in m_Labels)
            {
                // Planos: junto al centro, hacia dentro. Muebles: encima.
                text.transform.position = surface.Center + (surface.IsFurniture
                    ? Vector3.up * (surface.Size.z * 0.5f + 0.12f)
                    : surface.Normal * 0.05f);
                WorldText.Face(text.transform, Camera.main.transform.position);
            }
        }
    }
}
