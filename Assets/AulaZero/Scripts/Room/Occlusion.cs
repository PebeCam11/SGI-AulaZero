using System.Collections.Generic;
using UnityEngine;

namespace AulaZero
{
    public enum OcclusionMode { None, Room, RoomAndHands }

    /// <summary>
    /// Lo real tapa a lo virtual: la malla de la sala y las manos se dibujan solo en profundidad, así se ve el
    /// passthrough y desaparece lo que queda detrás. No usa el sensor de profundidad, que en este proyecto
    /// necesitaría otro paquete de OpenXR.
    /// </summary>
    public class Occlusion : MonoBehaviour
    {
        [Tooltip("Retrocede unos centímetros para tolerar los errores del escaneo.")]
        public Material roomMaterial;
        public Material handMaterial;
        public OVRMeshRenderer[] hands;

        readonly List<GameObject> m_Occluders = new();
        readonly List<Material> m_HandMaterials = new();
        static Mesh s_Quad, s_Cube;

        static readonly int s_StencilId = Shader.PropertyToID("_Stencil");

        public int OccluderCount => m_Occluders.Count;

        void OnEnable()
        {
            m_HandMaterials.Clear();
            handMaterial.SetFloat(s_StencilId, 1f);   // a través de las manos no se ve la silueta de los zombis
            foreach (var hand in hands) m_HandMaterials.Add(hand.GetComponent<SkinnedMeshRenderer>().sharedMaterial);
            GameSettings.Instance.Changed += Apply;
            RoomModel.WhenReady(Build);
        }

        void OnDisable()
        {
            GameSettings.Instance.Changed -= Apply;
            RoomModel.CancelWhenReady(Build);
            foreach (var occluder in m_Occluders) Destroy(occluder);
            m_Occluders.Clear();
        }

        void Build()
        {
            foreach (var occluder in m_Occluders) Destroy(occluder);
            m_Occluders.Clear();
            if (RoomModel.ScanMesh != null)
                Add(RoomModel.ScanMesh, RoomModel.Room.GlobalMeshAnchor.transform, Vector3.zero, Vector3.one);
            else
                foreach (var surface in RoomModel.Surfaces)
                {
                    // Por la puerta y la ventana se tiene que poder ver salir a los zombis
                    if (surface.Type is SurfaceType.Door or SurfaceType.Window or SurfaceType.WallArt) continue;
                    var center = surface.Transform.InverseTransformPoint(surface.Center);
                    var size = surface.Size;
                    if (surface.IsFurniture) Add(Primitive(ref s_Cube, PrimitiveType.Cube), surface.Transform, center, size);
                    else Add(Primitive(ref s_Quad, PrimitiveType.Quad), surface.Transform, center, new Vector3(size.x, size.y, 1f));
                }
            Apply();
        }

        void Add(Mesh mesh, Transform anchor, Vector3 position, Vector3 scale)
        {
            var occluder = new GameObject("Oclusor");
            // Hijo del ancla para moverse con ella
            occluder.transform.SetParent(anchor, false);
            occluder.transform.localPosition = position;
            occluder.transform.localScale = scale;
            occluder.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = occluder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = roomMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Occluders.Add(occluder);
        }

        static Mesh Primitive(ref Mesh mesh, PrimitiveType type)
        {
            if (mesh != null) return mesh;
            var sample = GameObject.CreatePrimitive(type);
            mesh = sample.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sample);
            return mesh;
        }

        void Apply()
        {
            var mode = GameSettings.Instance.occlusion;
            foreach (var occluder in m_Occluders) occluder.SetActive(mode != OcclusionMode.None);
            // Con las manos de verdad a la vista no se dibujan las virtuales
            for (int i = 0; i < hands.Length; i++)
            {
                if (hands[i] == null) continue;   // al salir de Play ya puede no existir
                var material = mode == OcclusionMode.RoomAndHands ? handMaterial : m_HandMaterials[i];
                hands[i].GetComponent<SkinnedMeshRenderer>().sharedMaterial = material;
                hands[i].SetMaterial(material);   // si no, repondría el suyo
            }
        }
    }
}
