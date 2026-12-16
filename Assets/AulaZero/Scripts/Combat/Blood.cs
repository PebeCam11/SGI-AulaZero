using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Gore y marcas en la sala. Según GameSettings.gore: 0 ceniza, sin sangre; 1 pocas gotas y manchas que se borran
    /// solas; 2 chorros, trozos, charcos y goteo del techo, hasta la siguiente oleada; 3 mucho más, con miembros
    /// arrancados y manchas permanentes.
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
        static readonly int s_Pool = Shader.PropertyToID("_Pool");
        static readonly int s_Skin = Shader.PropertyToID("_SkinColor");
        static readonly int s_Outline = Shader.PropertyToID("_OutlineColor");
        static readonly int s_Wounds = Shader.PropertyToID("_Blood");
        const float Gravity = 9.81f;
        const float PoolSeconds = 5f;

        /// <summary>Herida que echa sangre un rato y sigue al cuerpo mientras cae.</summary>
        class Wound
        {
            public Transform part, body;
            public Vector3 local;
            public float until, seconds, strength, owed, nextStain;
        }

        /// <summary>Trozo que vuela, mancha donde cae y se queda un rato.</summary>
        class Chunk
        {
            public Transform view;
            public Vector3 velocity, spin, scale;
            public float dies;
            public bool landed;
        }

        class Stain
        {
            public GameObject view;
            public MeshRenderer renderer;
            public MaterialPropertyBlock block;
            public float dies;
        }

        readonly List<Stain> m_Stains = new();   // de la más antigua a la más reciente
        readonly List<(Vector3 point, float until)> m_Leaks = new();   // manchas del techo que gotean
        readonly List<Wound> m_Wounds = new();
        readonly List<Chunk> m_Chunks = new();
        ParticleSystem m_Drops;
        Material m_BloodMaterial, m_ScorchMaterial, m_DropMaterial;
        Texture2D m_DropTexture;
        Mesh m_ChunkMesh;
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
            Destroy(m_DropMaterial);
            Destroy(m_DropTexture);
            Destroy(m_ChunkMesh);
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
            main.maxParticles = 1500;
            main.startSpeed = 0f;
            var emission = m_Drops.emission;
            emission.enabled = false;
            var renderer = m_Drops.GetComponent<ParticleSystemRenderer>();
            // Gotas redondas: sin textura serían cuadrados
            const int size = 32;
            m_DropTexture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x - size * 0.5f + 0.5f, y - size * 0.5f + 0.5f).magnitude / (size * 0.5f);
                m_DropTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.55f, 1f, r))));
            }
            m_DropTexture.Apply();
            m_DropMaterial = new Material(dropMaterial) { mainTexture = m_DropTexture };
            renderer.sharedMaterial = m_DropMaterial;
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
            Instance.Burst(point, direction, gore switch { 1 => deadly ? 24 : 10, 2 => deadly ? 80 : 26, _ => deadly ? 150 : 45 }, false);
            Instance.Splash(point, direction, gore switch { 1 => deadly ? 2 : 1, 2 => deadly ? 7 : 2, _ => deadly ? 12 : 4 }, deadly);
            Sfx.Play(Sound.Splat, point, deadly ? 1f : 0.7f, deadly ? Random.Range(0.7f, 0.85f) : Random.Range(0.95f, 1.15f));
        }

        static Color DropColor()
        {
            var color = GameSettings.ColorOf(GameSettings.Instance.bloodColor) * Random.Range(0.65f, 1.15f);
            color.a = 1f;
            return color;
        }

        /// <summary>
        /// Abre una herida que suelta sangre a latidos. point es local a frame; part es la parte del cuerpo a la que va
        /// pegada, para que el chorro caiga con ella.
        /// </summary>
        public static void Bleed(Transform part, Vector3 point, Transform frame, float seconds, float strength)
        {
            if (Instance == null || GameSettings.Instance.gore < 2) return;
            Instance.m_Wounds.Add(new Wound
            {
                // Una parte arrancada tiene escala 0: se usa el punto tal cual de la que la sujeta
                part = part.lossyScale.x > 0f ? part : part.parent, body = part.GetComponentInParent<Zombie>().transform,
                local = (part.lossyScale.x > 0f ? part : part.parent).InverseTransformPoint(frame == part ? part.position : frame.TransformPoint(point)),
                until = Time.time + seconds, seconds = seconds, strength = strength * (GameSettings.Instance.gore == 3 ? 1.5f : 1f)
            });
        }

        /// <summary>Una gota que cae al suelo y lo mancha: el rastro de un herido.</summary>
        public static void Drip(Vector3 point)
        {
            if (Instance != null) Instance.TryMark(new Ray(point, Vector3.down), Random.Range(0.1f, 0.24f), 1f, false);
        }

        /// <summary>Trozos de carne que salen despedidos.</summary>
        public static void Chunks(Vector3 point, Vector3 direction, int count, Material material)
        {
            if (Instance == null) return;
            if (Instance.m_ChunkMesh == null) Instance.m_ChunkMesh = ChunkMesh();
            for (int i = 0; i < count; i++)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor(s_Skin, DropColor() * 1.2f);
                block.SetColor(s_Outline, Color.black);
                var scale = Vector3.one * Random.Range(0.025f, 0.065f);
                scale.y *= Random.Range(0.6f, 1.6f);
                Instance.Throw("Trozo", Instance.m_ChunkMesh, material, block, point + Random.insideUnitSphere * 0.06f, Random.rotation, scale,
                               direction * Random.Range(0.5f, 2.2f) + Random.insideUnitSphere * 1.5f + Vector3.up * Random.Range(0.8f, 2.4f));
            }
        }

        /// <summary>Un miembro arrancado: sale volando con la misma forma y los mismos colores. Se llama antes de quitarlo del cuerpo.</summary>
        public static void Limb(Transform part, Vector3 direction, MaterialPropertyBlock look)
        {
            if (Instance == null) return;
            var filter = part.GetComponentInChildren<MeshFilter>();
            if (filter == null) return;
            var block = new MaterialPropertyBlock();
            var renderer = filter.GetComponent<MeshRenderer>();
            renderer.GetPropertyBlock(block);
            block.SetFloat(s_Wounds, 0.9f);
            block.SetColor(s_Outline, Color.black);
            var from = filter.transform;
            Instance.Throw("Miembro", filter.sharedMesh, renderer.sharedMaterial, block, from.position, from.rotation, from.lossyScale,
                           direction * 1.6f + Random.insideUnitSphere + Vector3.up * 2f);
        }

        void Throw(string name, Mesh mesh, Material material, MaterialPropertyBlock block, Vector3 point, Quaternion rotation, Vector3 scale, Vector3 velocity)
        {
            int max = GameSettings.Instance.maxChunks;
            if (max == 0) return;
            while (m_Chunks.Count >= max) RemoveChunk(0);
            var view = new GameObject(name);
            view.transform.SetParent(transform, false);
            view.transform.SetPositionAndRotation(point, rotation);
            view.transform.localScale = scale;
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.SetPropertyBlock(block);
            m_Chunks.Add(new Chunk
            {
                view = view.transform, velocity = velocity, spin = Random.insideUnitSphere * 700f, scale = scale,
                dies = Time.time + GameSettings.Instance.chunkSeconds * Random.Range(0.8f, 1.2f)
            });
        }

        void RemoveChunk(int index)
        {
            Destroy(m_Chunks[index].view.gameObject);
            m_Chunks.RemoveAt(index);
        }

        /// <summary>Esfera abollada con las caras marcadas, pintada como piel para que tome el color de la sangre.</summary>
        static Mesh ChunkMesh()
        {
            const int rings = 5, sides = 7;
            var grid = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
            for (int s = 0; s < sides; s++)
            {
                float a = Mathf.PI * r / rings, b = 2f * Mathf.PI * s / sides;
                float bump = r == 0 || r == rings ? 1f : Random.Range(0.6f, 1.15f);
                grid[r, s] = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)) * (0.5f * bump);
            }
            var vertices = new List<Vector3>();
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                vertices.AddRange(new[] { grid[r, s], grid[r, n], grid[r + 1, s], grid[r, n], grid[r + 1, n], grid[r + 1, s] });
            }
            var triangles = new int[vertices.Count];
            var colors = new Color[vertices.Count];
            for (int i = 0; i < triangles.Length; i++)
            {
                triangles[i] = i;
                float shade = 0.7f + 0.3f * Mathf.Repeat(i / 6 * 0.37f, 1f);
                colors[i] = new Color(shade, shade, shade, 1f);
            }
            var mesh = new Mesh { name = "Trozo" };
            mesh.SetVertices(vertices);
            mesh.triangles = triangles;
            mesh.colors = colors;
            mesh.RecalculateNormals();
            return mesh;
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
            int gore = GameSettings.Instance.gore;
            float power = gore == 3 ? 1.5f : gore == 2 ? 1.25f : 1f;
            for (int i = 0; i < count; i++)
            {
                var velocity = (direction * 1.5f + Random.insideUnitSphere * 1.4f + Vector3.up * 0.6f) * Random.Range(0.5f, 1.3f);
                if (ash) Drop(point + Random.insideUnitSphere * 0.25f, velocity * 0.5f, 0.6f, new Color(0.35f, 0.33f, 0.32f, 1f));
                else Drop(point, velocity * power, Random.Range(0.5f, 0.9f), DropColor(), power * (Random.value < 0.15f ? 1.8f : 1f));
            }
            if (ash || gore < 2) return;
            // Nube fina que queda un instante en el aire
            for (int i = 0; i < count / 10; i++)
            {
                var mist = DropColor();
                mist.a = 0.3f;
                Drop(point + Random.insideUnitSphere * 0.08f, direction * 0.8f + Random.insideUnitSphere * 0.6f + Vector3.up * 0.8f, 0.35f, mist, 8f);
            }
        }

        void Drop(Vector3 point, Vector3 velocity, float life, Color color, float scale = 1f) => m_Drops.Emit(new ParticleSystem.EmitParams
        {
            position = point, velocity = velocity, startLifetime = life,
            startSize = Random.Range(0.008f, 0.022f) * scale, startColor = color
        }, 1);

        /// <summary>Una mancha sigue la dirección del golpe; las demás se abren o caen al suelo.</summary>
        void Splash(Vector3 point, Vector3 direction, int count, bool deadly)
        {
            int gore = GameSettings.Instance.gore;
            float size = gore == 1 ? 0.6f : gore == 3 ? 1.5f : 1.2f;
            if (!deadly) size *= 0.75f;
            for (int i = 0; i < count; i++)
            {
                var way = i switch
                {
                    0 => direction,
                    1 => Vector3.down + direction * 0.3f,
                    2 when gore == 3 => Vector3.up + direction * 0.2f,
                    _ => direction + Random.insideUnitSphere * 0.9f
                };
                // Unas pocas grandes y muchas pequeñas alrededor
                TryStain(new Ray(point, way.normalized), Random.Range(0.28f, 0.5f) * size * (i > 4 ? 0.55f : 1f));
            }
            if (gore > 1 && deadly) TryMark(new Ray(point, Vector3.down), gore == 3 ? 1.5f : 1f, Reach, false, PoolSeconds);   // charco que se extiende
        }

        /// <summary>Quemadura de un poder donde da el rayo.</summary>
        public static void Scorch(Ray ray, float size, float reach = 15f)
        {
            if (Instance != null) Instance.TryMark(ray, size, reach, true);
        }

        /// <summary>Deja una mancha de sangre en la primera superficie real que encuentre el rayo.</summary>
        public bool TryStain(Ray ray, float size) => TryMark(ray, size, Reach, false);

        bool TryMark(Ray ray, float size, float reach, bool scorch, float pool = 0f)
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
            stain.block.SetFloat(s_Pool, pool);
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
            m_Wounds.Clear();
            while (m_Chunks.Count > 0) RemoveChunk(0);
        }

        void UpdateWounds(float dt)
        {
            for (int i = m_Wounds.Count - 1; i >= 0; i--)
            {
                var wound = m_Wounds[i];
                if (Time.time > wound.until || wound.part == null || !wound.body.gameObject.activeInHierarchy)
                {
                    m_Wounds.RemoveAt(i);
                    continue;
                }
                // Late y va perdiendo fuerza
                float left = (wound.until - Time.time) / wound.seconds, beat = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 9f));
                float force = wound.strength * beat * (0.3f + 0.7f * left);
                var point = wound.part.TransformPoint(wound.local);
                var way = (point - wound.part.position + wound.part.up * 0.1f).normalized;
                for (wound.owed += 110f * force * dt; wound.owed >= 1f; wound.owed--)
                    Drop(point, way * (1.6f * force) + Vector3.up * (0.9f * force) + Random.insideUnitSphere * 0.35f, 0.8f, DropColor(), 1.5f);
                if (Time.time < wound.nextStain) continue;
                wound.nextStain = Time.time + 0.3f;
                TryStain(new Ray(point, (Vector3.down + way * 0.5f + Random.insideUnitSphere * 0.5f).normalized), Random.Range(0.12f, 0.3f) * wound.strength);
            }
        }

        void UpdateChunks(float dt)
        {
            for (int i = m_Chunks.Count - 1; i >= 0; i--)
            {
                var chunk = m_Chunks[i];
                if (Time.time > chunk.dies || chunk.view.position.y < RoomModel.FloorY - 1f)
                {
                    RemoveChunk(i);
                    continue;
                }
                if (chunk.landed)
                {
                    chunk.view.localScale = chunk.scale * Mathf.Clamp01(chunk.dies - Time.time);   // se encoge al final
                    continue;
                }
                chunk.velocity += Vector3.down * (Gravity * dt);
                var step = chunk.velocity * dt;
                if (!RoomHit.TryCast(new Ray(chunk.view.position, step), step.magnitude + 0.02f, out var hit))
                {
                    chunk.view.position += step;
                    chunk.view.Rotate(chunk.spin * dt, Space.World);
                    if (Random.value < dt * 25f) Drop(chunk.view.position, chunk.velocity * 0.3f, 0.5f, DropColor());
                    continue;
                }
                TryStain(new Ray(chunk.view.position - step, step), Random.Range(0.12f, 0.26f));
                chunk.view.position = hit.point + hit.normal * 0.02f;
                // En la pared rebota y cae; en el suelo se queda
                if (hit.normal.y > 0.5f) chunk.landed = true;
                else chunk.velocity = Vector3.Reflect(chunk.velocity, hit.normal) * 0.25f;
            }
        }

        void Update()
        {
            for (int i = m_Stains.Count - 1; i >= 0; i--)
                if (Time.time >= m_Stains[i].dies) RemoveAt(i);

            if (Time.deltaTime > 0f)
            {
                UpdateWounds(Time.deltaTime);
                UpdateChunks(Time.deltaTime);
            }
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
