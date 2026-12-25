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

        static readonly Color yellow = new Color32(255, 224, 84, 255), pink = new Color32(255, 150, 150, 255), sky = new Color32(150, 204, 255, 255);
        static readonly Color sepia = new Color32(204, 170, 122, 255), brown = new Color32(150, 112, 70, 255), tape = new Color32(240, 222, 160, 255);

        /// <summary>A thing from the pencil case, as a little sketch: what the player buys in the shop of a run.</summary>
        public static Drawing Of(Item item, string style) => new Drawing(style, (p, r) =>
        {
            var unit = Mathf.Min(r.width, r.height) / 24;
            Vector2 At(float x, float y) => r.center + new Vector2(x - 12, y - 12) * unit;
            void Pen(params Vector2[] points) => Stroke(p, ink, 1.7f * unit, points);
            void Thin(params Vector2[] points) => Stroke(p, ink, 1.1f * unit, points);
            void Shape(Color color, params Vector2[] points)
            {
                Fill(p, color, points);
                Pen(points.Append(points[0]).ToArray());
            }
            void Round(Color color, Vector2 at, float radius)
            {
                Dot(p, color, at, radius * unit);
                Circle(p, ink, 1.7f * unit, at, radius * unit);
            }
            Color red = Palette.Of(Side.X), blue = Palette.Of(Side.O), gold = Palette.Gold;

            switch (item)
            {
                case Item.Battery:
                    Shape(paper, At(8, 6), At(16, 6), At(16, 21), At(8, 21));
                    Fill(p, gold, At(8, 12.5f), At(16, 12.5f), At(16, 21), At(8, 21));
                    Pen(At(8, 6), At(16, 6), At(16, 21), At(8, 21), At(8, 6));
                    Pen(At(8, 12.5f), At(16, 12.5f));
                    Pen(At(10.5f, 6), At(10.5f, 3.5f), At(13.5f, 3.5f), At(13.5f, 6));
                    Thin(At(10.2f, 9.3f), At(13.8f, 9.3f));
                    Thin(At(12, 7.5f), At(12, 11.1f));
                    break;
                case Item.Tape:
                    Fill(p, tape, At(11, 5), At(21.5f, 5), At(21.5f, 9.5f), At(15, 9.5f));
                    Pen(At(11, 5), At(21.5f, 5), At(21.5f, 9.5f), At(18, 9.5f));
                    Round(tape, At(11, 13), 8);
                    Round(paper, At(11, 13), 3);
                    break;
                case Item.Compass:
                    Circle(p, blue, 1.5f * unit, At(12, 8), 13 * unit, 62, 118);
                    Pen(At(12, 5), At(6.5f, 19.5f));
                    Pen(At(12, 5), At(17.5f, 19.5f));
                    Pen(At(9.4f, 12), At(14.6f, 12));
                    Fill(p, gold, At(16.2f, 16), At(18.7f, 16.6f), At(17.5f, 19.8f));
                    Round(ink, At(12, 4.6f), 1.5f);
                    break;
                case Item.OldPhoto:
                    Shape(paper, At(3.5f, 4.5f), At(20.5f, 4.5f), At(20.5f, 20.5f), At(3.5f, 20.5f));
                    Fill(p, sepia, At(5.7f, 6.7f), At(18.3f, 6.7f), At(18.3f, 16.3f), At(5.7f, 16.3f));
                    Fill(p, brown, At(5.7f, 16.3f), At(10.3f, 10.5f), At(13, 13.8f), At(15, 11.8f), At(18.3f, 16.3f));
                    Dot(p, paper, At(15.3f, 9.2f), 1.5f * unit);
                    break;
                case Item.Highlighter:
                    Stroke(p, yellow, 4.2f * unit, At(3.5f, 20.5f), At(14, 20.5f));
                    Shape(yellow, At(8, 13.5f), At(16, 5.5f), At(19.5f, 9), At(11.5f, 17));
                    Shape(ink, At(8, 13.5f), At(5.3f, 18.2f), At(11.5f, 17));
                    Pen(At(14.4f, 7.1f), At(17.9f, 10.6f));
                    break;
                case Item.TimeCard:
                    Shape(paper, At(5, 3), At(16, 3), At(19, 6), At(19, 21), At(5, 21));
                    Round(sky, At(12, 10.5f), 4.4f);
                    Thin(At(12, 10.5f), At(12, 7.8f));
                    Thin(At(12, 10.5f), At(14.2f, 11.6f));
                    Thin(At(8, 17.2f), At(16, 17.2f));
                    Thin(At(8, 19), At(13, 19));
                    break;
                case Item.RedPen:
                    Shape(red, At(6.5f, 14), At(15.5f, 4), At(20, 8), At(11, 18));
                    Shape(paper, At(6.5f, 14), At(11, 18), At(4.5f, 20.5f));
                    Stroke(p, red, 1.9f * unit, At(13.5f, 19.5f), At(15.8f, 21.8f), At(20.5f, 15.5f));
                    break;
                case Item.Stopwatch:
                    Pen(At(12, 7), At(12, 4));
                    Pen(At(10, 3.8f), At(14, 3.8f));
                    Pen(At(17.3f, 8.9f), At(18.9f, 7.3f));
                    Round(paper, At(12, 14), 7);
                    Fill(p, gold, At(12, 14), At(12, 8.4f), At(15.2f, 9.4f), At(17, 11.6f));
                    Thin(At(12, 14), At(12, 8.4f));
                    Thin(At(12, 14), At(17, 11.6f));
                    Dot(p, ink, At(12, 14), 1.1f * unit);
                    break;
                case Item.CleanSheet:
                    Shape(paper, At(5, 3), At(14.5f, 3), At(19, 7.5f), At(19, 21), At(5, 21));
                    Pen(At(14.5f, 3), At(14.5f, 7.5f), At(19, 7.5f));
                    Stroke(p, gold, 1.8f * unit, At(11.5f, 10), At(11.5f, 17));
                    Stroke(p, gold, 1.8f * unit, At(8, 13.5f), At(15, 13.5f));
                    Stroke(p, gold, 1.3f * unit, At(9.2f, 11.2f), At(13.8f, 15.8f));
                    Stroke(p, gold, 1.3f * unit, At(13.8f, 11.2f), At(9.2f, 15.8f));
                    break;
                case Item.PiggyBank:
                    Round(gold, At(12, 4), 2.2f);
                    Pen(At(8, 18.5f), At(8, 21.5f));
                    Pen(At(14.5f, 18.5f), At(14.5f, 21.5f));
                    Shape(pink, At(6.5f, 9.8f), At(8, 6.2f), At(10.5f, 8.6f));
                    Round(pink, At(11.3f, 13.8f), 6.4f);
                    Round(pink, At(18.6f, 13.6f), 2.3f);
                    Pen(At(9.6f, 8.6f), At(13.4f, 8.6f));
                    Dot(p, ink, At(14.6f, 11.8f), .9f * unit);
                    Thin(At(5, 13.5f), At(3.2f, 12.4f), At(3.6f, 14.8f));
                    break;
                case Item.Sticker:
                    Shape(gold, Enumerable.Range(0, 10).Select(i =>
                    {
                        var angle = (-90 + 36 * i) * Mathf.Deg2Rad;
                        var reach = i % 2 == 0 ? 9.5f : 4.2f;
                        return At(12 + reach * Mathf.Cos(angle), 12.6f + reach * Mathf.Sin(angle));
                    }).ToArray());
                    break;
                case Item.Eraser:
                    Shape(pink, At(3.9f, 14.9f), At(9.4f, 9.4f), At(14.6f, 14.6f), At(9.1f, 20.1f));
                    Shape(blue, At(9.4f, 9.4f), At(14.9f, 3.9f), At(20.1f, 9.1f), At(14.6f, 14.6f));
                    Dot(p, ink, At(4.5f, 21), .7f * unit);
                    Dot(p, ink, At(6.8f, 22.2f), .7f * unit);
                    break;
                case Item.Magnifier:
                    Stroke(p, ink, 3.2f * unit, At(14.8f, 14.8f), At(20.5f, 20.5f));
                    Round(sky, At(10, 10), 6.3f);
                    Stroke(p, paper, 1.5f * unit, At(6.8f, 9), At(8.6f, 6.9f));
                    break;
                case Item.Hourglass:
                    Fill(p, paper, At(7.5f, 3.5f), At(16.5f, 3.5f), At(16.5f, 6.5f), At(12, 12), At(16.5f, 17.5f), At(16.5f, 20.5f), At(7.5f, 20.5f), At(7.5f, 17.5f), At(12, 12), At(7.5f, 6.5f));
                    Fill(p, gold, At(9.6f, 8), At(14.4f, 8), At(12, 11));
                    Fill(p, gold, At(8.4f, 20), At(15.6f, 20), At(12, 15.6f));
                    Pen(At(7.5f, 3.5f), At(7.5f, 6.5f), At(12, 12), At(7.5f, 17.5f), At(7.5f, 20.5f));
                    Pen(At(16.5f, 3.5f), At(16.5f, 6.5f), At(12, 12), At(16.5f, 17.5f), At(16.5f, 20.5f));
                    Pen(At(5.5f, 3.2f), At(18.5f, 3.2f));
                    Pen(At(5.5f, 20.8f), At(18.5f, 20.8f));
                    break;
                case Item.BigSheet:
                    Fill(p, paper, At(3.5f, 3.5f), At(20.5f, 3.5f), At(20.5f, 20.5f), At(3.5f, 20.5f));
                    for (var line = 1; line < 6; line++)
                    {
                        var at = 3.5f + line * 17f / 6;
                        Stroke(p, Palette.Grid, 1.1f * unit, At(at, 3.5f), At(at, 20.5f));
                        Stroke(p, Palette.Grid, 1.1f * unit, At(3.5f, at), At(20.5f, at));
                    }
                    Pen(At(3.5f, 3.5f), At(20.5f, 3.5f), At(20.5f, 20.5f), At(3.5f, 20.5f), At(3.5f, 3.5f));
                    break;
                case Item.ThirdNotebook:
                    Shape(yellow, At(9.5f, 3), At(21, 3), At(21, 12.5f), At(9.5f, 12.5f));
                    Shape(pink, At(6.2f, 7), At(17.7f, 7), At(17.7f, 16.5f), At(6.2f, 16.5f));
                    Shape(sky, At(3, 11), At(14.5f, 11), At(14.5f, 20.5f), At(3, 20.5f));
                    Thin(At(5.2f, 11), At(5.2f, 20.5f));
                    break;
            }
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
