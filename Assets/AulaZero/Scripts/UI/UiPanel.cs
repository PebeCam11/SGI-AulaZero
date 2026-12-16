using System;
using System.Collections.Generic;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Panel con botones que se pulsan con un pellizco: junto al botón si la mano está cerca, o apuntando desde lejos.
    /// El botón más cercano atrae el pellizco dentro de un margen, se ilumina y crece. Cada pellizco pulsa una sola vez.
    /// El jugador está en el lado -Z.
    /// </summary>
    public class UiPanel
    {
        // Al pellizcar la mano se mueve: se pulsa lo que se señalaba un momento antes
        const float AimDelay = 0.1f;
        const float NearFront = 0.12f, NearBack = 0.07f;   // a esta distancia del panel cuenta la posición de los dedos

        const float AppearSeconds = 0.3f;
        // Capas, de atrás adelante
        const int Shapes = 1, Icons = 2, Buttons = 3, Edges = 4, Texts = 5, Dot = 6;

        static readonly Color s_BackTop = new(0.10f, 0.09f, 0.17f, 0.95f), s_BackBottom = new(0.03f, 0.03f, 0.06f, 0.95f);
        static readonly Color s_Edge = new(0.62f, 0.32f, 1f, 0.9f), s_EdgeLow = new(0.3f, 0.14f, 0.5f, 0.6f);
        static readonly Color s_Button = new(0.20f, 0.22f, 0.33f, 1f);
        static readonly Color s_Selected = new(0.16f, 0.42f, 0.36f, 1f);
        static readonly Color s_Hover = new(0.35f, 0.25f, 0.60f, 1f), s_Pressed = new(0.70f, 0.40f, 1.00f, 1f);

        class Button
        {
            public Rect rect;
            public Transform holder;
            public TextMesh text;
            public Material material;
            public Action action;
            public Func<bool> selected;
            public Color color, hover;
            public float flash, grow;
        }

        readonly List<Button> m_Buttons = new();
        readonly List<(TextMesh text, Func<string> value)> m_Values = new();
        readonly Queue<(float time, Button button)> m_History = new();
        readonly int m_Order;
        readonly Vector2 m_Size;
        readonly Transform m_Dot;
        readonly LineRenderer m_Ray;
        Button m_Hovered;
        float m_ShownAt;

        public Transform Root { get; }
        public bool IsVisible
        {
            get => Root.gameObject.activeSelf;
            set
            {
                if (!value && m_Ray != null) m_Ray.enabled = false;
                if (value && !IsVisible) m_ShownAt = Time.unscaledTime;
                m_History.Clear();
                Root.gameObject.SetActive(value);
            }
        }
        /// <summary>Texto del botón señalado, o null.</summary>
        public string HoveredLabel => m_Hovered?.text.text;

        public UiPanel(string name, Transform parent, Vector2 size, int order)
        {
            m_Order = order;
            m_Size = size;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            float radius = Mathf.Min(size.x, size.y) * 0.05f;
            UiShapes.Create("Fondo", Root, UiShapes.Rounded(size, radius, s_BackTop, s_BackBottom), Color.white, order);
            UiShapes.Create("Borde", Root, UiShapes.Frame(size, radius, radius * 0.12f, s_Edge, s_EdgeLow), Color.white, order + Shapes);
            m_Dot = WorldText.CreateBackground("Punto del pellizco", Root, Color.white, order + Dot).transform;
            m_Dot.localScale = Vector3.one * 0.006f;
            m_Ray = new GameObject("Rayo").AddComponent<LineRenderer>();
            m_Ray.transform.SetParent(parent, false);
            m_Ray.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            m_Ray.startColor = new Color(1f, 1f, 1f, 0.1f);
            m_Ray.endColor = new Color(1f, 1f, 1f, 0.8f);
            m_Ray.enabled = false;
        }

        // ---------------------------------------------------------------- construir

        public TextMesh AddText(Transform parent, string content, Vector2 position, TextAnchor anchor, float height)
        {
            var text = WorldText.Create("Texto", parent, height);
            text.text = content;
            text.anchor = anchor;
            text.transform.localPosition = new Vector3(position.x, position.y, -0.001f);
            text.GetComponent<MeshRenderer>().sortingOrder = m_Order + Texts;
            return text;
        }

        public TextMesh AddValue(Transform parent, Func<string> value, Vector2 position, TextAnchor anchor, float height)
        {
            var text = AddText(parent, "", position, anchor, height);
            m_Values.Add((text, value));
            return text;
        }

        /// <summary>Tarjeta de fondo, sin acción.</summary>
        public void AddCard(Rect rect, float radius, Color top, Color bottom) =>
            UiShapes.Create("Tarjeta", Root, UiShapes.Rounded(rect.size, radius, top, bottom), Color.white, m_Order + Shapes).transform.localPosition = rect.center;

        public void AddIcon(Mesh mesh, Vector2 position, Color color) =>
            UiShapes.Create("Icono", Root, mesh, color, m_Order + Icons).transform.localPosition = position;

        /// <summary>Cabecera roja que chorrea, con el título y, si no es "", un subtítulo.</summary>
        public void AddHeader(string title, string subtitle, float titleHeight)
        {
            const float height = 0.19f;
            float width = m_Size.x - 0.04f, y = m_Size.y * 0.5f - 0.02f - height * 0.5f;
            Color top = new(0.78f, 0.07f, 0.09f), bottom = new(0.36f, 0.02f, 0.06f);
            // Goterones: más largos en los lados, donde no hay texto debajo
            foreach (var (x, wide, length) in new[] { (-0.46f, 0.024f, 0.10f), (-0.425f, 0.016f, 0.055f), (-0.36f, 0.02f, 0.035f), (-0.1f, 0.014f, 0.02f),
                                                      (0.14f, 0.018f, 0.024f), (0.37f, 0.016f, 0.045f), (0.415f, 0.026f, 0.085f), (0.46f, 0.016f, 0.04f) })
                AddCard(new Rect(x * width - wide * 0.5f, y - height * 0.5f - length, wide, length + 0.02f), wide * 0.5f, bottom, bottom);
            AddCard(new Rect(-width * 0.5f, y - height * 0.5f, width, height), 0.03f, top, bottom);
            bool two = subtitle != "";
            AddText(Root, title, new Vector2(0f, y + (two ? 0.028f : 0f)), TextAnchor.MiddleCenter, titleHeight).fontStyle = FontStyle.Bold;
            if (two) AddText(Root, subtitle, new Vector2(0f, y - 0.058f), TextAnchor.MiddleCenter, 0.034f).color = new Color(1f, 0.78f, 0.7f);
        }

        /// <param name="value">Si no es null, el rótulo se actualiza solo.</param>
        /// <param name="caption">Segunda línea, más pequeña, debajo del rótulo.</param>
        public void AddButton(Transform parent, Rect rect, string label, Action action, Func<string> value = null,
                              Func<bool> selected = null, float textHeight = 0.011f, Color? color = null, Func<string> caption = null)
        {
            var holder = new GameObject($"Botón {label}").transform;
            holder.SetParent(parent, false);
            holder.localPosition = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * 0.22f;
            var back = UiShapes.Create("Fondo", holder, UiShapes.Rounded(rect.size, radius, Color.white, new Color(0.62f, 0.62f, 0.7f)), s_Button, m_Order + Buttons);
            UiShapes.Create("Borde", holder, UiShapes.Frame(rect.size, radius, radius * 0.12f, new Color(1f, 1f, 1f, 0.45f), new Color(1f, 1f, 1f, 0.08f)), Color.white, m_Order + Edges);
            var text = AddText(holder, label, Vector2.up * (caption != null ? rect.height * 0.14f : 0f), TextAnchor.MiddleCenter, textHeight);
            if (caption != null)
            {
                text.fontStyle = FontStyle.Bold;
                AddValue(holder, caption, Vector2.down * (rect.height * 0.22f), TextAnchor.MiddleCenter, 0.021f).color = new Color(1f, 1f, 1f, 0.85f);
            }
            if (value != null) m_Values.Add((text, value));
            m_Buttons.Add(new Button { rect = rect, holder = holder, text = text, material = back.sharedMaterial, action = action, selected = selected, color = color ?? s_Button,
                hover = color.HasValue ? Color.Lerp(color.Value, Color.white, 0.3f) : s_Hover });
        }

        // ---------------------------------------------------------------- usar

        /// <summary>Crece al aparecer: se pasa un poco y vuelve.</summary>
        public void Animate()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - m_ShownAt) / AppearSeconds) - 1f;
            Root.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, 1f + t * t * (2.7f * t + 1.7f));
        }

        /// <summary>Señala y pulsa con una mano. magnet: distancia (m) a la que un botón atrae.</summary>
        public void Tick(Hand hand, float magnet)
        {
            var state = hand.State;
            bool pointing = TryPoint(state, out var point, out bool near);
            m_Hovered = pointing ? Nearest(point, magnet) : null;
            m_Dot.gameObject.SetActive(pointing && m_Hovered != null);
            m_Dot.localPosition = new Vector3(point.x, point.y, -0.002f);
            m_Ray.enabled = pointing && !near && m_Hovered != null;
            if (m_Ray.enabled)
            {
                m_Ray.widthMultiplier = 0.003f;
                m_Ray.SetPosition(0, state.palm);
                m_Ray.SetPosition(1, Root.TransformPoint(point));
            }

            float now = Time.unscaledTime;
            m_History.Enqueue((now, m_Hovered));
            while (m_History.Count > 1 && now - m_History.Peek().time > AimDelay) m_History.Dequeue();
            // En el simulador el clic en pistola dispara: también vale
            if (hand.PinchDown || (state.simulated && hand.TriggerDown)) Press(m_History.Peek().button ?? m_Hovered);

            foreach (var button in m_Buttons)
            {
                if (!button.holder.gameObject.activeInHierarchy) continue;
                button.flash = Mathf.MoveTowards(button.flash, 0f, Time.unscaledDeltaTime * 4f);
                button.grow = Mathf.MoveTowards(button.grow, button == m_Hovered ? 1f : 0f, Time.unscaledDeltaTime * 10f);
                button.holder.localScale = Vector3.one * (1f + 0.08f * button.grow);
                var idle = button.selected != null && button.selected() ? s_Selected : button.color;
                button.material.color = Color.Lerp(Color.Lerp(idle, button.hover, button.grow), s_Pressed, button.flash);
            }
            foreach (var (text, value) in m_Values) if (text.gameObject.activeInHierarchy) text.text = value();
        }

        /// <summary>Punto señalado en los ejes del panel.</summary>
        bool TryPoint(in HandState state, out Vector2 point, out bool near)
        {
            point = default;
            near = false;
            if (!state.tracked) return false;
            var fingers = Root.InverseTransformPoint(state.pinchPoint);
            if (!state.simulated && fingers.z > -NearFront && fingers.z < NearBack && Nearest(fingers, 0.06f) != null)
            {
                point = fingers;
                return near = true;
            }
            if (!state.hasPointer || !new Plane(Root.forward, Root.position).Raycast(state.pointer, out float distance)) return false;
            point = Root.InverseTransformPoint(state.pointer.GetPoint(distance));
            return true;
        }

        Button Nearest(Vector2 point, float magnet)
        {
            Button best = null;
            float bestDistance = magnet;
            foreach (var button in m_Buttons)
            {
                if (!button.holder.gameObject.activeInHierarchy) continue;
                var rect = button.rect;
                var outside = new Vector2(Mathf.Max(rect.xMin - point.x, 0f, point.x - rect.xMax),
                                          Mathf.Max(rect.yMin - point.y, 0f, point.y - rect.yMax));
                if (outside.magnitude > bestDistance) continue;
                (best, bestDistance) = (button, outside.magnitude);
            }
            return best;
        }

        void Press(Button button)
        {
            if (button == null || !button.holder.gameObject.activeInHierarchy) return;
            button.flash = 1f;
            Sfx.Play(Sound.Click, Root.position, 0.8f);
            button.action();
            GameSettings.Instance.NotifyChanged();
        }

        /// <summary>Pulsa el primer botón a la vista.</summary>
        public void PressFirst() => Press(m_Buttons.Find(b => b.holder.gameObject.activeInHierarchy));

        /// <summary>Centro de un botón en el mundo, por su rótulo. Para las pruebas.</summary>
        public bool TryFind(string label, out Vector3 position)
        {
            var button = m_Buttons.Find(b => b.holder.gameObject.activeInHierarchy && (b.holder.name == $"Botón {label}" || b.text.text == label));
            position = button != null ? button.holder.position : default;
            return button != null;
        }
    }
}
