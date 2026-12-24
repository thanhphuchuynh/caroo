using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Squared school paper on a dark desk, a red pen for X and a blue one for O.</summary>
    static class Palette
    {
        public static readonly Color32 Desk = new Color32(50, 58, 76, 255);
        public static readonly Color32 DeskLight = new Color32(55, 64, 83, 255);
        public static readonly Color32 Shadow = new Color32(14, 18, 28, 120);
        public static readonly Color32 Paper = new Color32(253, 251, 244, 255);
        public static readonly Color32 OldPaper = new Color32(226, 222, 209, 255);
        public static readonly Color32 Grid = new Color32(172, 194, 226, 255);
        public static readonly Color32 Played = new Color32(250, 226, 150, 255);
        public static readonly Color32 Gold = new Color32(246, 184, 44, 255);
        public static readonly Color32 Grey = new Color32(74, 80, 96, 255);
        public static readonly Color32 AxisX = new Color32(255, 158, 66, 255), AxisY = new Color32(112, 222, 128, 255), AxisZ = new Color32(204, 150, 255, 255);
        static readonly Color32 ribbon = new Color32(120, 132, 160, 255);
        static readonly Color32 x = new Color32(212, 54, 42, 255), o = new Color32(26, 92, 196, 255);
        static readonly Color32 xOnDesk = new Color32(255, 140, 122, 255), oOnDesk = new Color32(132, 184, 255, 255);

        public static Color32 Of(Side side) => side == Side.X ? x : o;

        /// <summary>For text on the desk.</summary>
        public static Color32 Light(Side side) => side == Side.X ? xOnDesk : oOnDesk;

        /// <summary>The band behind a timeline has the colour of the side that made it.</summary>
        public static Color32 Ribbon(int timeline) => timeline == 0 ? ribbon : Of(timeline > 0 ? Side.X : Side.O).Over(ribbon, .55f);

        public static Color32 Fade(this Color32 color, float alpha) => new Color32(color.r, color.g, color.b, (byte)(color.a * alpha));
        public static Color32 Over(this Color32 color, Color32 below, float alpha) => Color32.Lerp(below, color, alpha);
    }

    static class Vectors
    {
        public static Vector2 ToUnity(this System.Numerics.Vector2 v) => new Vector2(v.X, v.Y);
        public static System.Numerics.Vector2 ToTable(this Vector2 v) => new System.Numerics.Vector2(v.x, v.y);
    }

    /// <summary>Draws a game: boards, stones, timelines, lines and names, and how the last move came about.</summary>
    public sealed class TableView : MonoBehaviour
    {
        const float NumbersFrom = 60, TurnsFrom = 40;

        /// <summary>From here on the space between two columns is wide enough for the name of a rotation.</summary>
        const float TurnsOnArrowsFrom = 112;

        /// <summary>Between a board and the text above or below it, so that the text clears the coloured frame.</summary>
        const float TextGap = 1.1f;

        /// <summary>The same for the name of a timeline, which also clears the x axis.</summary>
        const float NameGap = 1.6f;

        const float RibbonWidth = 2.2f, JumpWidth = .8f;
        const float RibbonHeight = .35f;

        /// <summary>Further than anybody can zoom out.</summary>
        const float DeskReach = 9000;


        /// <summary>A piece of text that keeps its place on a board or on the desk.</summary>
        sealed class Pin
        {
            /// <summary>The middle of the board, or null on the desk.</summary>
            public Vector2? Board;

            public Vector2 At;
            public VisualElement Element = null!;

            /// <summary>On the desk: how much further away it is when the boards stand up in front of it.</summary>
            public float Behind;

            /// <summary>Only visible while a 7x7 board is this wide on the panel.</summary>
            public float From, To = float.MaxValue;

            /// <summary>True for the look where the boards stand across the time, false for the others, null for all.</summary>
            public bool? Across;
        }

        CameraRig rig = null!;
        VisualElement names = null!;

        // Drawn in this order. Only the small ones are drawn again in every frame.
        Mesh desk = null!, present = null!, ribbons = null!, newRibbon = null!, shadows = null!, newShadow = null!;

        // On these, what is closer to the viewer hides the rest.
        Mesh boards = null!, frames = null!, newBoard = null!, marks = null!, pointer = null!;
        GameObject[] restingLayers = null!;
        Material deskMaterial = null!;
        readonly List<Pin> pins = new List<Pin>();
        Label tipText = null!;
        Pin tip = null!;
        int placedVersion = -1;

        GameState shown = null!, before = null!;
        MoveMotion? motion;
        float clock;
        float presentFrom;

        public Table Table { get; private set; } = null!;

        public void Init(CameraRig rig, VisualElement names)
        {
            this.rig = rig;
            this.names = names;
            desk = Layer("Desk", material => deskMaterial = material);
            present = Layer("Present");
            ribbons = Layer("Ribbons");
            newRibbon = Layer("New ribbon");
            shadows = Layer("Shadows", Cast);
            newShadow = Layer("New shadow", Cast);
            boards = Layer("Boards", Solid);
            frames = Layer("Frames", Solid);
            newBoard = Layer("New board", Solid);

            // Where another board is in front, lines shine through a little.
            pointer = new Mesh();
            marks = new Mesh();
            restingLayers = new[] { Layer("Marks", marks, Solid), Layer("Hidden marks", marks, Behind), Layer("Pointer", pointer, Solid) };
            tip = new Pin { Element = Text("", "tip") };
            tipText = tip.Element.Q<Label>();
            tipText.RegisterCallback<GeometryChangedEvent>(_ => PlaceTip());
        }

        Mesh Layer(string name, Action<Material>? kind = null)
        {
            var mesh = new Mesh();
            Layer(name, mesh, kind);
            return mesh;
        }

        GameObject Layer(string name, Mesh mesh, Action<Material>? kind)
        {
            var layer = new GameObject(name);
            layer.transform.SetParent(transform);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawer = layer.AddComponent<MeshRenderer>();
            drawer.sharedMaterial = new Material(Resources.Load<Shader>("Table"));
            drawer.sortingOrder = transform.childCount;
            kind?.Invoke(drawer.sharedMaterial);
            return layer;
        }

        static void Solid(Material material)
        {
            material.SetFloat("_ZWrite", 1);
            material.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
        }

        static void Behind(Material material)
        {
            material.SetFloat("_ZTest", (float)CompareFunction.Greater);
            material.SetFloat("_Alpha", .3f);

            // So that the stones of the same board do not count as something in front.
            material.SetFloat("_Nudge", .4f);
        }

        /// <summary>A place on the desk is dark only once, however many shadows fall on it.</summary>
        static void Cast(Material material)
        {
            material.SetFloat("_IsShadow", 1);
            material.SetFloat("_Ref", 1);
            material.SetFloat("_StencilComp", (float)CompareFunction.NotEqual);
            material.SetFloat("_StencilPass", (float)StencilOp.Replace);
        }

        /// <param name="shown">The game to draw.</param>
        /// <param name="before">The game before the previewed move; the same one when nothing is previewed.</param>
        /// <param name="nearWins">Whether to mark the lines that can be finished next turn.</param>
        /// <param name="start">Which part of the last move to show as a movement.</param>
        public void Show(GameState shown, GameState before, bool nearWins, MotionStart start)
        {
            presentFrom = Table == null || this.shown.ToMove == null ? float.NaN : this.shown.PresentNumber!.Value;
            this.shown = shown;
            this.before = before;
            Table = new Table(shown);
            var (min, max) = Table.Bounds;
            rig.Limit(min.ToUnity(), max.ToUnity(), Table.BoardSize);
            motion = shown.History.Count == 0 ? null : new MoveMotion(shown, Table);
            clock = motion == null || start == MotionStart.Skip ? float.MaxValue : start == MotionStart.Card ? motion.CardStart : 0;
            if (start == MotionStart.Skip) presentFrom = float.NaN;

            foreach (var pin in pins) pin.Element.RemoveFromHierarchy();
            pins.Clear();
            DrawDesk();
            DrawRibbons();

            var (sketch, dark) = (new Sketch(), new Sketch());
            var played = Table.Arrows.ToDictionary(a => (a.Stone.Timeline, a.Stone.Board), a => a.Stone.Cell);
            foreach (var timeline in shown.Timelines)
            {
                var half = Half(timeline.Boards[0]);
                AddPin(Centre(timeline.Id, timeline.FirstNumber), new Vector2(-half, half + NameGap), Texts.Timeline(timeline.Id), "timeline", 0,
                    timeline.Id == 0 ? (Color32)Color.white : Palette.Light(timeline.Id > 0 ? Side.X : Side.O));
                foreach (var board in timeline.Boards)
                {
                    var centre = Centre(timeline.Id, board.Number);
                    AddPin(centre, new Vector2(0, -Half(board) - TextGap), board.Number.ToString(), "number", NumbersFrom);
                    if (IsNewest(timeline, board)) continue;
                    sketch.OnBoard(centre);
                    DrawBoard(sketch, Half(board), timeline, board, played.TryGetValue((timeline.Id, board.Number), out var cell) ? cell : (Cell?)null, 1);
                    dark.OnBoard(centre).Card(Vector2.zero, 2 * Half(board) + .4f, .3f, Palette.Shadow);
                }
            }
            sketch.CopyTo(boards);
            dark.CopyTo(shadows);

            foreach (var arrow in Table.Arrows.Where(a => a.Turn != Card.None)) AddTurn(arrow);
            if (shown.ToMove is Side mover)
                AddPin(null, new Vector2(Centre(0, shown.PresentNumber!.Value).x, max.Y + 4.6f), Texts.Present, "present", 0, Palette.Light(mover)).Behind = Table.BoardSize;

            DrawMarks(nearWins);
            Hover(null);
            placedVersion = -1;
            Animate();
        }

        /// <summary>The board that the last move made is drawn on its own, because it moves.</summary>
        bool IsNewest(Timeline timeline, Board board) => motion != null && motion.Stone.Timeline == timeline.Id && motion.Stone.Board == board.Number;

        public bool IsMoving => motion != null && clock < motion.Length;

        /// <summary>Goes straight to the end of the movement, so that nobody has to wait for it.</summary>
        public void Finish()
        {
            if (!IsMoving) return;
            clock = float.MaxValue;
            Animate();
        }

        /// <summary>Stops the movement at a moment, for pictures.</summary>
        public void Freeze(float seconds)
        {
            clock = seconds;
            Animate();
        }

        Board LatestOf(int timeline) => shown.Timelines.Single(t => t.Id == timeline).Latest;
        Vector2 Centre(int timeline, int board) => Table.Centre(timeline, board).ToUnity();
        Vector2 CentreOf(Spot spot) => Centre(spot.Timeline, spot.Board);

        /// <summary>The middle of a cell, seen from the middle of its board.</summary>
        static Vector2 At(Cell cell) => new Vector2(cell.X, -cell.Y);

        public Vector3 InSpace(Spot spot) => rig.OnBoard(CentreOf(spot), At(spot.Cell));

        /// <summary>The corners of a place for a board, with its frame and its names.</summary>
        public IEnumerable<Vector3> CornersOf(int timeline, int board)
        {
            var half = Table.BoardSize / 2 + 1;
            foreach (var corner in new[] { new Vector2(-half, -half), new Vector2(-half, half), new Vector2(half, -half), new Vector2(half, half) })
                yield return rig.OnBoard(Centre(timeline, board), corner);
        }

        /// <summary>The cell that is seen at this point of the panel.</summary>
        public Spot? SpotAt(Vector2 panelPoint)
        {
            Spot? found = null;
            var nearest = float.MinValue;
            foreach (var timeline in shown.Timelines)
                foreach (var board in timeline.Boards)
                {
                    var (at, nearness) = rig.ToBoard(panelPoint, Centre(timeline.Id, board.Number));
                    var cell = new Cell(Mathf.FloorToInt(at.x + .5f), Mathf.FloorToInt(-at.y + .5f));
                    if (nearness <= nearest || !board.Contains(cell)) continue;
                    (found, nearest) = (new Spot(timeline.Id, board.Number, cell), nearness);
                }
            return found;
        }

        static float Half(Board board) => board.Radius + .5f;

        /// <summary>The desk goes on in all directions. It has a square for every place of a board, so moving over it can be seen.</summary>
        void DrawDesk()
        {
            var sketch = new Sketch().OnDesk(0);
            sketch.Square(Vector2.zero, 2 * DeskReach, Palette.Desk);
            sketch.CopyTo(desk);
            deskMaterial.SetVector("_Tile", Centre(1, 1) - Centre(0, 0));
            deskMaterial.SetColor("_Other", Palette.DeskLight);
        }

        /// <summary>One band for each timeline, with an arrow head while it goes on, and a thinner one for each jump.</summary>
        void DrawRibbons()
        {
            var sketch = new Sketch();
            foreach (var isShadow in new[] { true, false })
            {
                foreach (var arrow in Table.Arrows.Where(a => a.Jumper != null && a.Stone.Timeline != motion!.JumpedTo)) DrawJump(sketch, arrow, 1, isShadow);
                foreach (var timeline in shown.Timelines)
                {
                    var isNewest = motion != null && motion.Stone.Timeline == timeline.Id;
                    var last = timeline.Boards.Count - (isNewest ? 2 : 1);
                    if (last >= 0) DrawRibbon(sketch, timeline, Centre(timeline.Id, timeline.FirstNumber), Centre(timeline.Id, timeline.FirstNumber + last), !isNewest, isShadow);
                }
            }
            sketch.CopyTo(ribbons);
        }

        /// <summary>The bands are a little above the desk, so they have a shadow at the lower right.</summary>
        static Vector2 Place(Sketch sketch, bool isShadow)
        {
            sketch.OnDesk(isShadow ? 0 : RibbonHeight);
            return isShadow ? new Vector2(.35f, -.45f) : Vector2.zero;
        }

        void DrawRibbon(Sketch sketch, Timeline timeline, Vector2 from, Vector2 to, bool hasHead, bool isShadow)
        {
            var color = isShadow ? Palette.Shadow : Palette.Ribbon(timeline.Id);
            var offset = Place(sketch, isShadow);
            if (hasHead && timeline.IsOpen)
            {
                to += new Vector2(Half(timeline.Latest) + .9f, 0);
                sketch.Triangle(to + offset + new Vector2(0, RibbonWidth), to + offset + new Vector2(0, -RibbonWidth), to + offset + new Vector2(2, 0), color);
            }
            if (to != from) sketch.Line(from + offset, to + offset, RibbonWidth, color);
        }

        /// <param name="part">How much of the way is drawn, from 0 to 1.</param>
        static void DrawJump(Sketch sketch, Arrow arrow, float part, bool isShadow)
        {
            var color = isShadow ? Palette.Shadow : Palette.Of(arrow.Jumper!.Value).Over(Palette.Ribbon(arrow.Stone.Timeline), .6f);
            var offset = Place(sketch, isShadow);
            var points = arrow.Points.Select(p => p.ToUnity() + offset).ToArray();
            points[points.Length - 1] -= new Vector2(.6f, 0);
            var left = part * Enumerable.Range(1, points.Length - 1).Sum(i => (points[i] - points[i - 1]).magnitude);
            for (var i = 1; i < points.Length && left > 0; i++)
            {
                // Longer by half its width where it bends, so the corners are closed.
                var way = points[i] - points[i - 1];
                var reach = way.normalized * JumpWidth / 2;
                var end = points[i - 1] + Vector2.ClampMagnitude(way, left);
                left -= way.magnitude;
                sketch.Line(points[i - 1] - (i > 1 ? reach : Vector2.zero), end + (i + 1 < points.Length ? reach : Vector2.zero), JumpWidth, color);
            }
            if (part < 1) return;
            var tip = points[points.Length - 1] + new Vector2(.75f, 0);
            sketch.Triangle(tip + new Vector2(-1.2f, .95f), tip + new Vector2(-1.2f, -.95f), tip, color);
        }

        void AddTurn(Arrow arrow)
        {
            // Next to the head of the arrow. When that is too narrow, between two rows, where there are no boards either.
            // A jump up arrives from below, so its text goes above.
            var isUp = arrow.Jumper == Side.X;
            var above = arrow.Jumper == Side.O ? -1 : 1;
            var board = Centre(arrow.ToTimeline, arrow.FromBoard + 1);
            AddPin(board, new Vector2(-Table.BoardSize / 2 - 2, 2.1f * above), Texts.Of(arrow.Turn), "turn", TurnsOnArrowsFrom).Across = false;
            var pin = AddPin(board, new Vector2(-1, isUp ? 1 : -1) * (Table.BoardSize / 2 + TextGap), Texts.Of(arrow.Turn), isUp ? "turn-above" : "turn-below", TurnsFrom);
            (pin.To, pin.Across) = (TurnsOnArrowsFrom, false);

            // There the space between two columns is behind the board, so the text goes below the axes.
            var half = Half(shown.Timelines.Single(t => t.Id == arrow.Stone.Timeline).BoardAt(arrow.Stone.Board)!);
            AddPin(board, new Vector2(-half, -half - 1.9f), Texts.Of(arrow.Turn), "turn-below", TurnsFrom).Across = true;
        }

        /// <summary>True when the latest board of this timeline is only there because of the preview.</summary>
        bool IsPreviewed(Timeline timeline) => shown != before && IsNewest(timeline, timeline.Latest);

        bool IsDue(Timeline timeline) => shown.ToMove != null && shown.PlayableTimelines.Contains(timeline.Id);

        /// <param name="stoneDrawn">How much of the played stone is drawn, from 0 to 1.</param>
        void DrawBoard(Sketch sketch, float half, Timeline timeline, Board board, Cell? played, float stoneDrawn)
        {
            var isLatest = board == timeline.Latest;
            var isBright = isLatest && (IsDue(timeline) || IsPreviewed(timeline) || shown.WinningLine is Line win && win.Cells.Any(c => c.Timeline == timeline.Id));

            // The boards that wait for others are the darkest: a click there does nothing. Old ones can be jumped to.
            var paper = isBright ? Palette.Paper : isLatest && shown.ToMove != null ? Palette.OldPaper.Over(Palette.Desk, .7f) : Palette.OldPaper;

            // A thin edge in the colour of the side whose turn it was, or is.
            sketch.Sheet = Sheet.Edge;
            sketch.Card(Vector2.zero, 2 * half + .4f, .3f, Palette.Of(GameState.MoverOf(board.Number)).Over(paper, .6f));
            sketch.Sheet = Sheet.Paper;
            sketch.Square(Vector2.zero, 2 * half, paper);
            sketch.Sheet = Sheet.Played;
            if (played is Cell cell) sketch.Square(At(cell), 1, Palette.Played.Over(paper, .85f));

            sketch.Sheet = Sheet.Grid;
            var grid = Palette.Grid.Over(paper, isBright ? 1 : .7f);
            for (var i = -half; i <= half; i++)
            {
                sketch.Line(new Vector2(i, -half), new Vector2(i, half), .05f, grid);
                sketch.Line(new Vector2(-half, i), new Vector2(half, i), .05f, grid);
            }
            sketch.Sheet = Sheet.Stone;
            foreach (var stone in board.Stones)
                DrawStone(sketch, stone.Key, stone.Value.Side, stone.Value.Timeline == timeline.Id, paper, isBright ? 1 : .85f, stone.Key.Equals(played) ? stoneDrawn : 1);

            // Without rotation cards all boards stay as they are.
            if (shown.Setup.X.RotateCards + shown.Setup.O.RotateCards > 0)
                DrawAxes(sketch, half, Table.AxesOf(timeline.Id, board.Number), isLatest && IsPreviewed(timeline));
        }

        /// <summary>
        /// The axes start at the corner that was at the top left on the very first board, and turn with it: x and y along the
        /// edges, z out of the front. After a flip z is behind the board. They are bright on boards that were turned.
        /// </summary>
        void DrawAxes(Sketch sketch, float half, Axes axes, bool hasFrame)
        {
            const float Length = 2.3f, Width = .2f;
            var strength = axes.Equals(Axes.Straight) ? .5f : 1;
            Vector2 x = At(axes.X), y = At(axes.Y);
            var corner = -(x + y) * (half + (hasFrame ? 1.5f : .95f));

            sketch.Sheet = Sheet.Pointer;
            Axis(x, Palette.AxisX.Fade(strength), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, -1));
            Axis(y, Palette.AxisY.Fade(strength), new Vector2(-1, 1), new Vector2(0, 0), new Vector2(1, 1), new Vector2(-1, -1));

            // Seen from the front an arrow is a dot, and from behind it is a cross.
            var z = Palette.AxisZ.Fade(strength);
            sketch.Spike(corner, axes.IsFlipped ? -Length : Length, Width, z);
            sketch.Ring(corner, .42f, .11f, z);
            if (axes.IsFlipped)
            {
                sketch.Line(corner + new Vector2(-.24f, -.24f), corner + new Vector2(.24f, .24f), .11f, z);
                sketch.Line(corner + new Vector2(-.24f, .24f), corner + new Vector2(.24f, -.24f), .11f, z);
            }
            else sketch.Square(corner, .24f, z);

            // The strokes of the letter are drawn upright, whichever way the axis points.
            void Axis(Vector2 way, Color32 color, params Vector2[] strokes)
            {
                var tip = corner + way * Length;
                var side = Vector2.Perpendicular(way) * .36f;
                sketch.Line(corner + way * .42f, tip - way * .5f, Width, color);
                sketch.Triangle(tip - way * .6f + side, tip - way * .6f - side, tip, color);
                for (var i = 0; i < strokes.Length; i += 2)
                    sketch.Line(tip + way * .45f + strokes[i] * new Vector2(.18f, .26f), tip + way * .45f + strokes[i + 1] * new Vector2(.18f, .26f), .1f, color);
            }
        }

        /// <summary>Stones that were played on their timeline are thick. Inherited ones are thin and paler.</summary>
        /// <param name="part">How far the pen is, from 0 to 1.</param>
        static void DrawStone(Sketch sketch, Cell cell, Side side, bool isPlayedHere, Color32 paper, float strength, float part = 1)
        {
            var at = At(cell);

            // Mixed with the paper instead of transparent, because the two strokes of an X cross.
            var color = Palette.Of(side).Over(paper, isPlayedHere ? strength : strength * .8f);
            var width = isPlayedHere ? .24f : .09f;
            if (side == Side.O)
            {
                sketch.Ring(at, .38f, width * .85f, color, part);
                return;
            }
            Stroke(new Vector2(-.3f, .3f), Mathf.Clamp01(part * 2));
            Stroke(new Vector2(.3f, .3f), Mathf.Clamp01(part * 2 - 1));

            void Stroke(Vector2 from, float done)
            {
                if (done > 0) sketch.Line(at + from, at + from - 2 * done * from, width, color);
            }
        }

        void DrawMarks(bool nearWins)
        {
            var sketch = new Sketch();
            if (nearWins)
                foreach (var line in NearWins.Of(shown, Side.X).Concat(NearWins.Of(shown, Side.O)))
                {
                    var color = Palette.Of(line.Side);
                    DrawBand(sketch, line.Cells, color.Fade(.25f), color, .8f);
                    sketch.Sheet = Sheet.Ring;
                    foreach (var missing in line.Missing) sketch.OnBoard(CentreOf(missing)).Ring(At(missing.Cell), .47f, .11f, color);
                }
            if (shown.WinningLine is Line win)
            {
                var cells = win.Cells.Select(c => new Spot(c.Timeline, LatestOf(c.Timeline).Number, c.Cell)).ToList();
                DrawBand(sketch, cells, Palette.Gold, Palette.Gold, 1);
                sketch.Sheet = Sheet.Ring;
                foreach (var cell in cells)
                    DrawStone(sketch.OnBoard(CentreOf(cell)), cell.Cell, win.Side, LatestOf(cell.Timeline)[cell.Cell]!.Value.Timeline == cell.Timeline, Palette.Gold, 1);
            }
            sketch.CopyTo(marks);
        }

        /// <summary>A strip over the cells, and a thin line from one board to the other when there are two.</summary>
        void DrawBand(Sketch sketch, IReadOnlyList<Spot> cells, Color32 color, Color32 link, float width)
        {
            var parts = cells.GroupBy(c => c.Timeline).Select(g => (Centre: CentreOf(g.First()), From: At(g.First().Cell), To: At(g.Last().Cell))).ToList();
            sketch.Sheet = Sheet.Band;
            foreach (var (centre, from, to) in parts)
            {
                var reach = (to - from).normalized * .45f;
                sketch.OnBoard(centre).Line(from - reach, to + reach, width, color);
            }
            sketch.Sheet = Sheet.Ring;
            if (parts.Count == 2) sketch.Link((parts[0].Centre, parts[0].To), (parts[1].Centre, parts[1].From), .16f, link);
        }

        /// <summary>Draws everything that moves, at this moment.</summary>
        void Animate()
        {
            DrawPresent();
            DrawFrames();
            foreach (var layer in restingLayers) layer.SetActive(!IsMoving);
            if (motion == null)
            {
                newRibbon.Clear();
                newBoard.Clear();
                newShadow.Clear();
                return;
            }

            var timeline = shown.Timelines.Single(t => t.Id == motion.Stone.Timeline);
            var place = motion.PlaceAt(clock);
            var ribbon = new Sketch();
            var arrow = Table.Arrows[Table.Arrows.Count - 1];
            foreach (var isShadow in new[] { true, false })
            {
                if (arrow.Jumper != null) DrawJump(ribbon, arrow, motion.WayAt(clock), isShadow);
                if (arrow.Jumper == null || !motion.IsTravellingAt(clock))
                    DrawRibbon(ribbon, timeline, arrow.Jumper == null ? motion.Source : place, place, true, isShadow);
            }
            ribbon.CopyTo(newRibbon);

            var (sketch, dark) = (new Sketch(), new Sketch());
            var turn = motion.TurnAt(clock);
            var half = motion.HalfAt(clock);
            // In front of the board it slides out of.
            if (IsMoving) turn ??= p => p + new Vector3(0, 0, .5f);
            DrawBoard(sketch.OnBoard(place, turn), half, timeline, timeline.Latest, motion.Stone.Cell, motion.StoneAt(clock));
            dark.OnBoard(place, turn).Card(Vector2.zero, 2 * half + .4f, .3f, Palette.Shadow);
            sketch.CopyTo(newBoard);
            dark.CopyTo(newShadow);
        }

        /// <summary>The column that must be played now, in the colour of the side to move.</summary>
        void DrawPresent()
        {
            var sketch = new Sketch().OnDesk(0);
            if (shown.ToMove is Side mover)
            {
                var now = shown.PresentNumber!.Value;
                var part = motion == null || float.IsNaN(presentFrom) ? 1 : Mathf.SmoothStep(0, 1, Mathf.Clamp01(clock / motion.Length));
                var x = Mathf.Lerp(Centre(0, float.IsNaN(presentFrom) ? now : (int)presentFrom).x, Centre(0, now).x, part);
                var color = Palette.Light(mover);
                var width = Table.BoardSize + 2.6f;
                var (low, high) = (new Vector2(x, -DeskReach), new Vector2(x, DeskReach));
                sketch.Line(low, high, width, color.Fade(.2f));
                foreach (var side in new[] { -1, 1 })
                    sketch.Line(low + new Vector2(side * width / 2, 0), high + new Vector2(side * width / 2, 0), .14f, color.Fade(.6f));
            }
            sketch.CopyTo(present);
        }

        /// <summary>The boards to play have a wide frame that breathes. The one that a preview made is golden.</summary>
        void DrawFrames()
        {
            var sketch = new Sketch();
            var breath = App.IsStill ? 0 : .12f * Mathf.Sin(Time.unscaledTime * 3.2f);
            foreach (var timeline in shown.Timelines)
            {
                if (IsNewest(timeline, timeline.Latest) && IsMoving || !IsPreviewed(timeline) && !IsDue(timeline)) continue;
                var size = 2 * Half(timeline.Latest);
                sketch.OnBoard(Centre(timeline.Id, timeline.Latest.Number));
                sketch.Sheet = Sheet.Glow;
                if (IsPreviewed(timeline)) sketch.Card(Vector2.zero, size + 2.2f + breath, .9f, Palette.Gold);
                sketch.Sheet = Sheet.Frame;
                if (IsDue(timeline)) sketch.Card(Vector2.zero, size + 1.4f + breath, .7f, Palette.Of(shown.ToMove!.Value));
            }
            sketch.CopyTo(frames);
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
                    PlaceTip(s, new Vector2(0, Table.BoardSize / 2 + TextGap));
                }
                if (before.ToMove is Side side && before.TryApply(new Move(s.Timeline, s.Board, s.Cell)).Error == MoveError.None)
                {
                    sketch.Sheet = Sheet.Band;
                    sketch.OnBoard(CentreOf(s)).Square(At(s.Cell), 1, Palette.Of(side).Over(Palette.Paper, .16f));
                    sketch.Sheet = Sheet.Pointer;
                    DrawStone(sketch, s.Cell, side, true, Palette.Paper, .5f);
                }
                else if (NotALine.At(shown, s) is NotALine line)
                {
                    text = Texts.Of(line);
                    DrawBand(sketch, line.Cells, Palette.Grey.Fade(.35f), Palette.Grey, .8f);
                    PlaceTip(s, At(s.Cell) + new Vector2(0, .7f));
                }
            }
            sketch.CopyTo(pointer);
            tipText.text = text;
            tip.Element.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void PlaceTip(Spot spot, Vector2 at)
        {
            (tip.Board, tip.At) = (CentreOf(spot), at);
            PlaceTip();
        }

        /// <summary>Over its point, but never past the edge of the panel.</summary>
        void PlaceTip()
        {
            var at = ToPanel(tip);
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

        Pin AddPin(Vector2? board, Vector2 at, string text, string style, float from, Color? color = null)
        {
            var pin = new Pin { Board = board, At = at, Element = Text(text, style), From = from };
            if (color is Color c) pin.Element.Q<Label>().style.color = c;
            pins.Add(pin);
            return pin;
        }

        Vector2 ToPanel(Pin pin) => rig.ToPanel(pin.Board is Vector2 board ? rig.OnBoard(board, pin.At)
            : CameraRig.OnDesk(pin.At + new Vector2(0, pin.Behind * rig.Standing)));

        void Place(Pin pin)
        {
            var at = ToPanel(pin);
            pin.Element.style.translate = new Translate(at.x, at.y);
        }

        void Update()
        {
            if (shown == null || App.IsStill) return;
            if (IsMoving)
            {
                clock += Time.unscaledDeltaTime;
                Animate();
            }
            else DrawFrames();
        }

        void LateUpdate()
        {
            if (placedVersion == rig.Version || Table == null || float.IsNaN(rig.PanelSize.x)) return;
            placedVersion = rig.Version;
            var width = 7 * rig.CellWidth;

            // The names of the timelines are always there, so they shrink with the space between two rows.
            names.style.fontSize = Mathf.Clamp(2.2f * rig.CellWidth, 11, 22);
            var isAcross = rig.Look == Look.History;
            foreach (var pin in pins)
            {
                var isShown = width >= pin.From && width < pin.To && pin.Across != !isAcross;
                pin.Element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;
                Place(pin);
            }
            PlaceTip();
        }
    }
}
