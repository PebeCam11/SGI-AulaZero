using System;
using System.Collections.Generic;
using UnityEngine;

namespace AulaZero
{
    /// <summary>
    /// Formas planas hechas por código para los paneles y las marcas: rectángulos redondeados con degradado, marcos e
    /// iconos. Miran hacia -Z, donde está el jugador, y se dibujan como WorldText.CreateBackground.
    /// </summary>
    public static class UiShapes
    {
        const int CornerPoints = 7;

        public static MeshRenderer Create(string name, Transform parent, Mesh mesh, Color color, int order)
        {
            var shape = WorldText.CreateBackground(name, parent, color, order);
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            shape.sharedMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            return shape;
        }

        public static Mesh Rounded(Vector2 size, float radius, Color top, Color bottom)
        {
            var builder = new Builder();
            builder.Fan(Vector2.zero, Outline(size, radius));
            return builder.Build(point => Color.Lerp(bottom, top, point.y / size.y + 0.5f));
        }

        /// <summary>Solo el borde, hacia dentro.</summary>
        public static Mesh Frame(Vector2 size, float radius, float thickness, Color top, Color bottom)
        {
            var builder = new Builder();
            builder.Ring(Outline(size, radius), Outline(size - Vector2.one * (thickness * 2f), radius - thickness), true);
            return builder.Build(point => Color.Lerp(bottom, top, point.y / size.y + 0.5f));
        }

        static List<Vector2> Outline(Vector2 size, float radius)
        {
            var points = new List<Vector2>();
            var inner = size * 0.5f - Vector2.one * radius;
            for (int corner = 0; corner < 4; corner++)
            {
                var center = new Vector2(corner < 2 ? inner.x : -inner.x, corner is 0 or 3 ? inner.y : -inner.y);
                for (int i = 0; i < CornerPoints; i++) points.Add(center + Polar(radius, corner * 90f + 90f * i / (CornerPoints - 1)));
            }
            return points;
        }

        /// <summary>Grados desde arriba, en el sentido de las agujas del reloj.</summary>
        static Vector2 Polar(float radius, float degrees) =>
            new(radius * Mathf.Sin(degrees * Mathf.Deg2Rad), radius * Mathf.Cos(degrees * Mathf.Deg2Rad));

        static List<Vector2> Arc(float radius, float from, float to, int steps)
        {
            var points = new List<Vector2>();
            for (int i = 0; i <= steps; i++) points.Add(Polar(radius, Mathf.Lerp(from, to, (float)i / steps)));
            return points;
        }

        // ---------------------------------------------------------------- marca de daño e iconos

        /// <summary>Arco centrado arriba, que se desvanece en las puntas, con una flecha hacia fuera.</summary>
        public static Mesh HitArc(float inner, float outer, float degrees)
        {
            float half = degrees * 0.5f, tip = (outer - inner) * 1.1f;
            var builder = new Builder();
            builder.Ring(Arc(outer, -half, half, 24), Arc(inner, -half, half, 24), false);
            builder.Fan(new Vector2(0f, outer + tip * 0.3f), new() { new(0f, outer + tip), new(tip, outer), new(-tip, outer) });
            return builder.Build(point => new Color(1f, 1f, 1f, Mathf.Clamp01(2.2f * (1f - Mathf.Abs(Mathf.Atan2(point.x, point.y)) * Mathf.Rad2Deg / half))));
        }

        public static Mesh Crosshair(float radius)
        {
            var builder = new Builder();
            builder.Ring(Arc(radius * 0.75f, 0f, 360f, 32), Arc(radius * 0.58f, 0f, 360f, 32), false);
            builder.Fan(Vector2.zero, Arc(radius * 0.16f, 0f, 360f, 16));
            for (int i = 0; i < 4; i++)
            {
                Vector2 outer = Polar(radius * 1.05f, i * 90f), inner = Polar(radius * 0.4f, i * 90f), side = Polar(radius * 0.085f, i * 90f + 90f);
                builder.Fan((outer + inner) * 0.5f, new() { outer - side, outer + side, inner + side, inner - side });
            }
            return builder.Build(_ => Color.white);
        }

        public static Mesh Bolt(float radius)
        {
            Vector2 P(float x, float y) => new Vector2(x, y) * radius;
            var builder = new Builder();
            // Dos triángulos que se solapan en el centro
            builder.Fan(P(-0.05f, 0.2f), new() { P(0.3f, 1f), P(0.1f, -0.12f), P(-0.6f, -0.12f) });
            builder.Fan(P(0.05f, -0.2f), new() { P(-0.1f, 0.12f), P(0.6f, 0.12f), P(-0.3f, -1f) });
            return builder.Build(_ => Color.white);
        }

        public static Mesh Crest(float radius)
        {
            // Mitad derecha de un escudo, de arriba abajo; la izquierda es su reflejo
            var right = new Vector2[] { new(0f, 1f), new(0.42f, 0.82f), new(0.84f, 0.74f), new(0.84f, 0.2f), new(0.74f, -0.2f), new(0.5f, -0.6f), new(0f, -1f) };
            List<Vector2> Shape(float scale)
            {
                var points = new List<Vector2>(right);
                for (int i = right.Length - 2; i > 0; i--) points.Add(new Vector2(-right[i].x, right[i].y));
                return points.ConvertAll(point => point * (radius * scale));
            }
            var builder = new Builder();
            builder.Ring(Shape(1f), Shape(0.8f), true);
            builder.Fan(Vector2.zero, Shape(0.6f));
            return builder.Build(_ => Color.white);
        }

        public static Mesh Star(float radius, int tips)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < tips * 2; i++) points.Add(Polar(i % 2 == 0 ? radius : radius * 0.5f, 180f * i / tips));
            var builder = new Builder();
            builder.Fan(Vector2.zero, points);
            return builder.Build(_ => Color.white);
        }

        class Builder
        {
            readonly List<Vector3> m_Points = new();
            readonly List<int> m_Triangles = new();

            public void Fan(Vector2 center, List<Vector2> outline)
            {
                int first = m_Points.Count, count = outline.Count;
                m_Points.Add(center);
                foreach (var point in outline) m_Points.Add(point);
                for (int i = 0; i < count; i++) m_Triangles.AddRange(new[] { first, first + 1 + i, first + 1 + (i + 1) % count });
            }

            public void Ring(List<Vector2> outer, List<Vector2> inner, bool closed)
            {
                int first = m_Points.Count, count = outer.Count;
                foreach (var point in outer) m_Points.Add(point);
                foreach (var point in inner) m_Points.Add(point);
                for (int i = 0; i < (closed ? count : count - 1); i++)
                {
                    int a = first + i, b = first + (i + 1) % count;
                    m_Triangles.AddRange(new[] { a, b, a + count, b, b + count, a + count });
                }
            }

            // El color de los vértices, al contrario que el del material, no lo convierte Unity
            public Mesh Build(Func<Vector2, Color> color)
            {
                var mesh = new Mesh();
                mesh.SetVertices(m_Points);
                mesh.SetTriangles(m_Triangles, 0);
                mesh.SetColors(m_Points.ConvertAll(point => color(point).linear));
                return mesh;
            }
        }
    }
}
