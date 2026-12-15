using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AulaZero
{
    /// <summary>
    /// Vista de depuración: cada plano y mueble con su color, nombre y medidas, y la malla de las gafas completa.
    /// Empieza según GameSettings.showRoomDebug y se cambia con la tecla M o desde el menú. Oculta, la sala conserva sus colisiones.
    /// </summary>
    public class RoomDebugView : MonoBehaviour
    {
        public Material surfaceMaterial;
        [Tooltip("Mallas de la sala real, que solo se ven con la depuración.")]
        public EffectMesh[] realMeshes;

        static readonly int s_Color = Shader.PropertyToID("_Color");
        static readonly int s_FillAlpha = Shader.PropertyToID("_FillAlpha");
        static readonly int s_EdgeAlpha = Shader.PropertyToID("_EdgeAlpha");
        static readonly int s_ShowMesh = Shader.PropertyToID("_SalaShowAll");   // la lee el shader de la malla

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

        readonly List<GameObject> m_Visuals = new();
        readonly List<(TextMesh text, RoomSurface surface)> m_Labels = new();
        GameSettings m_Settings;
        bool m_Show, m_LastSetting;

        public bool IsVisible => m_Show;

        void OnEnable()
        {
            m_Settings = GameSettings.Instance;
            m_Show = m_LastSetting = m_Settings.showRoomDebug;
            m_Settings.Changed += Apply;
            RoomModel.WhenReady(Build);
        }

        void OnDisable()
        {
            m_Settings.Changed -= Apply;
            RoomModel.CancelWhenReady(Build);
            Shader.SetGlobalFloat(s_ShowMesh, 0f);
            Clear();
        }

        void Clear()
        {
            foreach (var visual in m_Visuals) Destroy(visual);
            m_Visuals.Clear();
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
                visual.name = $"Depuración {name}";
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
                m_Visuals.Add(visual);

                var label = WorldText.Create($"Etiqueta {name}", surface.Transform, m_Settings.debugLabelHeight);
                label.text = $"{name}\n{size.x:0.00}×{size.y:0.00} m" + (surface.IsFurniture ? $", alto {size.z:0.00} m" : "");
                label.color = color;
                m_Visuals.Add(label.gameObject);
                m_Labels.Add((label, surface));
            }
            Apply();
        }

        void Apply()
        {
            if (!Application.isPlaying) return;
            // La tecla M no toca el asset; si el ajuste cambia en el Inspector, manda el ajuste
            if (m_LastSetting != m_Settings.showRoomDebug) m_Show = m_LastSetting = m_Settings.showRoomDebug;
            Shader.SetGlobalFloat(s_ShowMesh, m_Show ? 1f : 0f);
            foreach (var mesh in realMeshes) mesh.HideMesh = !m_Show;
            Shader.SetGlobalFloat(s_FillAlpha, m_Settings.debugFillAlpha);
            Shader.SetGlobalFloat(s_EdgeAlpha, m_Settings.debugEdgeAlpha);
            foreach (var visual in m_Visuals) visual.SetActive(m_Show);
            foreach (var (text, _) in m_Labels) WorldText.SetHeight(text, m_Settings.debugLabelHeight);
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) Toggle();
        }

        public void Toggle()
        {
            m_Show = !m_Show;
            Apply();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || !m_Show) return;
            foreach (var (text, surface) in m_Labels)
            {
                // Planos: junto al centro, hacia dentro. Muebles: encima.
                text.transform.position = surface.Center + (surface.IsFurniture
                    ? Vector3.up * (surface.Size.z * 0.5f + 0.12f)
                    : surface.Normal * 0.05f);
                WorldText.Face(text.transform, cam.transform.position);
            }
        }
    }
}
