using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Caro5D.Game
{
    /// <summary>What lies in front of what on one board, from the back to the front.</summary>
    public enum Sheet { Glow, Frame, Edge, Paper, Played, Grid, Band, Stone, Ring, Pointer }

    /// <summary>
    /// Flat shapes, collected into one mesh for the shader "Table". They are either on the desk, or on a board, which may
    /// stand on the desk. On the desk later shapes cover earlier ones.
    /// </summary>
    public sealed class Sketch
    {
        const int RingParts = 20, CornerParts = 4;

        /// <summary>Between two sheets, just enough for the depth buffer.</summary>
        const float SheetGap = .03f;

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector4> places = new List<Vector4>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();

        Vector2? board;
        float height;
        Func<Vector3, Vector3>? turn;

        /// <summary>From here on points are on the desk, or at a height above it.</summary>
        public Sketch OnDesk(float height)
        {
            (board, this.height) = (null, height);
            return this;
        }

        /// <summary>From here on points are on the board with this middle.</summary>
        /// <param name="turn">Moves the points of a board that is turning, also towards the viewer.</param>
        public Sketch OnBoard(Vector2 centre, Func<Vector3, Vector3>? turn = null)
        {
            (board, this.turn) = (centre, turn);
            return this;
        }

        public Sheet Sheet { get; set; }

        public void Square(Vector2 centre, float size, Color32 color)
        {
            var half = size / 2;
            Quad(centre + new Vector2(-half, -half), centre + new Vector2(half, -half),
                centre + new Vector2(half, half), centre + new Vector2(-half, half), color);
        }

        public void Card(Vector2 centre, float size, float corner, Color32 color) => Card(centre, new Vector2(size, size), corner, color);

        /// <summary>A rectangle with round corners.</summary>
        public void Card(Vector2 centre, Vector2 size, float corner, Color32 color)
        {
            const int Points = 4 * (CornerParts + 1);
            var inner = size / 2 - new Vector2(corner, corner);
            var first = vertices.Count;
            Add(centre, color);
            for (var i = 0; i < Points; i++)
            {
                var quarter = i / (CornerParts + 1);
                var angle = (quarter + (float)(i % (CornerParts + 1)) / CornerParts) * Mathf.PI / 2;
                var middle = new Vector2(quarter == 0 || quarter == 3 ? inner.x : -inner.x, quarter < 2 ? inner.y : -inner.y);
                Add(centre + middle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * corner, color);
                triangles.Add(first);
                triangles.Add(first + 1 + i);
                triangles.Add(first + 1 + (i + 1) % Points);
            }
        }

        public void Line(Vector2 from, Vector2 to, float width, Color32 color)
        {
            var across = Across(from, to, width);
            Quad(from - across, to - across, to + across, from + across, color);
        }

        static Vector2 Across(Vector2 from, Vector2 to, float width) => Vector2.Perpendicular((to - from).normalized) * (width / 2);

        /// <summary>
        /// A curve that leaves one board and gets to another one. Every point has the middle of a board, or of a place between
        /// two boards, and its place seen from there. Two strips across each other, so that one is seen however the boards stand.
        /// </summary>
        /// <param name="dash">How many points are drawn before as many are left out, or 0 for all.</param>
        public void Curve(IReadOnlyList<(Vector2 Centre, Vector2 At)> points, float width, Color32 color, int dash = 0)
        {
            foreach (var across in new[] { new Vector2(width / 2, 0), new Vector2(0, width / 2) })
                for (var i = 0; i < points.Count; i++)
                {
                    OnBoard(points[i].Centre);
                    Add(points[i].At - across, color);
                    Add(points[i].At + across, color);
                    if (i == 0 || (dash > 0 && (i - 1) / dash % 2 != 0)) continue;
                    var first = vertices.Count - 4;
                    triangles.AddRange(new[] { first, first + 1, first + 3, first, first + 3, first + 2 });
                }
        }

        /// <summary>Light that gets weaker from the middle to the edge.</summary>
        public void Glow(Vector2 centre, float radius, Color32 color)
        {
            const int Points = 48;
            var first = vertices.Count;
            Add(centre, color);
            for (var i = 0; i < Points; i++)
            {
                var angle = i * 2 * Mathf.PI / Points;
                Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, new Color32(color.r, color.g, color.b, 0));
                triangles.AddRange(new[] { first, first + 1 + i, first + 1 + (i + 1) % Points });
            }
        }

        /// <summary>A stroke of a pen through these points. It is thinner where the pen comes down and where it leaves the paper.</summary>
        /// <param name="part">How much of the way is drawn, from 0 to 1.</param>
        public void Stroke(IReadOnlyList<Vector2> points, float width, Color32 color, float part = 1, float ends = .55f)
        {
            var last = (points.Count - 1) * Mathf.Clamp01(part);
            if (last <= 0) return;
            var count = Mathf.CeilToInt(last) + 1;
            for (var i = 0; i < count; i++)
            {
                var at = i < last ? points[i] : Vector2.Lerp(points[i - 1], points[i], last - (i - 1));
                var way = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                var across = Vector2.Perpendicular(way) * (width / 2 * (i == 0 || i == points.Count - 1 ? ends : 1));
                Add(at - across, color);
                Add(at + across, color);
                if (i == 0) continue;
                var first = vertices.Count - 4;
                triangles.AddRange(new[] { first, first + 1, first + 3, first, first + 3, first + 2 });
            }
        }

        /// <param name="part">How much of the ring is drawn, from 0 to 1.</param>
        public void Ring(Vector2 centre, float radius, float width, Color32 color, float part = 1)
        {
            var from = Vector2.up;
            for (var i = 1; i <= RingParts * part; i++)
            {
                var angle = Mathf.PI / 2 + i * 2 * Mathf.PI / RingParts;
                var to = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Quad(centre + from * (radius - width), centre + to * (radius - width), centre + to * radius, centre + from * radius, color);
                from = to;
            }
        }

        /// <summary>An arrow that sticks out of the front of the board, or out of its back when it is shorter than nothing.</summary>
        public void Spike(Vector2 at, float length, float width, Color32 color)
        {
            // Two flat arrows across each other, so that one of them is seen from every side.
            foreach (var across in new[] { new Vector2(width / 2, 0), new Vector2(0, width / 2) })
            {
                var first = vertices.Count;
                Add(at - across, color);
                Add(at + across, color);
                Add(at + across, color, length * .7f);
                Add(at - across, color, length * .7f);
                Add(at + across * 3, color, length * .7f);
                Add(at - across * 3, color, length * .7f);
                Add(at, color, length);
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3, first + 4, first + 5, first + 6 });
            }
        }

        /// <summary>The four corners of a cell where a stone is missing. A ring would look like an O.</summary>
        public void Corners(Vector2 centre, float half, float width, Color32 color)
        {
            var arm = half * .62f;
            foreach (var x in new[] { -1, 1 })
                foreach (var y in new[] { -1, 1 })
                {
                    var corner = centre + new Vector2(x, y) * half;
                    Line(corner, corner - new Vector2(x * arm, 0), width, color);
                    Line(corner + new Vector2(0, y * width / 2), corner - new Vector2(0, y * arm), width, color);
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

        /// <param name="front">How far in front of the board.</param>
        void Add(Vector2 point, Color32 color, float front = 0)
        {
            if (board is Vector2 centre)
            {
                var place = new Vector3(point.x, point.y, front);
                if (turn != null) place = turn(place);
                vertices.Add(new Vector3(centre.x, 0, centre.y));
                places.Add(new Vector4(place.x, place.y, place.z + (int)Sheet * SheetGap, 1));
            }
            else
            {
                vertices.Add(new Vector3(point.x, height, point.y));
                places.Add(Vector4.zero);
            }
            colors.Add(color);
        }

        /// <summary>Shapes on one board, kept to be drawn again at another place.</summary>
        public sealed class Part
        {
            internal Vector4[] Places = null!;
            internal Color32[] Colors = null!;
            internal int[] Triangles = null!;
        }

        /// <summary>Everything in this sketch, which must all be on one board.</summary>
        public Part ToPart() => new Part { Places = places.ToArray(), Colors = colors.ToArray(), Triangles = triangles.ToArray() };

        public void Add(Part part, Vector2 centre)
        {
            var first = vertices.Count;
            var at = new Vector3(centre.x, 0, centre.y);
            for (var i = 0; i < part.Places.Length; i++) vertices.Add(at);
            places.AddRange(part.Places);
            colors.AddRange(part.Colors);
            foreach (var corner in part.Triangles) triangles.Add(first + corner);
        }

        public void CopyTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, places);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);

            // The shader moves the points, so Unity cannot tell what is in the picture.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        }
    }
}
