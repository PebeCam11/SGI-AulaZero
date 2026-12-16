using System;
using UnityEngine;

namespace AulaZero
{
    public enum PortalKind { Door, Window, Wall, Placed }

    /// <summary>
    /// Hueco por el que sale un zombi. Antes de abrirse avisa: grieta, luz que late y gruñido desde ese punto.
    /// </summary>
    public class Portal : MonoBehaviour
    {
        enum Stage { Closed, Warning, Opening, Open, Closing }

        const float OpenSeconds = 0.5f, CloseSeconds = 0.5f;
        const float Halo = 1.6f;     // el dibujo es mayor que el hueco, para el resplandor
        const float Forward = 0.02f; // separación de la pared (m)

        static readonly int s_Open = Shader.PropertyToID("_Open");
        static readonly int s_Warning = Shader.PropertyToID("_Warning");
        static readonly int s_Square = Shader.PropertyToID("_Square");
        static readonly int s_Idle = Shader.PropertyToID("_Idle");
        static readonly int s_Ground = Shader.PropertyToID("_Ground");

        MaterialPropertyBlock m_Block;
        MeshRenderer m_Wall, m_Floor;
        Action<bool> m_Opened;
        Stage m_Stage;
        float m_Time;

        /// <summary>Un portal empieza a avisar: por ahí va a salir un zombi.</summary>
        public static event Action<Portal> PortalOpening;

        public PortalKind Kind { get; private set; }
        /// <summary>Punto del suelo, al pie de la pared, por donde pisa el zombi al salir.</summary>
        public Vector3 Base => transform.position;
        public Vector3 Normal => transform.forward;
        /// <summary>Punto del suelo, ya dentro de la sala, donde echa a andar.</summary>
        public Vector3 Exit { get; private set; }
        public bool IsBusy => m_Stage != Stage.Closed;
        public bool IsOpen => m_Stage == Stage.Open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => PortalOpening = null;

        public static Portal Create(Transform parent, Material material, PortalKind kind, Vector3 position, Vector3 normal, Vector3 exit, Vector2 size)
        {
            var portal = new GameObject($"Portal {kind}").AddComponent<Portal>();
            portal.transform.SetParent(parent, false);
            portal.transform.SetPositionAndRotation(position, Quaternion.LookRotation(normal));
            portal.Kind = kind;
            portal.Exit = exit;
            portal.m_Block = new MaterialPropertyBlock();
            // Las caras de un Quad miran hacia -Z
            // Un óvalo solo tocaría el suelo con la punta: se hunde una parte, que no se dibuja, y apoya con la base ancha
            float sunk = kind == PortalKind.Door ? 0f : GameSettings.Instance.portalSunk;
            float height = size.y / (1f - sunk);
            portal.m_Wall = portal.Quad("Hueco", material, new Vector2(size.x, height) * Halo);
            portal.m_Wall.transform.localPosition = new Vector3(0f, size.y - height * 0.5f, Forward);
            portal.m_Wall.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            portal.m_Floor = portal.Quad("Luz en el suelo", material, new Vector2(size.x * 2f, 1.4f));
            portal.m_Floor.transform.SetPositionAndRotation(
                new Vector3(position.x, RoomModel.FloorY + Forward, position.z) + normal * 0.5f,
                Quaternion.LookRotation(Vector3.down, normal));
            portal.Draw();
            return portal;
        }

        MeshRenderer Quad(string name, Material material, Vector2 size)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        /// <summary>Avisa y se abre. Llama a opened(true) al abrirse, o a opened(false) si se cierra antes.</summary>
        public void Open(Action<bool> opened)
        {
            m_Opened = opened;
            Enter(Stage.Warning);
            PortalOpening?.Invoke(this);
            Sfx.Play(Sound.Growl, m_Wall.transform.position);
        }

        public void Close()
        {
            if (m_Stage is Stage.Closed or Stage.Closing) return;
            Notify(false);
            Enter(m_Stage == Stage.Warning ? Stage.Closed : Stage.Closing);
        }

        void Notify(bool opened)
        {
            var callback = m_Opened;
            m_Opened = null;
            callback?.Invoke(opened);
        }

        void OnDestroy() => Notify(false);

        void Enter(Stage stage)
        {
            m_Stage = stage;
            m_Time = 0f;
            Draw();
        }

        void Update()
        {
            if (m_Stage == Stage.Closed) return;
            var settings = GameSettings.Instance;
            m_Time += Time.deltaTime;
            Draw();
            switch (m_Stage)
            {
                case Stage.Warning when m_Time >= settings.portalWarningSeconds:
                    Enter(Stage.Opening);
                    Sfx.Play(Sound.Portal, m_Wall.transform.position);
                    break;
                case Stage.Opening when m_Time >= OpenSeconds:
                    Enter(Stage.Open);
                    Notify(true);
                    break;
                case Stage.Open when m_Time >= settings.portalOpenSeconds:
                    Enter(Stage.Closing);
                    break;
                case Stage.Closing when m_Time >= CloseSeconds:
                    Enter(Stage.Closed);
                    break;
            }
        }

        void Draw()
        {
            float open = m_Stage switch
            {
                Stage.Opening => Mathf.SmoothStep(0f, 1f, m_Time / OpenSeconds),
                Stage.Open => 1f,
                Stage.Closing => Mathf.SmoothStep(1f, 0f, m_Time / CloseSeconds),
                _ => 0f,
            };
            float warning = m_Stage == Stage.Warning ? Mathf.Clamp01(m_Time / GameSettings.Instance.portalWarningSeconds) : open;
            m_Block.SetFloat(s_Open, open);
            m_Block.SetFloat(s_Warning, warning);
            m_Block.SetFloat(s_Square, Kind == PortalKind.Door ? 1f : 0f);
            // Los colocados a mano se distinguen siempre; los demás no se ven hasta que avisan
            m_Block.SetFloat(s_Idle, Kind == PortalKind.Placed ? 1f : 0f);
            m_Block.SetFloat(s_Ground, RoomModel.FloorY);
            m_Wall.SetPropertyBlock(m_Block);
            m_Wall.enabled = IsBusy || Kind == PortalKind.Placed;

            m_Block.SetFloat(s_Square, 2f);   // resplandor redondo
            m_Block.SetFloat(s_Ground, -1000f);
            m_Floor.SetPropertyBlock(m_Block);
            m_Floor.enabled = IsBusy;
        }
    }
}
