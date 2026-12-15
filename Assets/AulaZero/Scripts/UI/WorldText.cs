using UnityEngine;

namespace AulaZero
{
    /// <summary>Texto 3D sencillo para avisos y depuración.</summary>
    public static class WorldText
    {
        const int FontSize = 64;

        /// <param name="height">Altura aproximada de una línea, en metros.</param>
        public static TextMesh Create(string name, Transform parent, float height)
        {
            var text = new GameObject(name).AddComponent<TextMesh>();
            text.transform.SetParent(parent, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.fontSize = FontSize;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            SetHeight(text, height);
            return text;
        }

        /// <summary>Fondo de color de 1 × 1 m que se ve aunque haya una pared por delante.</summary>
        public static MeshRenderer CreateBackground(string name, Transform parent, Color color, int order)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            var renderer = quad.GetComponent<MeshRenderer>();
            var material = new Material(Shader.Find("Hidden/Internal-Colored")) { color = color };
            material.SetInt("_ZWrite", 0);
            material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return renderer;
        }

        public static void SetHeight(TextMesh text, float height) => text.characterSize = height * 10f / FontSize;

        /// <summary>Gira el texto para que se lea desde head.</summary>
        public static void Face(Transform text, Vector3 head)
        {
            var look = text.position - head;
            if (look.sqrMagnitude > 0.001f) text.rotation = Quaternion.LookRotation(look, Vector3.up);
        }
    }
}
