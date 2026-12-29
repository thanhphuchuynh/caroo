using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Between the present and the past: rings of chalk that fly by, and the numbers of the boards, counted back.</summary>
    sealed class Tunnel
    {
        const int Rings = 22, Points = 40;

        /// <summary>The part of the flight that it covers. Before and after it the stone is seen over the boards.</summary>
        const float From = .22f, To = .84f, Fade = .1f;

        readonly VisualElement cover;
        readonly Label number;
        readonly int left, reached;
        float way;

        /// <param name="left">The board that the stone leaves.</param>
        /// <param name="reached">The board in the past that it goes to.</param>
        public Tunnel(VisualElement stage, int left, int reached)
        {
            (this.left, this.reached) = (left, reached);
            cover = new VisualElement { name = "tunnel", pickingMode = PickingMode.Ignore };
            cover.StretchToParentSize();
            cover.style.alignItems = Align.Center;
            cover.style.justifyContent = Justify.Center;
            cover.style.opacity = 0;
            Drawings.DrawOn(cover, Draw);
            number = new Label { pickingMode = PickingMode.Ignore };
            number.AddToClassList("passed");
            cover.Add(number);
            stage.Add(cover);
        }

        /// <param name="part">Of the flight of the stone, from 0 to 1.</param>
        public void Show(float part)
        {
            cover.style.opacity = Mathf.Min(Mathf.SmoothStep(0, 1, (part - From) / Fade), Mathf.SmoothStep(0, 1, (To - part) / Fade));
            way = Mathf.InverseLerp(From, To, part);
            // The last number stays for a moment.
            number.text = Mathf.RoundToInt(Mathf.Lerp(left, reached, Mathf.SmoothStep(0, 1, way * 1.25f))).ToString();
            cover.MarkDirtyRepaint();
        }

        public void End() => cover.RemoveFromHierarchy();

        void Draw(Painter2D p, Rect r)
        {
            p.fillColor = (Color)Palette.OldPaper;
            p.BeginPath();
            p.MoveTo(r.min);
            foreach (var corner in new[] { new Vector2(r.xMax, 0), r.max, new Vector2(0, r.yMax) }) p.LineTo(corner);
            p.ClosePath();
            p.Fill();

            var reach = .62f * r.size.magnitude;
            Color ink = Palette.Ink, yellow = Palette.Gold, pink = Palette.Of(Rules.Side.X);
            for (var i = 0; i < Rings; i++)
            {
                // Rings that come closer, as when somebody falls into it.
                var near = Mathf.Repeat((float)i / Rings + 1.7f * way, 1);
                var radius = near * near * reach + 6;
                var color = i % 8 == 0 ? pink : i % 4 == 0 ? yellow : ink;
                color.a = .85f * Mathf.Clamp01(near * 4) * Mathf.Clamp01((1 - near) * 5);
                p.strokeColor = color;
                p.lineWidth = 1.5f + 6 * near;
                p.BeginPath();
                for (var k = 0; k <= Points; k++)
                {
                    var angle = k * 2 * Mathf.PI / Points;
                    var wobble = 1 + .02f * Mathf.Sin(3 * angle + i * 1.7f) + .015f * Mathf.Sin(7 * angle + i);
                    var at = r.center + new Vector2(Mathf.Cos(angle), .86f * Mathf.Sin(angle)) * (radius * wobble);
                    if (k == 0) p.MoveTo(at);
                    else p.LineTo(at);
                }
                p.Stroke();
            }
            p.strokeColor = new Color(ink.r, ink.g, ink.b, .45f);
            p.lineWidth = 2;
            foreach (var angle in Enumerable.Range(0, 12).Select(i => i * Mathf.PI / 6 - 1.2f * way))
            {
                Vector2 At(float turn, float far) => r.center + new Vector2(Mathf.Cos(angle + turn), .86f * Mathf.Sin(angle + turn)) * far;
                p.BeginPath();
                p.MoveTo(At(0, 70));
                p.QuadraticCurveTo(At(.35f, .4f * reach), At(.5f, 1.2f * reach));
                p.Stroke();
            }
        }
    }
}
