using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    static class Palette
    {
        public static readonly Color32 Background = new Color32(230, 225, 212, 255);
        public static readonly Color32 Paper = new Color32(253, 251, 245, 255);
        public static readonly Color32 DimPaper = new Color32(246, 242, 232, 255);
        public static readonly Color32 Grid = new Color32(208, 200, 184, 255);
        public static readonly Color32 Arrow = new Color32(188, 180, 164, 255);
        public static readonly Color32 Gold = new Color32(240, 176, 40, 255);
        public static readonly Color32 Grey = new Color32(90, 84, 76, 255);
        static readonly Color32 x = new Color32(196, 62, 44, 255);
        static readonly Color32 o = new Color32(32, 92, 170, 255);

        public static Color32 Of(Side side) => side == Side.X ? x : o;
        public static Color32 Fade(this Color32 color, float alpha) => new Color32(color.r, color.g, color.b, (byte)(255 * alpha));
        public static Color32 Over(this Color32 color, Color32 below, float alpha) => Color32.Lerp(below, color, alpha);
    }

    static class Vectors
    {
        public static Vector2 ToUnity(this System.Numerics.Vector2 v) => new Vector2(v.X, v.Y);
        public static System.Numerics.Vector2 ToTable(this Vector2 v) => new System.Numerics.Vector2(v.x, v.y);
    }

    /// <summary>Draws a game: boards, stones, arrows, lines and names.</summary>
    public sealed class TableView : MonoBehaviour
    {
        const float NumbersFrom = 60, TurnsFrom = 40;

        /// <summary>From here on the space between two columns is wide enough for the name of a rotation.</summary>
        const float TurnsOnArrowsFrom = 112;

        /// <summary>Between a board and the text above or below it, so that the text clears the coloured frame.</summary>
        const float TextGap = .9f;

        /// <summary>A piece of text that keeps its place on the table.</summary>
        sealed class Pin
        {
            public Vector2 At;
            public VisualElement Element = null!;

            /// <summary>Only visible while a 7x7 board is this wide on the panel.</summary>
            public float From, To = float.MaxValue;
        }

        CameraRig rig = null!;
        VisualElement names = null!;
        Mesh ground = null!, pointer = null!;
        readonly List<Pin> pins = new List<Pin>();
        Label tipText = null!;
        Pin tip = null!;
        int placedVersion = -1;

        GameState shown = null!, before = null!;

        public Table Table { get; private set; } = null!;

        public void Init(CameraRig rig, VisualElement names)
        {
            this.rig = rig;
            this.names = names;
            ground = Layer("Ground", 0);
            pointer = Layer("Pointer", 1);
            tip = new Pin { Element = Text("", "tip") };
            tipText = tip.Element.Q<Label>();
            tipText.RegisterCallback<GeometryChangedEvent>(_ => PlaceTip());
        }

        Mesh Layer(string name, int order)
        {
            var mesh = new Mesh();
            var layer = new GameObject(name);
            layer.transform.SetParent(transform);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawer = layer.AddComponent<MeshRenderer>();
            drawer.sharedMaterial = new Material(Resources.Load<Shader>("Flat"));
            drawer.sortingOrder = order;
            return mesh;
        }

        /// <param name="shown">The game to draw.</param>
        /// <param name="before">The game before the previewed move; the same one when nothing is previewed.</param>
        /// <param name="nearWins">Whether to mark the lines that can be finished next turn.</param>
        public void Show(GameState shown, GameState before, bool nearWins)
        {
            this.shown = shown;
            this.before = before;
            Table = new Table(shown);
            var (min, max) = Table.Bounds;
            rig.Limit(min.ToUnity(), max.ToUnity(), Table.BoardSize);

            foreach (var pin in pins) pin.Element.RemoveFromHierarchy();
            pins.Clear();

            var sketch = new Sketch();
            var played = Table.Arrows.ToDictionary(a => (a.Stone.Timeline, a.Stone.Board), a => a.Stone.Cell);
            foreach (var timeline in shown.Timelines)
            {
                var first = Centre(timeline.Id, timeline.FirstNumber);
                var half = Half(timeline.Boards[0]);
                AddPin(first + new Vector2(-half, half + TextGap), Texts.Timeline(timeline.Id), "timeline", 0,
                    timeline.Id == 0 ? Palette.Grey : Palette.Of(timeline.Id > 0 ? Side.X : Side.O));
                foreach (var board in timeline.Boards)
                    DrawBoard(sketch, timeline, board, played.TryGetValue((timeline.Id, board.Number), out var cell) ? cell : (Cell?)null);
            }
            foreach (var arrow in Table.Arrows) DrawArrow(sketch, arrow);

            if (nearWins)
                foreach (var line in NearWins.Of(shown, Side.X).Concat(NearWins.Of(shown, Side.O)))
                {
                    var color = Palette.Of(line.Side);
                    DrawBand(sketch, line.Cells, color.Fade(.28f), color, .8f);
                    foreach (var missing in line.Missing) sketch.Ring(At(missing), .47f, .11f, color);
                }
            if (shown.WinningLine is Line win)
            {
                var cells = win.Cells.Select(c => new Spot(c.Timeline, LatestOf(c.Timeline).Number, c.Cell)).ToList();
                DrawBand(sketch, cells, Palette.Gold, Palette.Gold, 1);
                foreach (var cell in cells)
                    DrawStone(sketch, At(cell), win.Side, LatestOf(cell.Timeline)[cell.Cell]!.Value.Timeline == cell.Timeline, 1);
            }

            sketch.CopyTo(ground);
            Hover(null);
            placedVersion = -1;
        }

        Board LatestOf(int timeline) => shown.Timelines.Single(t => t.Id == timeline).Latest;
        Vector2 Centre(int timeline, int board) => Table.Centre(timeline, board).ToUnity();
        Vector2 At(Spot spot) => Table.At(spot).ToUnity();
        static float Half(Board board) => board.Radius + .5f;

        void DrawArrow(Sketch sketch, Arrow arrow)
        {
            const float Width = .55f;
            var color = arrow.Jumper is Side jumper ? Palette.Of(jumper).Over(Palette.Background, .75f) : Palette.Arrow;
            var points = arrow.Points.Select(p => p.ToUnity()).ToArray();
            var end = points[points.Length - 1];
            points[points.Length - 1] -= new Vector2(.6f, 0);
            for (var i = 1; i < points.Length; i++)
            {
                // Longer by half its width where it bends, so the corners are closed.
                var reach = (points[i] - points[i - 1]).normalized * Width / 2;
                sketch.Line(points[i - 1] - (i > 1 ? reach : Vector2.zero), points[i] + (i + 1 < points.Length ? reach : Vector2.zero), Width, color);
            }
            sketch.Triangle(end + new Vector2(-1, .75f), end + new Vector2(-1, -.75f), end + new Vector2(.15f, 0), color);

            if (arrow.Turn == Card.None) return;

            // Next to the head of the arrow. When that is too narrow, between two rows, where there are no boards either.
            // A jump up arrives from below, so its text goes above.
            var isUp = arrow.Jumper == Side.X;
            var above = arrow.Jumper == Side.O ? -1 : 1;
            var gap = Centre(arrow.ToTimeline, arrow.FromBoard + 1) - new Vector2(Table.BoardSize / 2 + 2, -1.6f * above);
            AddPin(gap, Texts.Of(arrow.Turn), "turn", TurnsOnArrowsFrom);
            var corner = Centre(arrow.ToTimeline, arrow.FromBoard + 1) + new Vector2(-1, isUp ? 1 : -1) * (Table.BoardSize / 2 + TextGap);
            var pin = AddPin(corner, Texts.Of(arrow.Turn), isUp ? "turn-above" : "turn-below", TurnsFrom);
            pin.To = TurnsOnArrowsFrom;
        }

        void DrawBoard(Sketch sketch, Timeline timeline, Board board, Cell? played)
        {
            var centre = Centre(timeline.Id, board.Number);
            var half = Half(board);
            var isLatest = board == timeline.Latest;
            var isNew = shown != before && isLatest && shown.History.Count > 0
                && Table.Arrows[Table.Arrows.Count - 1].Stone is Spot last && last.Timeline == timeline.Id && last.Board == board.Number;
            var isDue = shown.ToMove != null && isLatest && shown.PlayableTimelines.Contains(timeline.Id);
            var isBright = isDue || isNew || (isLatest && shown.WinningLine is Line win && win.Cells.Any(c => c.Timeline == timeline.Id));
            var strength = isBright ? 1f : .6f;
            var paper = isBright ? Palette.Paper : Palette.DimPaper;

            if (isNew) sketch.Square(centre, 2 * half + 1.6f, Palette.Gold);
            if (isDue) sketch.Square(centre, 2 * half + .9f, Palette.Of(shown.ToMove!.Value));
            sketch.Square(centre, 2 * half, paper);
            if (played is Cell cell) sketch.Square(At(new Spot(timeline.Id, board.Number, cell)), 1, Palette.Grid.Over(paper, .7f));

            var grid = Palette.Grid.Over(paper, strength);
            for (var i = -half; i <= half; i++)
            {
                sketch.Line(centre + new Vector2(i, -half), centre + new Vector2(i, half), .05f, grid);
                sketch.Line(centre + new Vector2(-half, i), centre + new Vector2(half, i), .05f, grid);
            }
            foreach (var stone in board.Stones)
                DrawStone(sketch, At(new Spot(timeline.Id, board.Number, stone.Key)), stone.Value.Side, stone.Value.Timeline == timeline.Id, strength);

            AddPin(centre - new Vector2(0, half + TextGap), board.Number.ToString(), "number", NumbersFrom);
        }

        /// <summary>Stones that were played on their timeline are thick. Inherited ones are thin and paler.</summary>
        static void DrawStone(Sketch sketch, Vector2 at, Side side, bool isPlayedHere, float strength)
        {
            var color = Palette.Of(side).Fade(isPlayedHere ? strength : strength * .8f);
            var width = isPlayedHere ? .24f : .09f;
            if (side == Side.O)
            {
                sketch.Ring(at, .38f, width * .85f, color);
                return;
            }
            sketch.Line(at + new Vector2(-.3f, -.3f), at + new Vector2(.3f, .3f), width, color);
            sketch.Line(at + new Vector2(-.3f, .3f), at + new Vector2(.3f, -.3f), width, color);
        }

        /// <summary>A strip over the cells, and a thin line from one board to the other when there are two.</summary>
        void DrawBand(Sketch sketch, IReadOnlyList<Spot> cells, Color32 color, Color32 link, float width)
        {
            var parts = cells.GroupBy(c => c.Timeline).Select(g => (From: At(g.First()), To: At(g.Last()))).ToList();
            foreach (var (from, to) in parts)
            {
                var reach = (to - from).normalized * .45f;
                sketch.Line(from - reach, to + reach, width, color);
            }
            if (parts.Count == 2) sketch.Line(parts[0].To, parts[1].From, .16f, link);
        }

        /// <summary>Shows what a click here would do, or why the row through this stone does not count. Null clears it.</summary>
        public void Hover(Spot? spot)
        {
            var sketch = new Sketch();
            var text = "";
            if (spot is Spot s)
            {
                if (Texts.Price(before, s.Timeline, s.Board) is string price)
                {
                    text = price;
                    PlaceTip(Centre(s.Timeline, s.Board) + new Vector2(0, Table.BoardSize / 2 + TextGap));
                }
                if (before.ToMove is Side side && before.TryApply(new Move(s.Timeline, s.Board, s.Cell)).Error == MoveError.None)
                    DrawStone(sketch, At(s), side, true, .4f);
                else if (NotALine.At(shown, s) is NotALine line)
                {
                    text = Texts.Of(line);
                    DrawBand(sketch, line.Cells, Palette.Grey.Fade(.35f), Palette.Grey, .8f);
                    PlaceTip(At(s) + new Vector2(0, .7f));
                }
            }
            sketch.CopyTo(pointer);
            tipText.text = text;
            tip.Element.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void PlaceTip(Vector2 at)
        {
            tip.At = at;
            PlaceTip();
        }

        /// <summary>Over its point, but never past the edge of the panel.</summary>
        void PlaceTip()
        {
            var at = rig.ToPanel(tip.At);
            var half = tipText.layout.width / 2 + 6;
            if (half > 0) at.x = Mathf.Clamp(at.x, half, Mathf.Max(half, rig.PanelSize.x - half));
            tip.Element.style.translate = new Translate(at.x, Mathf.Max(at.y, tipText.layout.height + 6));
        }

        /// <summary>The text sits in an element without a size that is moved to the point. The style says on which side of it.</summary>
        VisualElement Text(string text, string style)
        {
            var holder = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            holder.AddToClassList("pin");
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            holder.Add(label);
            names.Add(holder);
            return holder;
        }

        Pin AddPin(Vector2 at, string text, string style, float from, Color? color = null)
        {
            var pin = new Pin { At = at, Element = Text(text, style), From = from };
            if (color is Color c) pin.Element.Q<Label>().style.color = c;
            pins.Add(pin);
            return pin;
        }

        void Place(Pin pin)
        {
            var at = rig.ToPanel(pin.At);
            pin.Element.style.translate = new Translate(at.x, at.y);
        }

        void LateUpdate()
        {
            if (placedVersion == rig.Version || Table == null || float.IsNaN(rig.PanelSize.x)) return;
            placedVersion = rig.Version;
            var width = 7 * rig.CellWidth;

            // The names of the timelines are always there, so they shrink with the space between two rows.
            names.style.fontSize = Mathf.Clamp(2 * rig.CellWidth, 10, 18);
            foreach (var pin in pins)
            {
                pin.Element.style.display = width >= pin.From && width < pin.To ? DisplayStyle.Flex : DisplayStyle.None;
                Place(pin);
            }
            PlaceTip();
        }
    }
}
