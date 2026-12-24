using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Caro5D.Game
{
    /// <summary>Flat shapes on the table, collected into one mesh. Later shapes cover earlier ones.</summary>
    public sealed class Sketch
    {
        const int RingParts = 20;

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();

        public void Square(Vector2 centre, float size, Color32 color)
        {
            var half = size / 2;
            Quad(centre + new Vector2(-half, -half), centre + new Vector2(half, -half),
                centre + new Vector2(half, half), centre + new Vector2(-half, half), color);
        }

        public void Line(Vector2 from, Vector2 to, float width, Color32 color)
        {
            var along = (to - from).normalized * (width / 2);
            var across = new Vector2(-along.y, along.x);
            Quad(from - across, to - across, to + across, from + across, color);
        }

        public void Ring(Vector2 centre, float radius, float width, Color32 color)
        {
            var from = Vector2.right;
            for (var i = 1; i <= RingParts; i++)
            {
                var angle = i * 2 * Mathf.PI / RingParts;
                var to = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Quad(centre + from * (radius - width), centre + to * (radius - width), centre + to * radius, centre + from * radius, color);
                from = to;
            }
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            var first = vertices.Count;
            Add(a, color);
            Add(b, color);
            Add(c, color);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
        }

        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            var first = vertices.Count;
            Triangle(a, b, c, color);
            Add(d, color);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        void Add(Vector2 point, Color32 color)
        {
            vertices.Add(new Vector3(point.x, 0, point.y));
            colors.Add(color);
        }

        public void CopyTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }
    }
}
