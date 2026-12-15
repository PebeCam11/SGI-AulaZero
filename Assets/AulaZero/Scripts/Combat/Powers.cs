using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Lo común a los poderes: cuándo se pueden usar, el color de la energía y cómo se dibuja. Con el menú de la muñeca
    /// abierto no se activan, y siguen así un momento después de cerrarlo, para que pulsar no cuente como disparo.
    /// </summary>
    public class Powers : MonoBehaviour
    {
        [Tooltip("Material con el shader AulaZero/Energia.")]
        public Material energyMaterial;

        static Powers s_Instance;

        public static bool Allowed => RoomModel.IsReady && Player.IsPlaying && !GameMenu.BlocksPowers;
        public static Color Color => GameSettings.ColorOf(GameSettings.Instance.powerColor);

        void Awake() => s_Instance = this;

        public static EnergyFx CreateFx(string name, EnergyStyle style, Transform parent) => new(name, style, parent, s_Instance.energyMaterial);

        /// <summary>Daño de un poder a un zombi, con la confirmación de impacto.</summary>
        public static void Damage(Zombie zombie, float amount, Vector3 point, Vector3 direction)
        {
            zombie.TakeDamage(new DamageInfo(amount, point, direction));
            Sfx.PlayUi(Sound.HitConfirm, 0.5f, zombie.IsAlive ? 1f : 0.7f);
        }
    }

    public enum EnergyStyle { Orb, Shield, Wave, Ring }

    /// <summary>Una pieza de energía: esfera, escudo curvo, onda o anillo plano.</summary>
    public class EnergyFx
    {
        static readonly int s_Color = Shader.PropertyToID("_Color");
        static readonly int s_Power = Shader.PropertyToID("_Power");
        static readonly int s_Style = Shader.PropertyToID("_Style");
        static readonly int s_Hit = Shader.PropertyToID("_Hit");
        static Mesh s_ShieldMesh;

        readonly MeshRenderer m_Renderer;
        readonly MaterialPropertyBlock m_Block = new();

        public Transform Transform => m_Renderer.transform;
        public bool IsVisible => m_Renderer.enabled;

        public EnergyFx(string name, EnergyStyle style, Transform parent, Material material)
        {
            var view = GameObject.CreatePrimitive(style == EnergyStyle.Ring ? PrimitiveType.Quad : PrimitiveType.Sphere);
            view.name = name;
            Object.Destroy(view.GetComponent<Collider>());
            view.transform.SetParent(parent, false);
            if (style == EnergyStyle.Shield) view.GetComponent<MeshFilter>().sharedMesh = ShieldMesh();
            m_Renderer = view.GetComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = material;
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.enabled = false;
            m_Block.SetFloat(s_Style, (float)style);
        }

        /// <summary>Con power 0 no se dibuja.</summary>
        public void Draw(float power, float hit = 0f)
        {
            m_Renderer.enabled = power > 0f;
            if (power <= 0f) return;
            m_Block.SetColor(s_Color, Powers.Color);
            m_Block.SetFloat(s_Power, power);
            m_Block.SetFloat(s_Hit, hit);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        /// <summary>Trozo de esfera de 1 m de radio alrededor de +Z.</summary>
        static Mesh ShieldMesh()
        {
            if (s_ShieldMesh != null) return s_ShieldMesh;
            const int columns = 24, rows = 14;
            const float halfWidth = 42f, halfHeight = 34f;
            var vertices = new Vector3[(columns + 1) * (rows + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[columns * rows * 6];
            for (int y = 0, i = 0; y <= rows; y++)
            for (int x = 0; x <= columns; x++, i++)
            {
                uv[i] = new Vector2((float)x / columns, (float)y / rows);
                vertices[i] = Quaternion.Euler((0.5f - uv[i].y) * 2f * halfHeight, (uv[i].x - 0.5f) * 2f * halfWidth, 0f) * Vector3.forward;
            }
            for (int y = 0, t = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int a = y * (columns + 1) + x, b = a + columns + 1;
                foreach (int v in new[] { a, b, a + 1, a + 1, b, b + 1 }) triangles[t++] = v;
            }
            s_ShieldMesh = new Mesh { name = "Escudo", vertices = vertices, normals = vertices, uv = uv, triangles = triangles };
            s_ShieldMesh.RecalculateBounds();
            return s_ShieldMesh;
        }
    }
}
