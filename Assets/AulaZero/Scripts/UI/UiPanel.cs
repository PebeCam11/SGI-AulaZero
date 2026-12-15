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

        static readonly Color s_Back = new(0.05f, 0.06f, 0.09f, 0.92f), s_Button = new(0.17f, 0.20f, 0.28f, 1f);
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
            public float flash, grow;
        }

        readonly List<Button> m_Buttons = new();
        readonly List<(TextMesh text, Func<string> value)> m_Values = new();
        readonly Queue<(float time, Button button)> m_History = new();
        readonly int m_Order;
        readonly Transform m_Dot;
        readonly LineRenderer m_Ray;
        Button m_Hovered;

        public Transform Root { get; }
        public bool IsVisible
        {
            get => Root.gameObject.activeSelf;
            set
            {
                if (!value && m_Ray != null) m_Ray.enabled = false;
                m_History.Clear();
                Root.gameObject.SetActive(value);
            }
        }
        /// <summary>Texto del botón señalado, o null.</summary>
        public string HoveredLabel => m_Hovered?.text.text;

        public UiPanel(string name, Transform parent, Vector2 size, int order)
        {
            m_Order = order;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            var back = WorldText.CreateBackground("Fondo", Root, s_Back, order);
            back.transform.localScale = new Vector3(size.x, size.y, 1f);
            m_Dot = WorldText.CreateBackground("Punto del pellizco", Root, Color.white, order + 3).transform;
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
            text.GetComponent<MeshRenderer>().sortingOrder = m_Order + 2;
            return text;
        }

        public TextMesh AddValue(Transform parent, Func<string> value, Vector2 position, TextAnchor anchor, float height)
        {
            var text = AddText(parent, "", position, anchor, height);
            m_Values.Add((text, value));
            return text;
        }

        /// <param name="value">Si no es null, el rótulo se actualiza solo.</param>
        public void AddButton(Transform parent, Rect rect, string label, Action action, Func<string> value = null,
                              Func<bool> selected = null, float textHeight = 0.011f)
        {
            var holder = new GameObject($"Botón {label}").transform;
            holder.SetParent(parent, false);
            holder.localPosition = rect.center;
            var back = WorldText.CreateBackground("Fondo", holder, s_Button, m_Order + 1);
            back.transform.localScale = new Vector3(rect.width, rect.height, 1f);
            var text = AddText(holder, label, Vector2.zero, TextAnchor.MiddleCenter, textHeight);
            if (value != null) m_Values.Add((text, value));
            m_Buttons.Add(new Button { rect = rect, holder = holder, text = text, material = back.sharedMaterial, action = action, selected = selected });
        }

        // ---------------------------------------------------------------- usar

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
            // En el simulador el clic en pistola baja el pulgar: también vale
            if (hand.PinchDown || (state.simulated && hand.TriggerDown)) Press(m_History.Peek().button ?? m_Hovered);

            foreach (var button in m_Buttons)
            {
                if (!button.holder.gameObject.activeInHierarchy) continue;
                button.flash = Mathf.MoveTowards(button.flash, 0f, Time.unscaledDeltaTime * 4f);
                button.grow = Mathf.MoveTowards(button.grow, button == m_Hovered ? 1f : 0f, Time.unscaledDeltaTime * 10f);
                button.holder.localScale = Vector3.one * (1f + 0.08f * button.grow);
                var idle = button.selected != null && button.selected() ? s_Selected : s_Button;
                button.material.color = Color.Lerp(Color.Lerp(idle, s_Hover, button.grow), s_Pressed, button.flash);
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
