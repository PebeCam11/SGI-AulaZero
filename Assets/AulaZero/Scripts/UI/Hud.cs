using System.Collections.Generic;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Lo que se ve durante la partida: oleada, tiempo, puntos con combo y vida, un poco por encima de la mirada;
    /// anuncios, puntos que flotan donde cae cada zombi y flechas moradas hacia los portales activos que quedan
    /// fuera de la vista y marcas rojas que dicen de qué lado viene el daño. También los datos de rendimiento y la postura de las manos, si se activan.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        const float Distance = 1.4f, AboveEyes = 0.42f, BarWidth = 0.4f;
        const float ArrowDegrees = 28f, ArrowDistance = 1f, ArrowRadius = 0.3f;
        const float PopupSeconds = 1.2f;
        const float HitDistance = 1f, HitRadius = 0.21f;

        public GameDirector director;
        public PortalManager portals;

        class Floating
        {
            public TextMesh text;
            public float born = -10f;
        }

        /// <summary>Marca de un golpe: dice de qué lado ha venido aunque el jugador se gire.</summary>
        class HitMark
        {
            public Vector3 from;
            public float born = -10f;
            public MeshRenderer arc;
            public TextMesh label;
        }

        Transform m_Board, m_LifeFill;
        Material m_LifeColor;
        TextMesh m_Title, m_Score, m_Announce, m_Performance;
        readonly TextMesh[] m_Poses = new TextMesh[2];
        readonly Floating[] m_Popups = new Floating[8];
        readonly HitMark[] m_Hits = new HitMark[4];
        readonly List<MeshRenderer> m_Arrows = new();
        Mesh m_ArrowMesh;
        float m_AnnounceUntil;
        int m_NextPopup;

        /// <summary>Flechas a la vista.</summary>
        public int ArrowCount { get; private set; }
        /// <summary>Marcas de daño a la vista.</summary>
        public int HitCount { get; private set; }
        /// <summary>Lo que decía la última marca al recibir el golpe: nada si venía de delante.</summary>
        public string HitLabel { get; private set; } = "";
        public string Title => m_Title.text;
        public bool IsVisible => m_Board.gameObject.activeSelf;

        void Awake()
        {
            m_Board = new GameObject("Marcador").transform;
            m_Board.SetParent(transform, false);
            m_Title = Text(m_Board, 0.045f, new Vector3(0f, 0.06f));
            m_Score = Text(m_Board, 0.035f, Vector3.zero);
            WorldText.CreateBackground("Fondo de la vida", m_Board, new Color(0f, 0f, 0f, 0.6f), 8).transform.localScale = new Vector3(BarWidth + 0.01f, 0.022f, 1f);
            m_Board.Find("Fondo de la vida").localPosition = new Vector3(0f, -0.045f, 0f);
            var fill = WorldText.CreateBackground("Vida", m_Board, Color.green, 9);
            (m_LifeFill, m_LifeColor) = (fill.transform, fill.sharedMaterial);
            m_Announce = Text(transform, 0.08f, Vector3.zero);
            m_Announce.color = new Color(1f, 0.85f, 0.4f);
            m_Performance = Text(transform, 0.028f, Vector3.zero);
            for (int i = 0; i < 2; i++) m_Poses[i] = Text(transform, 0.02f, Vector3.zero);
            for (int i = 0; i < m_Popups.Length; i++) m_Popups[i] = new Floating { text = Text(transform, 0.07f, Vector3.zero) };
            m_ArrowMesh = new Mesh
            {
                vertices = new[] { new Vector3(0f, 0.5f), new Vector3(0.4f, -0.5f), new Vector3(0f, -0.25f), new Vector3(-0.4f, -0.5f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var arc = UiShapes.HitArc(HitRadius, HitRadius + 0.035f, 60f);
            for (int i = 0; i < m_Hits.Length; i++)
            {
                m_Hits[i] = new HitMark { arc = UiShapes.Create("Marca de daño", transform, arc, Color.red, 10), label = Text(transform, 0.04f, Vector3.zero) };
                m_Hits[i].label.fontStyle = FontStyle.Bold;
            }
            m_Board.gameObject.SetActive(false);
        }

        void Start() => Player.Instance.Hurt += OnHurt;

        static string SideName(float side) =>
            Mathf.Abs(side) > 130f ? "¡DETRÁS!" : Mathf.Abs(side) < 40f ? "" : side < 0f ? "IZQUIERDA" : "DERECHA";

        void OnHurt(DamageInfo info)
        {
            var from = -info.direction;
            var mark = m_Hits[0];
            foreach (var other in m_Hits)
            {
                // Los golpes del mismo lado comparten marca
                if (Time.time - other.born < GameSettings.Instance.damageMarkSeconds && Vector3.Angle(other.from, from) < 25f)
                {
                    mark = other;
                    break;
                }
                if (other.born < mark.born) mark = other;
            }
            (mark.from, mark.born) = (from, Time.time);
            HitLabel = SideName(Player.SideOf(from));
        }

        static TextMesh Text(Transform parent, float height, Vector3 position)
        {
            var text = WorldText.Create("Texto", parent, height);
            text.transform.localPosition = position;
            text.GetComponent<MeshRenderer>().sortingOrder = 10;
            return text;
        }

        public void Announce(string message, float seconds)
        {
            m_Announce.text = message;
            m_AnnounceUntil = Time.time + seconds;
        }

        public void Popup(Vector3 position, string message, bool highlight)
        {
            var popup = m_Popups[m_NextPopup++ % m_Popups.Length];
            popup.text.text = message;
            popup.text.color = highlight ? new Color(1f, 0.9f, 0.2f) : Color.white;
            popup.text.transform.position = position;
            popup.born = Time.time;
        }

        public void Clear()
        {
            m_AnnounceUntil = 0f;
            foreach (var popup in m_Popups) popup.born = -10f;
            foreach (var mark in m_Hits) mark.born = -10f;
        }

        void LateUpdate()
        {
            var head = Camera.main.transform;
            bool running = GameDirector.IsRunning;
            m_Board.gameObject.SetActive(running);
            if (running) UpdateBoard(head);

            // Con el menú delante, la pausa ya la dice el marcador
            bool announce = !GameMenu.IsOpen && (GameDirector.IsPaused || Time.time < m_AnnounceUntil);
            m_Announce.gameObject.SetActive(announce);
            if (announce)
            {
                if (GameDirector.IsPaused) m_Announce.text = "PAUSA";
                Follow(m_Announce.transform, head, Distance, 0.12f, 1f);
            }
            UpdatePopups(head);
            UpdateArrows(head, running);
            UpdateHits(head, running && !GameMenu.IsOpen);

            var settings = GameSettings.Instance;
            m_Performance.gameObject.SetActive(settings.showPerformance);
            if (settings.showPerformance)
            {
                m_Performance.text = PerformanceMonitor.Report();
                Follow(m_Performance.transform, head, Distance, -0.4f, 1f);
            }
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? Hand.Left : Hand.Right;
                bool show = settings.showHandPose && hand.State.tracked;
                m_Poses[i].gameObject.SetActive(show);
                if (!show) continue;
                var state = hand.State;
                m_Poses[i].text = $"{hand.Pose}{(hand.PalmToFace ? " · a la cara" : hand.PalmUp ? " · al cielo" : "")}\n" +
                                  $"dedos {state.index:0.0} {state.middle:0.0} {state.ring:0.0} {state.little:0.0}\n" +
                                  $"golpe {hand.Recoil:0}° · pinza {state.systemPinch:0.0}";
                m_Poses[i].transform.position = state.wrist + Vector3.down * 0.07f;
                WorldText.Face(m_Poses[i].transform, head.position);
            }
        }

        void UpdateBoard(Transform head)
        {
            int seconds = Mathf.CeilToInt(director.SecondsLeft);
            string time = $"{seconds / 60}:{seconds % 60:00}";
            m_Title.text = director.Mode == GameMode.Free ? "MODO LIBRE"
                : director.Phase == GamePhase.Rest ? $"DESCANSO  {time}"
                : seconds > 0 ? $"OLEADA {director.Wave}   {time}" : $"OLEADA {director.Wave}   ¡ACABA CON ELLOS!";
            if (!portals.AreOpen && director.Phase == GamePhase.Playing)
                m_Title.text += portals.ClosedSeconds > 0f ? $" · PORTALES CERRADOS {Mathf.CeilToInt(portals.ClosedSeconds)}" : " · PORTALES CERRADOS";
            if (GameDirector.IsPaused) m_Title.text += " · EN PAUSA";
            m_Title.color = director.Phase == GamePhase.Playing && director.Mode == GameMode.Waves && seconds <= 10
                ? new Color(1f, 0.35f, 0.3f) : Color.white;
            m_Score.text = $"{director.Score} puntos" + (director.Combo > 1 ? $"   COMBO x{director.Combo}" : "") + $"   Zombis {Zombie.AliveCount}";
            float life = Player.Instance.HealthShare;
            m_LifeFill.localScale = new Vector3(BarWidth * life, 0.014f, 1f);
            m_LifeFill.localPosition = new Vector3(-BarWidth * 0.5f * (1f - life), -0.045f, 0f);
            m_LifeColor.color = Color.Lerp(Color.red, new Color(0.3f, 0.9f, 0.4f), life);
            Follow(m_Board, head, Distance, AboveEyes, 5f);
        }

        /// <summary>Delante de la mirada, siempre derecho; con speed alto sigue más deprisa.</summary>
        static void Follow(Transform item, Transform head, float distance, float height, float speed)
        {
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) return;
            var goal = head.position + forward.normalized * distance + Vector3.up * height;
            item.position = (item.position - goal).sqrMagnitude > 2f ? goal
                : Vector3.Lerp(item.position, goal, 1f - Mathf.Exp(-5f * speed * Time.unscaledDeltaTime));
            WorldText.Face(item, head.position);
        }

        void UpdatePopups(Transform head)
        {
            foreach (var popup in m_Popups)
            {
                float t = (Time.time - popup.born) / PopupSeconds;
                popup.text.gameObject.SetActive(t < 1f);
                if (t >= 1f) continue;
                popup.text.transform.position += Vector3.up * (0.35f * Time.deltaTime);
                var color = popup.text.color;
                color.a = Mathf.Clamp01(2f - 2f * t);
                popup.text.color = color;
                WorldText.Face(popup.text.transform, head.position);
            }
        }

        /// <summary>Arcos rojos alrededor de la mirada: arriba, delante; abajo, detrás.</summary>
        void UpdateHits(Transform head, bool visible)
        {
            HitCount = 0;
            float seconds = GameSettings.Instance.damageMarkSeconds;
            foreach (var mark in m_Hits)
            {
                float t = (Time.time - mark.born) / Mathf.Max(0.01f, seconds);
                bool show = visible && t < 1f;
                mark.arc.enabled = show;
                mark.label.gameObject.SetActive(show);
                if (!show) continue;
                HitCount++;
                // La dirección está fija en la sala: al girarse, la marca se mueve hasta quedar arriba
                float side = Player.SideOf(mark.from);
                float alpha = Mathf.Clamp01(2.5f * (1f - t)), pop = 1f + 0.35f * Mathf.Clamp01(1f - t * 8f);
                mark.arc.transform.SetPositionAndRotation(head.TransformPoint(Vector3.forward * HitDistance), head.rotation * Quaternion.Euler(0f, 0f, -side));
                mark.arc.transform.localScale = Vector3.one * pop;
                mark.arc.sharedMaterial.color = new Color(1f, 0.12f, 0.08f, alpha);
                mark.label.text = SideName(side);
                var way = Quaternion.Euler(0f, 0f, -side) * Vector3.up;
                mark.label.transform.SetPositionAndRotation(head.TransformPoint(new Vector3(way.x * HitRadius * 0.45f, way.y * HitRadius * 0.78f, HitDistance)), head.rotation);
                mark.label.color = new Color(1f, 0.45f, 0.4f, alpha);
            }
        }

        void UpdateArrows(Transform head, bool running)
        {
            ArrowCount = 0;
            if (running)
                foreach (var portal in portals.Portals)
                {
                    if (!portal.IsBusy) continue;
                    var way = portal.Base + Vector3.up - head.position;
                    if (Vector3.Angle(head.forward, way) < ArrowDegrees) continue;
                    var local = head.InverseTransformDirection(way.normalized);
                    // Lo que queda detrás se señala hacia el lado más corto
                    var side = local.z < 0f ? new Vector2(Mathf.Sign(local.x), local.y * 0.3f) : new Vector2(local.x, local.y);
                    side = side.normalized;
                    if (ArrowCount == m_Arrows.Count) m_Arrows.Add(CreateArrow());
                    var arrow = m_Arrows[ArrowCount++];
                    arrow.enabled = true;
                    arrow.transform.position = head.TransformPoint(new Vector3(side.x * ArrowRadius, side.y * ArrowRadius * 0.8f, ArrowDistance));
                    arrow.transform.rotation = head.rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(side.y, side.x) * Mathf.Rad2Deg - 90f);
                    arrow.transform.localScale = Vector3.one * (0.07f * (1f + 0.15f * Mathf.Sin(Time.time * 8f)));
                }
            for (int i = ArrowCount; i < m_Arrows.Count; i++) m_Arrows[i].enabled = false;
        }

        MeshRenderer CreateArrow()
        {
            var arrow = WorldText.CreateBackground("Flecha", transform, new Color(0.78f, 0.35f, 1f, 0.9f), 9);   // morada como los portales: el rojo es daño
            arrow.GetComponent<MeshFilter>().sharedMesh = m_ArrowMesh;
            return arrow;
        }
    }
}
