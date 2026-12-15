using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Sangre: salpicaduras al herir a un zombi y manchas pegadas a las superficies reales de la sala.
    /// Chorrea por las paredes y los lados de los muebles, y gotea del techo.
    /// </summary>
    public class Blood : MonoBehaviour
    {
        const float Reach = 3.5f;            // hasta dónde llega una salpicadura (m)
        const float SurfaceTolerance = 0.2f; // separación admitida entre la malla y el plano que le da la orientación
        const float Offset = 0.012f;

        public Material stainMaterial;
        public Material dropMaterial;

        static readonly int s_Seed = Shader.PropertyToID("_Seed");
        static readonly int s_Born = Shader.PropertyToID("_Born");
        static readonly int s_Drip = Shader.PropertyToID("_Drip");
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        static Blood s_Instance;

        readonly Queue<GameObject> m_Stains = new();
        readonly List<(Vector3 point, float until)> m_Leaks = new();   // manchas del techo que gotean
        ParticleSystem m_Drops;
        MaterialPropertyBlock m_Block;
        float m_NextLeak;

        public int StainCount => m_Stains.Count;

        void Awake()
        {
            s_Instance = this;
            m_Block = new MaterialPropertyBlock();
            m_Drops = new GameObject("Gotas").AddComponent<ParticleSystem>();
            m_Drops.transform.SetParent(transform, false);
            m_Drops.Stop();
            var main = m_Drops.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 400;
            main.startSpeed = 0f;
            var emission = m_Drops.emission;
            emission.enabled = false;
            var renderer = m_Drops.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dropMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.015f;
            renderer.lengthScale = 1f;
        }

        public static void Hit(Vector3 point, Vector3 direction, bool deadly)
        {
            int amount = GameSettings.Instance.bloodAmount;
            if (s_Instance == null || amount == 0) return;
            s_Instance.Burst(point, direction, (deadly ? 30 : 12) * amount);
            s_Instance.Splash(point, direction, deadly ? 1 + 2 * amount : amount);
            Sfx.Play(Sfx.Splat, point, 0.7f);
        }

        public void Clear()
        {
            foreach (var stain in m_Stains) Destroy(stain);
            m_Stains.Clear();
            m_Leaks.Clear();
        }

        void Burst(Vector3 point, Vector3 direction, int count)
        {
            for (int i = 0; i < count; i++)
                Drop(point, (direction * 1.5f + Random.insideUnitSphere * 1.4f + Vector3.up * 0.6f) * Random.Range(0.5f, 1.3f), 0.5f);
        }

        void Drop(Vector3 point, Vector3 velocity, float life) => m_Drops.Emit(new ParticleSystem.EmitParams
        {
            position = point, velocity = velocity, startLifetime = life,
            startSize = Random.Range(0.008f, 0.022f), startColor = new Color(0.45f, 0.01f, 0.01f, 1f)
        }, 1);

        /// <summary>Una mancha sigue la dirección del golpe y las demás se abren o caen al suelo.</summary>
        void Splash(Vector3 point, Vector3 direction, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var way = i switch
                {
                    0 => direction,
                    1 => Vector3.down + direction * 0.3f,
                    _ => direction + Random.insideUnitSphere * 0.9f
                };
                TryStain(new Ray(point, way.normalized), Random.Range(0.28f, 0.5f));
            }
        }

        /// <summary>Deja una mancha en la primera superficie real que encuentre el rayo.</summary>
        public bool TryStain(Ray ray, float size)
        {
            int count = Physics.RaycastNonAlloc(ray, s_Hits, Reach);
            float nearest = float.PositiveInfinity;
            RaycastHit hit = default;
            for (int i = 0; i < count; i++)
                if (s_Hits[i].distance < nearest && s_Hits[i].collider.GetComponentInParent<IDamageable>() == null)
                    (hit, nearest) = (s_Hits[i], s_Hits[i].distance);
            if (float.IsInfinity(nearest)) return false;

            // La malla escaneada es irregular: si coincide con un plano o un mueble, manda su orientación
            var normal = hit.normal;
            var labelled = new LabelFilter(~MRUKAnchor.SceneLabels.GLOBAL_MESH);
            if (RoomModel.Room.Raycast(ray, Reach, labelled, out var flat, out _) && Mathf.Abs(flat.distance - nearest) < SurfaceTolerance)
                normal = flat.normal;

            bool wall = Mathf.Abs(normal.y) < 0.5f;
            var stain = GameObject.CreatePrimitive(PrimitiveType.Quad);
            stain.name = "Mancha";
            Destroy(stain.GetComponent<Collider>());
            stain.transform.SetParent(transform, false);
            // En vertical, derecha para que chorree hacia abajo; en horizontal, girada al azar
            var up = wall ? Vector3.up : Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * Vector3.Cross(normal, Vector3.right);
            stain.transform.SetPositionAndRotation(hit.point + normal * Offset, Quaternion.LookRotation(-normal, up));
            stain.transform.localScale = new Vector3(size, size, 1f) * (wall ? 1.3f : 1f);
            m_Block.SetFloat(s_Seed, Random.Range(0f, 100f));
            m_Block.SetFloat(s_Born, Time.time);
            m_Block.SetFloat(s_Drip, wall ? 1f : 0f);
            var renderer = stain.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = stainMaterial;
            renderer.SetPropertyBlock(m_Block);
            m_Stains.Enqueue(stain);
            while (m_Stains.Count > GameSettings.Instance.maxStains) Destroy(m_Stains.Dequeue());

            if (normal.y < -0.5f) m_Leaks.Add((hit.point, Time.time + GameSettings.Instance.ceilingDripSeconds));
            return true;
        }

        void Update()
        {
            if (m_Leaks.Count == 0 || Time.time < m_NextLeak) return;
            m_NextLeak = Time.time + 0.25f;
            m_Leaks.RemoveAll(leak => Time.time > leak.until);
            float fall = Mathf.Sqrt(2f * RoomModel.CeilingHeight / 9.81f);
            foreach (var (point, _) in m_Leaks)
                if (Random.value < 0.5f) Drop(point + Random.insideUnitSphere * 0.08f, Vector3.zero, fall);
        }
    }
}
