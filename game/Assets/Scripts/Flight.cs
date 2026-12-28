using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>A stone that flies back in time over the boards, with a trail behind it.</summary>
    sealed class Flight
    {
        const int Trail = 9;
        const float Size = 60;

        /// <summary>Higher than this it would leave the window, or go behind the labels of the players.</summary>
        const float HighestCells = 5;

        readonly Spot start, end;
        readonly List<Drawing> stones;

        /// <param name="stage">What it is drawn on. It covers the whole panel.</param>
        public Flight(VisualElement stage, Side side, Spot start, Spot end)
        {
            (this.start, this.end) = (start, end);
            stones = Enumerable.Range(0, Trail).Select(i =>
            {
                var stone = Drawings.Glyph(side, "glyph");
                stone.pickingMode = PickingMode.Ignore;
                stone.style.position = Position.Absolute;
                stone.style.width = stone.style.height = Size;
                stone.style.translate = new Translate(-Size / 2, -Size / 2);
                stone.style.opacity = i == 0 ? 1 : .42f * (1 - (float)i / Trail);
                stone.style.visibility = Visibility.Hidden;
                stage.Insert(0, stone);
                return stone;
            }).ToList();
        }

        /// <param name="part">0 when it leaves, 1 when it is there. Outside of that nothing is seen.</param>
        public void Show(TableView view, CameraRig rig, float part)
        {
            var (a, b) = (rig.ToPanel(view.InSpace(start)), rig.ToPanel(view.InSpace(end)));
            for (var i = 0; i < stones.Count; i++)
            {
                // Each stone of the trail is where the first one was a moment ago.
                var its = part - .03f * i;
                stones[i].style.visibility = its >= 0 && its < 1 ? Visibility.Visible : Visibility.Hidden;
                var way = Mathf.SmoothStep(0, 1, its);
                var high = 4 * way * (1 - way);
                var at = Vector2.Lerp(a, b, way) + Vector2.down * (high * Mathf.Min(.32f * (a - b).magnitude, HighestCells * rig.CellWidth));
                (stones[i].style.left, stones[i].style.top) = (at.x, at.y);
                stones[i].style.scale = new Scale(Vector2.one * (rig.CellWidth / Size * (1 + 2.2f * high) * (1 - .05f * i)));
            }
        }

        public void End()
        {
            foreach (var stone in stones) stone.RemoveFromHierarchy();
        }
    }
}
