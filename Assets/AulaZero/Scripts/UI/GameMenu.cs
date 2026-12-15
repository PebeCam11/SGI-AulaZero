using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AulaZero
{
    /// <summary>
    /// Menú para cambiar la partida en directo. Se abre y se cierra manteniendo la palma izquierda hacia la cara
    /// (tecla Tab en el editor) y deja el juego en pausa. Los botones se pulsan con la punta del índice, o apuntando
    /// y cerrando la pinza; sin gafas, con el ratón.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GameMenu : MonoBehaviour
    {
        const float Width = 0.46f, RowHeight = 0.036f, ButtonHeight = 0.03f, Padding = 0.02f;
        const float PokeReady = -0.02f, PokeDepth = 0.04f;   // delante del panel se prepara; al cruzarlo, pulsa

        public PortalManager portals;
        public RoomDebugView roomView;
        public Blood blood;

        static readonly Color s_Panel = new(0.05f, 0.06f, 0.09f, 0.92f), s_Button = new(0.17f, 0.20f, 0.28f, 1f);
        static readonly Color s_Hover = new(0.35f, 0.25f, 0.60f, 1f), s_Pressed = new(0.70f, 0.40f, 1.00f, 1f);

        class Button
        {
            public Rect rect;
            public Action action;
            public Material material;
            public float flash;
        }

        readonly List<Button> m_Buttons = new();
        readonly List<(TextMesh text, Func<string> value)> m_Values = new();
        readonly bool[] m_PokeArmed = new bool[2];
        Transform m_Panel;
        float m_Height, m_RowY, m_PalmTime;

        public bool IsOpen => m_Panel != null && m_Panel.gameObject.activeSelf;

        void OnDisable()
        {
            Time.timeScale = 1f;
            // Lo cambiado en el menú vale para esta partida: no debe quedarse en el asset
            if (m_Panel != null) GameSettings.Instance.RestoreDefaults();
        }

        void Build()
        {
            var settings = GameSettings.Instance;
            m_Panel = new GameObject("Panel del menú").transform;
            m_Panel.SetParent(transform, false);
            const int rows = 14;
            m_Height = rows * RowHeight + Padding * 2f;
            m_RowY = m_Height * 0.5f - Padding - RowHeight * 0.5f;
            Quad(new Rect(-Width * 0.5f, -m_Height * 0.5f, Width, m_Height), s_Panel, 20);

            Text("AULA ZERO · EN PAUSA", 0f, TextAnchor.MiddleCenter, 0.02f);
            NextRow();
            Number("Zombis a la vez", () => settings.maxZombies, v => settings.maxZombies = Mathf.RoundToInt(v), 1f, 1f, 10f, "0");
            Number("Velocidad (m/s)", () => settings.zombieSpeed, v => settings.zombieSpeed = v, 0.1f, 0.2f, 2f, "0.0");
            Number("Tamaño (% del techo)", () => settings.zombieCeilingRatio * 100f, v => settings.zombieCeilingRatio = v / 100f, 5f, 30f, 80f, "0");
            Number("Daño de los zombis", () => settings.zombieDamage, v => settings.zombieDamage = v, 5f, 0f, 50f, "0");
            Number("Segundos entre zombis", () => settings.zombieInterval, v => settings.zombieInterval = v, 1f, 1f, 15f, "0");
            Number("Ayuda al apuntar (°)", () => settings.aimAssistDegrees, v => settings.aimAssistDegrees = v, 2f, 0f, 20f, "0");
            Number("Sangre", () => settings.bloodAmount, v => settings.bloodAmount = Mathf.RoundToInt(v), 1f, 0f, 2f, "0");
            Choice("Disparo", () => settings.autoFire ? "Automático" : "Con el pulgar", () => settings.autoFire = !settings.autoFire);
            Choice("Lo real tapa", () => settings.occlusion switch
            {
                OcclusionMode.None => "Nada", OcclusionMode.Room => "La sala", _ => "Sala y manos"
            }, () => settings.occlusion = (OcclusionMode)(((int)settings.occlusion + 1) % 3));
            Choice("Portales", () => portals.AreOpen ? "Abiertos" : "Cerrados", () => portals.SetOpen(!portals.AreOpen));
            Choice("Ver sala detectada", () => roomView.IsVisible ? "Sí" : "No", roomView.Toggle);

            float third = (Width - Padding * 2f) / 3f;
            AddButton(Cell(-third, third), "Quitar portales", () => portals.RemovePlaced());
            AddButton(Cell(0f, third), "Valores iniciales", settings.RestoreDefaults);
            AddButton(Cell(third, third), "Limpiar sangre", blood.Clear);
            NextRow();
            float half = (Width - Padding * 2f) / 2f;
            AddButton(Cell(-half * 0.5f, half), "Reiniciar partida", () => { Player.Instance.Restart(); Close(); });
            AddButton(Cell(half * 0.5f, half), "Seguir jugando", Close);
        }

        // ---------------------------------------------------------------- filas

        void NextRow() => m_RowY -= RowHeight;

        Rect Cell(float x, float width) => new(x - width * 0.5f + 0.003f, m_RowY - ButtonHeight * 0.5f, width - 0.006f, ButtonHeight);

        void Number(string label, Func<float> get, Action<float> set, float step, float min, float max, string format)
        {
            Text(label, -Width * 0.5f + Padding, TextAnchor.MiddleLeft, 0.015f);
            AddButton(Cell(0.07f, 0.05f), "−", () => set(Mathf.Clamp(get() - step, min, max)));
            m_Values.Add((Text("", 0.13f, TextAnchor.MiddleCenter, 0.015f), () => get().ToString(format)));
            AddButton(Cell(0.19f, 0.05f), "+", () => set(Mathf.Clamp(get() + step, min, max)));
            NextRow();
        }

        void Choice(string label, Func<string> get, Action next)
        {
            Text(label, -Width * 0.5f + Padding, TextAnchor.MiddleLeft, 0.015f);
            m_Values.Add((AddButton(Cell(0.13f, 0.17f), "", next), get));
            NextRow();
        }

        TextMesh AddButton(Rect rect, string label, Action action)
        {
            m_Buttons.Add(new Button { rect = rect, action = action, material = Quad(rect, s_Button, 21) });
            return Text(label, rect.center.x, TextAnchor.MiddleCenter, 0.014f);
        }

        TextMesh Text(string content, float x, TextAnchor anchor, float height)
        {
            var text = WorldText.Create("Texto", m_Panel, height);
            text.text = content;
            text.anchor = anchor;
            text.transform.localPosition = new Vector3(x, m_RowY, -0.001f);
            text.GetComponent<MeshRenderer>().sortingOrder = 22;
            return text;
        }

        Material Quad(Rect rect, Color color, int order)
        {
            var renderer = WorldText.CreateBackground("Fondo", m_Panel, color, order);
            renderer.transform.localPosition = rect.center;
            renderer.transform.localScale = new Vector3(rect.width, rect.height, 1f);
            return renderer.sharedMaterial;
        }

        // ---------------------------------------------------------------- abrir y cerrar

        public void Open()
        {
            if (m_Panel == null) Build();
            var head = Camera.main.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = head.up;
            // Se queda quieto donde se abre, para poder pulsarlo bien
            m_Panel.position = head.position + forward.normalized * GameSettings.Instance.menuDistance + Vector3.down * 0.12f;
            WorldText.Face(m_Panel, head.position);
            m_Panel.gameObject.SetActive(true);
            m_PokeArmed[0] = m_PokeArmed[1] = false;
            Time.timeScale = 0f;
            Click(m_Panel.position);
        }

        public void Close()
        {
            m_Panel.gameObject.SetActive(false);
            Time.timeScale = 1f;
            Click(m_Panel.position);
        }

        static void Click(Vector3 position) => Sfx.Play(Sfx.Click, position, 0.8f);

        void Update()
        {
            bool toggle = RoomModel.IsReady && PalmHeld();
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) toggle = RoomModel.IsReady;
            if (toggle)
            {
                if (IsOpen) Close(); else Open();
                return;
            }
            if (!IsOpen) return;

            Button hovered = null;
            hovered = Interact(Hand.Left, 0) ?? hovered;
            hovered = IsOpen ? Interact(Hand.Right, 1) ?? hovered : null;
            foreach (var button in m_Buttons)
            {
                button.flash = Mathf.MoveTowards(button.flash, 0f, Time.unscaledDeltaTime * 4f);
                button.material.color = Color.Lerp(button == hovered ? s_Hover : s_Button, s_Pressed, button.flash);
            }
            foreach (var (text, value) in m_Values) text.text = value();
        }

        bool PalmHeld()
        {
            float before = m_PalmTime, seconds = GameSettings.Instance.menuPalmSeconds;
            m_PalmTime = Hand.Left.PalmToFace && Hand.Left.Pose == HandPose.Open ? before + Time.unscaledDeltaTime : 0f;
            return before < seconds && m_PalmTime >= seconds;
        }

        /// <summary>Pulsa con la punta del dedo o con el rayo y la pinza. Devuelve el botón señalado.</summary>
        Button Interact(Hand hand, int index)
        {
            var state = hand.State;
            if (!state.tracked) return null;

            var tip = m_Panel.InverseTransformPoint(state.indexTip);   // el jugador está en el lado -Z
            if (tip.z < PokeReady) m_PokeArmed[index] = true;
            bool touching = m_PokeArmed[index] && tip.z >= 0f && tip.z < PokeDepth;
            var near = tip.z > PokeReady * 2f && tip.z < PokeDepth ? ButtonAt(tip) : null;
            if (touching)
            {
                m_PokeArmed[index] = false;
                Press(near, state.indexTip);
            }
            if (near != null || !state.hasPointer) return near;

            var plane = new Plane(m_Panel.forward, m_Panel.position);
            if (!plane.Raycast(state.pointer, out float distance)) return null;
            var point = state.pointer.GetPoint(distance);
            var far = ButtonAt(m_Panel.InverseTransformPoint(point));
            // En el simulador el clic en pistola baja el pulgar: también vale
            if (hand.PinchDown || hand.TriggerDown) Press(far, point);
            return far;
        }

        Button ButtonAt(Vector2 point) => m_Buttons.Find(b => b.rect.Contains(point));

        void Press(Button button, Vector3 position)
        {
            if (button == null) return;
            button.flash = 1f;
            Click(position);
            button.action();
            GameSettings.Instance.NotifyChanged();
        }
    }
}
