using System;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>What the pictures on the buttons show.</summary>
    public enum Icon { Pencil, Undo, Everything, Look, Lamp, Row, Book, Sheet, Sound }

    /// <summary>A picture that draws itself. It never gets the mouse.</summary>
    public sealed class Drawing : VisualElement
    {
        public Drawing(string style, Action<Painter2D, Rect> draw)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList(style);
            Drawings.DrawOn(this, draw);
        }
    }

    /// <summary>The things on the desk around the boards: paper, a ruler, labels and little sketches made with a pen.</summary>
    public static class Drawings
    {
        static readonly Color ink = new Color32(52, 42, 34, 255);
        static readonly Color paper = new Color32(254, 252, 245, 255);
        static readonly Color blueLine = new Color32(176, 202, 232, 150), redLine = new Color32(236, 120, 120, 200);
        static readonly Color hole = new Color32(60, 45, 36, 255);
        static readonly Color shadow = new Color32(20, 12, 7, 90);

        public static void DrawOn(VisualElement element, Action<Painter2D, Rect> draw) => element.generateVisualContent += context =>
        {
            var size = element.layout.size;
            if (!(size.x > 1 && size.y > 1)) return;
            context.painter2D.lineCap = LineCap.Round;
            context.painter2D.lineJoin = LineJoin.Round;
            draw(context.painter2D, new Rect(Vector2.zero, size));
        };

        static void Fill(Painter2D p, Color color, params Vector2[] points)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(points[0]);
            foreach (var point in points.Skip(1)) p.LineTo(point);
            p.ClosePath();
            p.Fill();
        }

        static void Fill(Painter2D p, Color color, Rect r) =>
            Fill(p, color, r.min, new Vector2(r.xMax, r.yMin), r.max, new Vector2(r.xMin, r.yMax));

        static void Dot(Painter2D p, Color color, Vector2 at, float radius)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(at, radius, 0, 360);
            p.Fill();
        }

        static void Stroke(Painter2D p, Color color, float width, params Vector2[] points)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(points[0]);
            foreach (var point in points.Skip(1)) p.LineTo(point);
            p.Stroke();
        }

        static void Circle(Painter2D p, Color color, float width, Vector2 at, float radius, float from = 0, float to = 360) =>
            Stroke(p, color, width, Enumerable.Range(0, 25).Select(i =>
            {
                // Not quite round, like everything that is drawn by hand.
                var angle = Mathf.Lerp(from, to, i / 24f) * Mathf.Deg2Rad;
                return at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * (1 + .035f * Mathf.Sin(2 * angle + at.x)));
            }).ToArray());

        /// <summary>A page of the exercise book, torn out at the holes. Lines are only for pages with little text on them.</summary>
        public static void Page(VisualElement element, bool hasLines) => DrawOn(element, (p, r) =>
        {
            Fill(p, shadow, new Rect(4, 6, r.width, r.height));
            Fill(p, paper, r);
            for (var y = 58f; hasLines && y < r.height - 8; y += 24) Stroke(p, blueLine, 1, new Vector2(0, y), new Vector2(r.width, y));
            Stroke(p, redLine, 1.5f, new Vector2(0, 30), new Vector2(r.width, 30));
            var count = Mathf.Max(2, Mathf.RoundToInt(r.width / 26));
            for (var i = 0; i < count; i++)
            {
                var at = new Vector2((i + .5f) * r.width / count, 14);
                Dot(p, hole, at, 4.5f);
                Stroke(p, hole, 2, at, at + new Vector2(2, -14));
            }
        });

        /// <summary>The label on an exercise book: a white card with a double frame in the colour of its owner.</summary>
        public static void NameLabel(VisualElement element, Side side) => DrawOn(element, (p, r) =>
        {
            Fill(p, shadow, new Rect(3, 5, r.width, r.height));
            Fill(p, paper, r);
            foreach (var (inset, width) in new[] { (4f, 3f), (9f, 1f) })
            {
                var frame = new Rect(inset, inset, r.width - 2 * inset, r.height - 2 * inset);
                Stroke(p, Palette.Of(side), width, frame.min, new Vector2(frame.xMax, frame.yMin), frame.max, new Vector2(frame.xMin, frame.yMax), frame.min, new Vector2(frame.xMin + 1, frame.yMin));
            }
        });

        /// <summary>A strip of paper that is taped to the desk.</summary>
        public static void TapedStrip(VisualElement element) => DrawOn(element, (p, r) =>
        {
            Fill(p, shadow, new Rect(3, 5, r.width, r.height));

            // Torn off at both ends.
            const int Teeth = 6;
            const float Depth = 5;
            Fill(p, paper, new Rect(Depth, 0, r.width - 2 * Depth, r.height));
            for (var i = 1; i < Teeth; i += 2)
                foreach (var (edge, tip) in new[] { (Depth, 0f), (r.width - Depth, r.width) })
                    Fill(p, paper, new Vector2(edge, (i - 1) * r.height / Teeth), new Vector2(tip, i * r.height / Teeth), new Vector2(edge, (i + 1) * r.height / Teeth));
            var tape = new Color32(240, 222, 160, 190);
            Fill(p, tape, new Vector2(-16, 8), new Vector2(14, -8), new Vector2(22, 6), new Vector2(-8, 22));
            Fill(p, tape, new Vector2(r.width + 16, 8), new Vector2(r.width - 14, -8), new Vector2(r.width - 22, 6), new Vector2(r.width + 8, 22));
        });

        /// <summary>A wooden ruler with a mark for every millimetre.</summary>
        public static void Ruler(VisualElement element) => DrawOn(element, (p, r) =>
        {
            Fill(p, shadow, new Rect(3, 5, r.width, r.height));
            Fill(p, new Color32(238, 202, 128, 255), r);
            Fill(p, new Color32(204, 162, 88, 255), new Rect(0, r.height - 5, r.width, 5));
            Fill(p, new Color32(250, 224, 164, 255), new Rect(0, 0, r.width, 2));
            for (var i = 1; i * 8 < r.width - 4; i++)
                Stroke(p, new Color32(122, 84, 40, 255), 1, new Vector2(i * 8, 0), new Vector2(i * 8, i % 10 == 0 ? 13 : i % 5 == 0 ? 10 : 6));
        });

        /// <summary>The stone of a side, as on the boards.</summary>
        public static Drawing Glyph(Side side, string style) => new Drawing(style, (p, r) =>
        {
            var (at, half, width) = (r.center, .36f * r.height, .15f * r.height);
            if (side == Side.O)
            {
                Circle(p, Palette.Of(side), width, at, half, -110, 275);
                return;
            }
            Stroke(p, Palette.Of(side), width, at + new Vector2(-1, -.95f) * half, at + new Vector2(.12f, -.02f) * half, at + new Vector2(.95f, 1) * half);
            Stroke(p, Palette.Of(side), width, at + new Vector2(.92f, -1) * half, at + new Vector2(-.02f, .1f) * half, at + new Vector2(-1, .92f) * half);
        });

        /// <summary>A circle for each energy: filled in, crossed out when it is spent, and gold when the preview would spend it.</summary>
        public static void Energy(Painter2D p, Rect r, Side side, int atStart, int left, int after)
        {
            const float Step = 19;
            for (var i = 0; i < atStart; i++)
            {
                var at = new Vector2(9 + i % 6 * Step, 9 + i / 6 * Step);
                if (i < left) Dot(p, i < after ? (Color)Palette.Of(side) : (Color)Palette.Gold, at, 5.2f);
                Circle(p, i < left ? ink : new Color(ink.r, ink.g, ink.b, .35f), 1.6f, at, 7, -80, 290);
                if (i >= left) Stroke(p, new Color(ink.r, ink.g, ink.b, .45f), 1.6f, at + new Vector2(-6, 5), at + new Vector2(6, -5));
            }
        }

        /// <summary>An arrow head that points this way on the panel.</summary>
        public static Drawing Pointer(Vector2 way, string style) => new Drawing(style, (p, r) =>
        {
            var (reach, side) = (way * (.42f * r.height), Vector2.Perpendicular(way) * (.42f * r.height));
            Fill(p, ink, r.center + reach, r.center - reach * .7f + side, r.center - reach * .7f - side);
        });

        /// <summary>A little board with a flag on it, turned by the card, so that the button shows what will happen.</summary>
        public static Drawing Card(Card card, string style) => new Drawing(style, (p, r) =>
        {
            var axes = Axes.Straight.After(card);
            var unit = Mathf.Min(r.width, r.height) / 24;
            Vector2 At(float x, float y) => r.center + new Vector2(axes.X.X * x + axes.Y.X * y, axes.X.Y * x + axes.Y.Y * y) * unit;

            var half = card == Rules.Card.Expand ? 6 : 8;
            if (card == Rules.Card.Expand)
                foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    Stroke(p, ink, 1.6f * unit, At(x * 7.5f, y * 7.5f), At(x * 10.5f, y * 10.5f));
                    Stroke(p, ink, 1.6f * unit, At(x * 6.8f, y * 10.5f), At(x * 10.5f, y * 10.5f), At(x * 10.5f, y * 6.8f));
                }
            Fill(p, Color.white, At(-half, -half - 2), At(half, -half - 2), At(half, half), At(-half, half));
            Stroke(p, ink, 1.4f * unit, At(-half, -half - 2), At(half, -half - 2), At(half, half), At(-half, half), At(-half, -half - 2));
            Stroke(p, redLine, 1.2f * unit, At(-half, -half + 1.4f), At(half, -half + 1.4f));
            var size = half / 8f;
            Fill(p, Palette.Of(Side.X), At(-3 * size, -3.6f * size), At(4.5f * size, -.8f * size), At(-3 * size, 2 * size));
            Stroke(p, ink, 1.5f * unit, At(-3 * size, -3.8f * size), At(-3 * size, 6 * size));
        });

        public static Drawing Of(Icon icon, string style) => new Drawing(style, (p, r) =>
        {
            var unit = Mathf.Min(r.width, r.height) / 24;
            Vector2 At(float x, float y) => r.center + new Vector2(x - 12, y - 12) * unit;
            void Pen(params Vector2[] points) => Stroke(p, ink, 1.9f * unit, points);

            switch (icon)
            {
                case Icon.Pencil:
                    Fill(p, Palette.Gold, At(6.5f, 14), At(15.5f, 4), At(20, 8), At(11, 18));
                    Pen(At(6.5f, 14), At(15.5f, 4), At(20, 8), At(11, 18), At(4.5f, 20.5f), At(6.5f, 14), At(11, 18));
                    break;
                case Icon.Undo:
                    Pen(At(8.5f, 4), At(4, 8.5f), At(8.5f, 13));
                    Pen(At(4, 8.5f), At(14.5f, 8.5f), At(18.5f, 10.5f), At(20, 14), At(18.5f, 17.5f), At(14.5f, 19.5f), At(8, 19.5f));
                    break;
                case Icon.Everything:
                    foreach (var (x, y) in new[] { (3, 4), (14, 3), (4, 14), (14, 14) }) Pen(At(x, y), At(x + 7, y), At(x + 7, y + 7), At(x, y + 7), At(x, y));
                    break;
                case Icon.Look:
                    Pen(At(12, 2.5f), At(20.5f, 7), At(20.5f, 16.5f), At(12, 21.5f), At(3.5f, 16.5f), At(3.5f, 7), At(12, 2.5f));
                    Pen(At(3.5f, 7), At(12, 11.8f), At(20.5f, 7));
                    Pen(At(12, 11.8f), At(12, 21.5f));
                    break;
                case Icon.Lamp:
                    Dot(p, Palette.Gold, At(12, 9.5f), 6 * unit);
                    Circle(p, ink, 1.9f * unit, At(12, 9.5f), 6.2f * unit, 60, 480 - 60);
                    Pen(At(9, 15.5f), At(9.5f, 19), At(14.5f, 19), At(15, 15.5f));
                    Pen(At(10.5f, 22), At(13.5f, 22));
                    break;
                case Icon.Row:
                    foreach (var i in new[] { 0, 1, 2 }) Dot(p, Palette.Of(Side.X), At(4 + 5.2f * i, 19 - 5 * i), 2.3f * unit);
                    foreach (var (x, y) in new[] { (-1, -1), (1, 1) })
                        Stroke(p, Palette.Of(Side.X), 1.7f * unit, At(19.4f + 3.2f * x, 4.4f + .4f * y), At(19.4f + 3.2f * x, 4.4f + 3.2f * y), At(19.4f + .4f * x, 4.4f + 3.2f * y));
                    break;
                case Icon.Book:
                    Pen(At(12, 6), At(8.5f, 4), At(3, 4), At(3, 18.5f), At(8.5f, 18.5f), At(12, 20.5f), At(15.5f, 18.5f), At(21, 18.5f), At(21, 4), At(15.5f, 4), At(12, 6), At(12, 20.5f));
                    break;
                case Icon.Sheet:
                    Pen(At(5, 3), At(14.5f, 3), At(19, 7.5f), At(19, 21), At(5, 21), At(5, 3));
                    Pen(At(12, 9), At(12, 17));
                    Pen(At(8, 13), At(16, 13));
                    break;
                case Icon.Sound:
                    Pen(At(3, 9.5f), At(7, 9.5f), At(12, 5), At(12, 19), At(7, 14.5f), At(3, 14.5f), At(3, 9.5f));
                    Pen(At(15, 9), At(16.5f, 12), At(15, 15));
                    Pen(At(18, 6.5f), At(20.5f, 12), At(18, 17.5f));
                    break;
            }
        });
    }
}
