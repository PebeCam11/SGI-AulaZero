using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Gore y marcas en la sala. Según GameSettings.gore: 0 ceniza, sin sangre; 1 pocas gotas y manchas que se borran
    /// solas; 2 salpicaduras y goteo del techo, hasta la siguiente oleada; 3 chorros, charco y manchas permanentes.
    /// También deja las quemaduras de los poderes. Todo se pega a las superficies reales.
    /// </summary>
    public class Blood : MonoBehaviour
    {
        const float Reach = 3.5f;            // hasta dónde llega una salpicadura (m)
        const float SurfaceTolerance = 0.2f; // separación admitida entre la malla y el plano que le da la orientación
        const float Offset = 0.012f;
        const float FadeSeconds = 1.5f;

        public Material stainMaterial;
        public Material dropMaterial;

        static readonly int s_Color = Shader.PropertyToID("_Color");
        static readonly int s_Seed = Shader.PropertyToID("_Seed");
        static readonly int s_Born = Shader.PropertyToID("_Born");
        static readonly int s_Dies = Shader.PropertyToID("_Dies");
        static readonly int s_Drip = Shader.PropertyToID("_Drip");

        class Stain
        {
            public GameObject view;
            public MeshRenderer renderer;
            public MaterialPropertyBlock block;
            public float dies;
        }

        readonly List<Stain> m_Stains = new();   // de la más antigua a la más reciente
        readonly List<(Vector3 point, float until)> m_Leaks = new();   // manchas del techo que gotean
        ParticleSystem m_Drops;
        Material m_BloodMaterial, m_ScorchMaterial;
        float m_NextLeak;

        public static Blood Instance { get; private set; }
        public int StainCount => m_Stains.Count;

        void Awake()
        {
            Instance = this;
            m_BloodMaterial = new Material(stainMaterial);
            m_ScorchMaterial = new Material(stainMaterial);
            m_ScorchMaterial.SetColor(s_Color, new Color(0.03f, 0.03f, 0.035f, 0.8f));
            GameSettings.Instance.Changed += ApplyColor;
            ApplyColor();
            CreateDrops();
        }

        void OnDestroy()
        {
            GameSettings.Instance.Changed -= ApplyColor;
            Destroy(m_BloodMaterial);
            Destroy(m_ScorchMaterial);
        }

        // Las manchas comparten material: el color cambia también en las que ya están
        void ApplyColor() => m_BloodMaterial.SetColor(s_Color, GameSettings.ColorOf(GameSettings.Instance.bloodColor));

        void CreateDrops()
        {
            m_Drops = new GameObject("Gotas").AddComponent<ParticleSystem>();
            m_Drops.transform.SetParent(transform, false);
            m_Drops.Stop();
            var main = m_Drops.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 600;
            main.startSpeed = 0f;
            var emission = m_Drops.emission;
            emission.enabled = false;
            var renderer = m_Drops.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dropMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.015f;
            renderer.lengthScale = 1f;
        }

        // ---------------------------------------------------------------- golpes

        public static void Hit(Vector3 point, Vector3 direction, bool deadly)
        {
            if (Instance == null) return;
            int gore = GameSettings.Instance.gore;
            if (gore == 0)
            {
                Instance.Burst(point, direction, deadly ? 40 : 10, true);
                Sfx.Play(Sound.Ash, point, deadly ? 0.8f : 0.3f);
                return;
            }
            Instance.Burst(point, direction, (deadly ? 24 : 10) * gore, false);
            Instance.Splash(point, direction, gore switch { 1 => deadly ? 2 : 1, 2 => deadly ? 4 : 1, _ => deadly ? 7 : 2 });
            Sfx.Play(Sound.Splat, point, 0.7f);
        }

        /// <summary>Polvo que sale del suelo en todas direcciones.</summary>
        public static void Dust(Vector3 point, float radius, int count)
        {
            if (Instance == null) return;
            for (int i = 0; i < count; i++)
            {
                var way = Quaternion.Euler(0f, 360f * (i + Random.value) / count, 0f) * Vector3.forward;
                float shade = Random.Range(0.5f, 0.75f);
                Instance.Drop(point + way * radius + Vector3.up * 0.03f, way * Random.Range(0.6f, 1.6f) + Vector3.up * Random.Range(0.4f, 1.2f),
                              Random.Range(0.3f, 0.55f), new Color(shade, shade * 0.95f, shade * 0.88f, 1f));
            }
        }

        void Burst(Vector3 point, Vector3 direction, int count, bool ash)
        {
            var color = ash ? new Color(0.35f, 0.33f, 0.32f, 1f) : GameSettings.ColorOf(GameSettings.Instance.bloodColor);
            color.a = 1f;
            for (int i = 0; i < count; i++)
            {
                var velocity = (direction * 1.5f + Random.insideUnitSphere * 1.4f + Vector3.up * 0.6f) * Random.Range(0.5f, 1.3f);
                Drop(point + (ash ? Random.insideUnitSphere * 0.25f : Vector3.zero), ash ? velocity * 0.5f : velocity, 0.6f, color);
            }
        }

        void Drop(Vector3 point, Vector3 velocity, float life, Color color) => m_Drops.Emit(new ParticleSystem.EmitParams
        {
            position = point, velocity = velocity, startLifetime = life,
            startSize = Random.Range(0.008f, 0.022f), startColor = color
        }, 1);

        /// <summary>Una mancha sigue la dirección del golpe; las demás se abren o caen al suelo.</summary>
        void Splash(Vector3 point, Vector3 direction, int count)
        {
            int gore = GameSettings.Instance.gore;
            float size = gore == 1 ? 0.6f : gore == 3 ? 1.35f : 1f;
            for (int i = 0; i < count; i++)
            {
                var way = i switch
                {
                    0 => direction,
                    1 => Vector3.down + direction * 0.3f,
                    2 when gore == 3 => Vector3.up + direction * 0.2f,
                    _ => direction + Random.insideUnitSphere * 0.9f
                };
                TryStain(new Ray(point, way.normalized), Random.Range(0.28f, 0.5f) * size);
            }
            if (gore == 3 && count > 2) TryStain(new Ray(point, Vector3.down), 0.9f);   // charco
        }

        /// <summary>Quemadura de un poder donde da el rayo.</summary>
        public static void Scorch(Ray ray, float size, float reach = 15f)
        {
            if (Instance != null) Instance.TryMark(ray, size, reach, true);
        }

        /// <summary>Deja una mancha de sangre en la primera superficie real que encuentre el rayo.</summary>
        public bool TryStain(Ray ray, float size) => TryMark(ray, size, Reach, false);

        bool TryMark(Ray ray, float size, float reach, bool scorch)
        {
            if (!RoomHit.TryCast(ray, reach, out var hit)) return false;

            // La malla escaneada es irregular: si coincide con un plano o un mueble, manda su orientación
            var normal = hit.normal;
            var labelled = new LabelFilter(~MRUKAnchor.SceneLabels.GLOBAL_MESH);
            if (RoomModel.Room.Raycast(ray, reach, labelled, out var flat, out _) && Mathf.Abs(flat.distance - hit.distance) < SurfaceTolerance)
                normal = flat.normal;

            var settings = GameSettings.Instance;
            bool wall = Mathf.Abs(normal.y) < 0.5f, drips = wall && !scorch && settings.gore > 1;
            var view = GameObject.CreatePrimitive(PrimitiveType.Quad);
            view.name = scorch ? "Quemadura" : "Mancha";
            Destroy(view.GetComponent<Collider>());
            view.transform.SetParent(transform, false);
            // En vertical, derecha para que chorree hacia abajo; en horizontal, girada al azar
            var up = wall ? Vector3.up : Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * Vector3.Cross(normal, Vector3.right);
            view.transform.SetPositionAndRotation(hit.point + normal * Offset, Quaternion.LookRotation(-normal, up));
            view.transform.localScale = new Vector3(size, size, 1f) * (drips ? 1.3f : 1f);

            var stain = new Stain { view = view, renderer = view.GetComponent<MeshRenderer>(), block = new MaterialPropertyBlock() };
            stain.renderer.sharedMaterial = scorch ? m_ScorchMaterial : m_BloodMaterial;
            stain.block.SetFloat(s_Seed, Random.Range(0f, 100f));
            stain.block.SetFloat(s_Born, Time.time);
            stain.block.SetFloat(s_Drip, drips ? 1f : 0f);
            SetDeath(stain, !scorch && settings.gore == 1 ? Time.time + settings.lowGoreStainSeconds : float.PositiveInfinity);
            m_Stains.Add(stain);
            int max = Mathf.Max(5, Mathf.RoundToInt(settings.maxStains * PerformanceMonitor.StainFactor));
            while (m_Stains.Count > max) RemoveAt(0);

            if (!scorch && settings.gore > 1 && normal.y < -0.5f)
                m_Leaks.Add((hit.point, Time.time + settings.ceilingDripSeconds * (settings.gore == 3 ? 2f : 1f)));
            return true;
        }

        // ---------------------------------------------------------------- limpieza

        static void SetDeath(Stain stain, float time)
        {
            stain.dies = time;
            stain.block.SetFloat(s_Dies, float.IsInfinity(time) ? 1e6f : time);
            stain.renderer.SetPropertyBlock(stain.block);
        }

        void RemoveAt(int index)
        {
            Destroy(m_Stains[index].view);
            m_Stains.RemoveAt(index);
        }

        /// <summary>Borra todas las marcas; se desvanecen en un momento.</summary>
        public void Clear()
        {
            foreach (var stain in m_Stains) SetDeath(stain, Mathf.Min(stain.dies, Time.time + FadeSeconds));
            m_Leaks.Clear();
        }

        void Update()
        {
            for (int i = m_Stains.Count - 1; i >= 0; i--)
                if (Time.time >= m_Stains[i].dies) RemoveAt(i);

            if (m_Leaks.Count == 0 || Time.time < m_NextLeak) return;
            m_NextLeak = Time.time + 0.25f;
            m_Leaks.RemoveAll(leak => Time.time > leak.until);
            float fall = Mathf.Sqrt(2f * RoomModel.CeilingHeight / 9.81f);
            var color = GameSettings.ColorOf(GameSettings.Instance.bloodColor);
            color.a = 1f;
            foreach (var (point, _) in m_Leaks)
                if (Random.value < 0.5f) Drop(point + Random.insideUnitSphere * 0.08f, Vector3.zero, fall, color);
        }
    }

    /// <summary>Rayos contra la sala real, sin contar a los zombis.</summary>
    public static class RoomHit
    {
        static readonly RaycastHit[] s_Hits = new RaycastHit[24];

        public static bool TryCast(Ray ray, float reach, out RaycastHit nearest)
        {
            int count = Physics.RaycastNonAlloc(ray, s_Hits, reach);
            nearest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if ((found && s_Hits[i].distance >= nearest.distance) || s_Hits[i].collider.GetComponentInParent<IDamageable>() != null) continue;
                (nearest, found) = (s_Hits[i], true);
            }
            return found;
        }
    }
}
