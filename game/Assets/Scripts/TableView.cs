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
    /// <summary>Squared school paper on a wooden desk, a red pen for X, a blue one for O, and highlighters for the time.</summary>
    static class Palette
    {
        public static readonly Color32 Desk = new Color32(74, 56, 45, 255);
        public static readonly Color32 DeskLight = new Color32(86, 66, 53, 255);
        public static readonly Color32 Shadow = new Color32(22, 14, 9, 130);
        public static readonly Color32 Paper = new Color32(253, 251, 244, 255);
        public static readonly Color32 OldPaper = new Color32(226, 222, 209, 255);

        /// <summary>An old board that the player can go back to, and one that nobody can use any more.</summary>
        public static readonly Color32 OpenPaper = new Color32(243, 240, 230, 255), ShutPaper = new Color32(150, 137, 122, 255);
        public static readonly Color32 Grid = new Color32(172, 194, 226, 255);
        public static readonly Color32 Played = new Color32(250, 226, 150, 255);
        public static readonly Color32 Gold = new Color32(246, 184, 44, 255);
        public static readonly Color32 Grey = new Color32(74, 80, 96, 255);
        public static readonly Color32 AxisX = new Color32(255, 158, 66, 255), AxisY = new Color32(112, 222, 128, 255), AxisZ = new Color32(204, 150, 255, 255);
        public static readonly Color32 Margin = new Color32(236, 120, 120, 255), Hole = new Color32(52, 38, 30, 255), Ink = new Color32(52, 42, 34, 230);
        public static readonly Color32 Lamp = new Color32(255, 222, 140, 255);
        /// <summary>On the light table: what lies on the lower sheet, and on the upper one.</summary>
        public static readonly Color32 LowerSheet = new Color32(255, 214, 82, 255), UpperSheet = new Color32(126, 214, 168, 255);
        static readonly Color32 yellow = new Color32(255, 224, 84, 255), pink = new Color32(255, 126, 126, 255), sky = new Color32(104, 196, 255, 255);
        static readonly Color32 x = new Color32(212, 54, 42, 255), o = new Color32(26, 92, 196, 255);
        static readonly Color32 xOnDesk = new Color32(255, 158, 142, 255), oOnDesk = new Color32(150, 204, 255, 255);

        public static Color32 Of(Side side) => side == Side.X ? x : o;

        /// <summary>For text on the desk.</summary>
        public static Color32 Light(Side side) => side == Side.X ? xOnDesk : oOnDesk;

        /// <summary>The highlighter for a timeline: yellow when it was there from the start, else the colour of the side that made it.</summary>
        public static Color32 Marker(Side? maker) => Tag(maker).Fade(.8f);

        /// <summary>The same as a label with writing on it.</summary>
        public static Color32 Tag(Side? maker) => maker == null ? yellow : maker == Side.X ? pink : sky;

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
        const float TextGap = 1;

        /// <summary>The paper around the squares, and the strip with the holes at the side that was the top on the first board.</summary>
        const float PaperEdge = .3f, HoleStrip = 1.05f;

        const float MarkerWidth = 1.7f, JumpWidth = .75f;

        /// <summary>How far the tape goes on behind the last board. The name of the timeline sticks to its end.</summary>
        const float TapeEnd = 3.1f;

        /// <summary>How much is seen of a timeline that a preview would send away.</summary>
        const float HeldBack = .5f;

        /// <summary>The ink is just above the wood.</summary>
        const float InkHeight = .05f;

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
        Mesh desk = null!, present = null!, ribbons = null!, newRibbon = null!, leavingRibbon = null!, shadows = null!, newShadow = null!;

        // On these, what is closer to the viewer hides the rest.
        Mesh boards = null!, leavingBoards = null!, frames = null!, newBoard = null!, returns = null!, marks = null!, pointer = null!;

        /// <summary>Both of the timeline that drifts away. It gets paler as it goes.</summary>
        readonly List<Material> leavingInks = new List<Material>();
        GameObject[] restingLayers = null!;
        Mesh targets = null!;
        IReadOnlyList<Spot> pointedAt = new Spot[0];
        public IReadOnlyList<Spot> PointedAt => pointedAt;

        // Above everything else, while two boards lie over each other on the light table.
        Mesh lightTable = null!;
        Overlay? lit;
        float lightClock;
        Material deskMaterial = null!;
        readonly List<Pin> pins = new List<Pin>();

        /// <summary>A board that is not the latest one any more always looks the same, so it is drawn only once in a game. Only those on the table are kept.</summary>
        Dictionary<(Board Board, Past Past), (Sketch.Part Board, Sketch.Part Shadow)> oldBoards = new Dictionary<(Board, Past), (Sketch.Part, Sketch.Part)>();

        /// <summary>The boards that happened again with the last jump, in their order. They slide out one after the other.</summary>
        readonly List<(Sketch.Part Board, Sketch.Part Shadow)> echoes = new List<(Sketch.Part, Sketch.Part)>();

        /// <summary>How an old board looks: as it is, or lit up because the player can go back to it, or dark because not.</summary>
        enum Past { Plain, Open, Shut }

        /// <summary>The side that the table shows the way back for, or null when nobody can go back any more.</summary>
        Side? traveller;

        /// <summary>
        /// The timeline that drifts away with the last move, or with the previewed one. A preview holds it half gone, so that
        /// the player sees what the jump costs before it is played.
        /// </summary>
        Timeline? leaving;
        readonly List<(int Number, Sketch.Part Board)> leavingParts = new List<(int, Sketch.Part)>();
        float leavingClock, leavingFrom;

        /// <summary>How long the timeline that goes has to make room before the stone flies, or 0 when a preview has already moved it.</summary>
        float makesRoom;

        /// <summary>How long it takes to go, from where it was and from where the preview held it.</summary>
        const float LeavingSeconds = 1.1f, LeavingRestSeconds = .7f, RoomSeconds = .3f;

        /// <summary>How many of them are kept.</summary>
        public int KeptBoards => oldBoards.Count;

        /// <summary>The word NOW, and where it goes when something covers it above the boards.</summary>
        (Pin Pin, Vector2 Above, Vector2 Below)? nowPin;

        /// <summary>Whether something of the interface lies over this part of the panel.</summary>
        public Func<Rect, bool> IsCovered { get; set; } = _ => false;

        readonly List<(Arrow Jump, Pin Name)> returnNames = new List<(Arrow, Pin)>();
        float returnsStanding;
        Label tipText = null!;
        Pin tip = null!;
        int placedVersion = -1;

        GameState shown = null!, before = null!;
        MoveMotion? motion;
        float clock;
        float presentFrom;

        /// <summary>
        /// The row that won is drawn cell by cell. This clock begins below zero, while the stone that won is still on its
        /// way, and then counts the seconds of the drawing.
        /// </summary>
        float winClock = float.MaxValue;
        GameState? won;
        bool marksNearWins;
        int winCellsDrawn;

        /// <summary>Seconds from one cell of the winning row to the next, and how much longer where the row goes to another board.</summary>
        const float CellSeconds = .12f, BoardSeconds = .25f;

        /// <summary>What lies over the table and keeps its place on it.</summary>
        public VisualElement Names => names;

        public Table Table { get; private set; } = null!;

        public void Init(CameraRig rig, VisualElement names)
        {
            this.rig = rig;
            this.names = names;
            desk = Layer("Desk", material => deskMaterial = material);
            present = Layer("Present");
            ribbons = Layer("Ribbons");
            leavingRibbon = Layer("Leaving ribbon", leavingInks.Add);
            newRibbon = Layer("New ribbon");
            shadows = Layer("Shadows", Cast);
            newShadow = Layer("New shadow", Cast);
            leavingBoards = Layer("Leaving boards", material =>
            {
                Solid(material);
                leavingInks.Add(material);
            });
            boards = Layer("Boards", Solid);
            frames = Layer("Frames", Solid);
            newBoard = Layer("New board", Solid);

            // Where another board is in front, lines shine through a little.
            pointer = new Mesh();
            marks = new Mesh();
            returns = new Mesh();
            restingLayers = new[] { Layer("Returns", returns, Solid), Layer("Hidden returns", returns, Behind), Layer("Marks", marks, Solid), Layer("Hidden marks", marks, Behind), Layer("Pointer", pointer, Solid) };
            targets = Layer("Targets", Solid);
            lightTable = Layer("Light table", Above);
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

        static void Above(Material material) => material.SetFloat("_ZTest", (float)CompareFunction.Always);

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
        /// <param name="traveller">The side whose way back is shown: the boards that it can go back to are bright, all others dark. Null after the game.</param>
        public void Show(GameState shown, GameState before, bool nearWins, MotionStart start, Side? traveller)
        {
            this.traveller = traveller;
            var isAtRest = start == MotionStart.Skip || start == MotionStart.Confirm;
            presentFrom = Table == null || this.shown.ToMove == null ? float.NaN : this.shown.PresentNumber!.Value;
            this.shown = shown;
            this.before = before;
            Table = new Table(shown);
            var (min, max) = Table.Bounds;
            rig.Limit(min.ToUnity(), max.ToUnity(), Table.BoardSize);
            motion = shown.History.Count == 0 ? null : new MoveMotion(shown, Table);
            Light(null);
            clock = motion == null || isAtRest ? float.MaxValue : start == MotionStart.Card ? motion.CardStart : 0;
            if (isAtRest) presentFrom = float.NaN;

            // A game that was just won draws its row. One that is shown again, or was opened as it is, has it already.
            if (shown.WinningLine == null) won = null;
            else if (shown != won)
            {
                won = shown;
                winClock = isAtRest || App.IsStill || motion == null ? float.MaxValue : -motion.Length;
            }
            marksNearWins = nearWins;

            foreach (var pin in pins) pin.Element.RemoveFromHierarchy();
            pins.Clear();
            DrawDesk();
            DrawRibbons();

            var kept = new Dictionary<(Board, Past), (Sketch.Part, Sketch.Part)>();
            var (sketch, dark) = (new Sketch(), new Sketch());
            echoes.Clear();
            foreach (var timeline in shown.Timelines)
            {
                // At the end where it is played on, because that is where the player looks, and the strip speaks of it by this name.
                if (shown.Timelines.Count > 1)
                    AddPin(null, Centre(timeline.Id, timeline.Latest.Number) + new Vector2(Half(timeline.Latest) + TapeEnd, 0), Texts.Timeline(timeline.Id), "timeline", 0)
                        .Element.Q<Label>().style.backgroundColor = (Color)Palette.Tag(MakerOf(timeline.Id));
                if (nearWins && shown.Timelines.Count > 1 && shown.ToMove != null && Leads.Of(timeline) is Side ahead)
                    AddPin(null, Centre(timeline.Id, timeline.Latest.Number) + new Vector2(Half(timeline.Latest) + TapeEnd, -2.2f), Texts.Ahead(ahead), "ahead", NumbersFrom, Palette.Light(ahead));
                foreach (var board in timeline.Boards)
                {
                    var centre = Centre(timeline.Id, board.Number);
                    AddPin(centre, new Vector2(0, -Half(board) - TextGap), board.Number.ToString(), "number", NumbersFrom);
                    if (IsNewest(timeline, board))
                    {
                        if (board.Number > motion!.Stone.Board) echoes.Add(Drawn(timeline, board, board.Added));
                        continue;
                    }
                    var key = (board, PastOf(timeline, board));
                    if (board == timeline.Latest || !oldBoards.TryGetValue(key, out var parts))
                    {
                        parts = Drawn(timeline, board, board.Added);
                    }
                    if (board != timeline.Latest) kept[key] = parts;
                    sketch.Add(parts.Board, centre);
                    dark.Add(parts.Shadow, centre);
                }
            }
            oldBoards = kept;
            sketch.CopyTo(boards);
            dark.CopyTo(shadows);

            foreach (var arrow in Table.Arrows.Where(a => a.Turn != Card.None)) AddTurn(arrow);
            returnNames.Clear();
            foreach (var jump in Table.Arrows.Where(a => a.Jumper != null && !a.IsFromAfar))
                returnNames.Add((jump, AddPin(Vector2.zero, Vector2.zero, Texts.WentBack, "returned", 80, Palette.Light(jump.Jumper!.Value))));
            DrawReturns();
            StartLeaving(start);
            nowPin = null;
            if (shown.ToMove is Side mover)
            {
                // Right above the highest board of the column, so that it is seen together with the boards to play.
                var now = shown.PresentNumber!.Value;
                var top = shown.Timelines.Where(t => t.BoardAt(now) != null).Max(t => t.Id);
                var bottom = shown.Timelines.Where(t => t.BoardAt(now) != null).Min(t => t.Id);
                var pin = AddPin(null, Centre(top, now) + new Vector2(0, Table.BoardSize / 2 + 1.9f), Texts.Present, "present", 0, Palette.Of(mover));
                pin.Behind = Table.BoardSize;
                nowPin = (pin, pin.At, Centre(bottom, now) - new Vector2(0, Table.BoardSize / 2 + 2.4f));
            }

            DrawMarks(nearWins);
            Hover(null);
            placedVersion = -1;
            Animate();
        }

        (Sketch.Part Board, Sketch.Part Shadow) Drawn(Timeline timeline, Board board, Cell? played)
        {
            var (one, itsShadow) = (new Sketch().OnBoard(Vector2.zero), new Sketch().OnBoard(Vector2.zero));
            DrawBoard(one, Half(board), timeline, board, played, 1);
            DrawPaper(itsShadow, Half(board), Table.AxesOf(timeline.Id, board.Number), 0, .12f, Palette.Shadow);
            return (one.ToPart(), itsShadow.ToPart());
        }

        Past PastOf(Timeline timeline, Board board) => traveller == null || board == timeline.Latest ? Past.Plain
            : before.IsOpen(traveller.Value, timeline.Id, board.Number) ? Past.Open : Past.Shut;

        /// <summary>The timeline that is seen drifting away right now, or that a preview would send away.</summary>
        public int? Leaving => leaving?.Id;

        void StartLeaving(MotionStart start)
        {
            leaving = null;
            leavingParts.Clear();
            var isPreview = shown != before;
            if (Table.Leaving is Timeline gone && (isPreview || !App.IsStill && (start == MotionStart.Move || start == MotionStart.Confirm)))
            {
                (leaving, leavingClock, leavingFrom) = (gone, 0, isPreview || start == MotionStart.Confirm ? 1 : 0);
                foreach (var board in gone.Boards)
                {
                    var sketch = new Sketch().OnBoard(Vector2.zero);
                    DrawBoard(sketch, Half(board), gone, board, null, 1);
                    leavingParts.Add((board.Number, sketch.ToPart()));
                }
                if (isPreview) AddPin(Centre(gone.Id, gone.Latest.Number), Vector2.zero, Texts.DriftsAway(gone.Id), "leaving", 0);
            }
            DrawLeaving();
        }

        /// <summary>From where it was, which is the place of the new timeline, over the place beyond, where a preview holds it, and out of sight.</summary>
        void DrawLeaving()
        {
            if (leaving == null)
            {
                leavingBoards.Clear();
                leavingRibbon.Clear();
                return;
            }
            var taken = shown.History.Count > 0 ? Table.Arrows[Table.Arrows.Count - 1].Stone.Timeline : leaving.Id;
            var way = shown != before ? motion!.WayAt(clock)
                : leavingClock < 0 && makesRoom > 0 ? Mathf.SmoothStep(0, 1, (leavingClock + makesRoom) / RoomSeconds)
                : Mathf.Lerp(leavingFrom, 2, Mathf.SmoothStep(0, 1, leavingClock / (leavingFrom == 0 ? LeavingSeconds : LeavingRestSeconds)));
            Vector2 Place(int board) => Vector2.LerpUnclamped(Centre(taken, board), Centre(leaving.Id, board), way);

            var (sketch, ink) = (new Sketch(), new Sketch().OnDesk(InkHeight));
            foreach (var (number, part) in leavingParts) sketch.Add(part, Place(number));
            DrawTime(ink, leaving, Place(leaving.FirstNumber), Place(leaving.Latest.Number), true);
            sketch.CopyTo(leavingBoards);
            ink.CopyTo(leavingRibbon);
            foreach (var material in leavingInks) material.SetFloat("_Alpha", way <= 1 ? Mathf.Lerp(1, HeldBack, way) : Mathf.Lerp(HeldBack, 0, way - 1));
        }

        /// <summary>The boards that the last move made are drawn on their own, because they move.</summary>
        bool IsNewest(Timeline timeline, Board board) => motion != null && motion.Stone.Timeline == timeline.Id && board.Number >= motion.Stone.Board;

        /// <summary>How many times faster than usual the boards move.</summary>
        public float Pace { get; set; } = 1;

        public bool IsMoving => motion != null && clock < motion.Length;

        /// <summary>How many cells of the row that won are drawn by now: none without a win, all five when nothing moves.</summary>
        public int WinCells
        {
            get
            {
                if (!(shown?.WinningLine is Line win)) return 0;
                var cells = 0;
                for (var i = 0; i < win.Cells.Count; i++)
                    if (winClock >= i * CellSeconds + (win.Cells[i].Timeline != win.Cells[0].Timeline ? BoardSeconds : 0)) cells++;
                return cells;
            }
        }

        /// <summary>True when there is no row to draw, or all of it is there.</summary>
        public bool IsWinDrawn => shown?.WinningLine == null || WinCells == shown.WinningLine.Cells.Count;

        /// <summary>How long the drawing of the row still takes, in seconds, the stone before it included.</summary>
        public float WinTimeLeft => IsWinDrawn ? 0 : 4 * CellSeconds + BoardSeconds - winClock;

        /// <summary>How long the movement still takes, in seconds.</summary>
        public float TimeLeft => IsMoving ? motion!.Length - clock : 0;

        /// <summary>Goes straight to the end of the movement, so that nobody has to wait for it.</summary>
        public void Finish()
        {
            if (!IsWinDrawn)
            {
                winClock = float.MaxValue;
                DrawMarks(marksNearWins);
            }
            // A preview keeps it where it is, until the move is played or taken back.
            if (leaving != null && shown == before)
            {
                leaving = null;
                DrawLeaving();
            }
            if (!IsMoving) return;
            clock = float.MaxValue;
            Animate();
        }

        /// <summary>
        /// Everything that the last move sets in motion waits this long, because its stone is still on its way back in time. Meanwhile
        /// its new board has a name that says what it is.
        /// </summary>
        /// <param name="wasHeld">The timeline that goes was held half gone by a preview, and goes on from there.</param>
        public void HoldBack(float seconds, bool wasHeld)
        {
            if (!IsMoving) return;
            clock -= seconds;
            leavingClock -= seconds;
            if (!IsWinDrawn) winClock -= seconds;
            // It makes room first, and goes when the stone is there.
            (leavingFrom, makesRoom) = (1, wasHeld ? 0 : seconds);
            Animate();
        }

        /// <summary>Below the board that the last jump made, until something else is drawn.</summary>
        public void NameNewTimeline()
        {
            var made = motion!.Stone;
            AddPin(Centre(made.Timeline, made.Board), new Vector2(0, -Table.BoardSize / 2 - TextGap), Texts.NewTimeline, "born", 0).Element.Q<Label>().style.backgroundColor = (Color)Palette.Tag(MakerOf(made.Timeline));
            placedVersion = -1;
        }

        /// <summary>Stops the movement at a moment, for pictures.</summary>
        public void Freeze(float seconds)
        {
            clock = seconds;
            Animate();
        }

        /// <summary>Who made this timeline with a jump, or null when the game began with it.</summary>
        Side? MakerOf(int timeline) => timeline < 0 ? Side.O : timeline < shown.Setup.Timelines ? (Side?)null : Side.X;

        Board LatestOf(int timeline) => shown.Timelines.Single(t => t.Id == timeline).Latest;
        Vector2 Centre(int timeline, int board) => Table.Centre(timeline, board).ToUnity();
        Vector2 CentreOf(Spot spot) => Centre(spot.Timeline, spot.Board);

        /// <summary>The middle of a cell, seen from the middle of its board.</summary>
        static Vector2 At(Cell cell) => new Vector2(cell.X, -cell.Y);

        public Vector3 InSpace(Spot spot) => rig.OnBoard(CentreOf(spot), At(spot.Cell));

        /// <summary>The corners of a place for a board, with its frame and its names.</summary>
        public IEnumerable<Vector3> CornersOf(int timeline, int board)
        {
            var half = Table.BoardSize / 2 + 1.4f;
            foreach (var corner in new[] { new Vector2(-half, -half), new Vector2(-half, half + .4f), new Vector2(half, -half), new Vector2(half, half + .4f) })
                yield return rig.OnBoard(Centre(timeline, board), corner);
        }

        /// <summary>Where the names of the timelines end, for a picture of the whole table.</summary>
        public IEnumerable<Vector3> EndsOfNames() => shown.Timelines.Count == 1 ? new Vector3[0]
            : shown.Timelines.Select(t => CameraRig.OnDesk(Centre(t.Id, t.Latest.Number) + new Vector2(Half(t.Latest) + TapeEnd + 3, 0)));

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

        /// <summary>The desk goes on in all directions. The planks run along the time.</summary>
        void DrawDesk()
        {
            var sketch = new Sketch().OnDesk(0);
            sketch.Square(Vector2.zero, 2 * DeskReach, Palette.Desk);
            sketch.CopyTo(desk);
            deskMaterial.SetVector("_Plank", new Vector4(52, 5.5f));
            deskMaterial.SetColor("_Other", Palette.DeskLight);
        }

        /// <summary>One line of a highlighter for each timeline, and a thinner one for each jump.</summary>
        void DrawRibbons()
        {
            var sketch = new Sketch().OnDesk(InkHeight);
            foreach (var arrow in Table.Arrows.Where(a => a.Jumper != null && a.Stone.Timeline != motion!.JumpedTo)) DrawJump(sketch, arrow, 1);
            foreach (var timeline in shown.Timelines)
            {
                var isNewest = motion != null && motion.Stone.Timeline == timeline.Id;
                var last = isNewest ? motion!.Stone.Board - timeline.FirstNumber - 1 : timeline.Boards.Count - 1;
                if (last >= 0) DrawTime(sketch, timeline, Centre(timeline.Id, timeline.FirstNumber), Centre(timeline.Id, timeline.FirstNumber + last), !isNewest);
            }
            sketch.CopyTo(ribbons);
        }

        /// <summary>The time runs along the line, which goes on behind the last board while more can come.</summary>
        void DrawTime(Sketch sketch, Timeline timeline, Vector2 from, Vector2 to, bool isEnd)
        {
            var color = Palette.Marker(MakerOf(timeline.Id));
            var step = Centre(0, 1).x;
            var end = isEnd && timeline.IsOpen ? to + new Vector2(Half(timeline.Latest) + TapeEnd, 0) : to;
            if (end != from)
            {
                // The hand is never quite steady. It is at the same place again when the line gets longer.
                var points = new List<Vector2> { from };
                for (var x = Mathf.Floor(from.x / 2.6f + 1) * 2.6f; x < end.x - .5f; x += 2.6f) points.Add(new Vector2(x, from.y + .13f * Mathf.Sin(x * 1.7f + from.y)));
                points.Add(end);
                sketch.Stroke(points, MarkerWidth, color, 1, 1);
                sketch.Stroke(points.Select(p => p + new Vector2(0, MarkerWidth * .3f)).ToList(), MarkerWidth * .35f, color.Fade(.35f), 1, 1);
            }

            // Between two boards, and once after the last one.
            for (var x = from.x + step / 2; x < end.x; x += step) DrawChevron(sketch, new Vector2(x, from.y));
        }

        static void DrawChevron(Sketch sketch, Vector2 at) =>
            sketch.Stroke(new[] { at + new Vector2(-.35f, .5f), at + new Vector2(.02f, .27f), at + new Vector2(.35f, 0), at + new Vector2(0, -.25f), at + new Vector2(-.38f, -.48f) }, .17f, Palette.Ink);

        /// <param name="part">How much of the way is drawn, from 0 to 1.</param>
        void DrawJump(Sketch sketch, Arrow arrow, float part)
        {
            var corners = arrow.Points.Select(p => p.ToUnity()).ToArray();
            var points = new List<Vector2> { corners[0] };
            for (var i = 1; i < corners.Length; i++)
            {
                var length = (corners[i] - points[points.Count - 1]).magnitude;
                var way = (corners[i] - points[points.Count - 1]).normalized;
                var isLast = i + 1 == corners.Length;

                // As round as the space allows. The way up or down has a bend at both ends.
                var turn = isLast ? 0 : Mathf.Min(2.6f, i == 1 ? length : length / 2, (corners[i + 1] - corners[i]).magnitude * (i == 1 ? .5f : 1));
                for (var at = 1f; at < length - turn; at += 1) points.Add(points[points.Count - 1] + way);
                points.Add(corners[i] - way * turn);
                if (isLast) break;
                var next = (corners[i + 1] - corners[i]).normalized;
                for (var k = 1; k <= 8; k++)
                {
                    var angle = k * Mathf.PI / 16;
                    points.Add(corners[i] - way * (turn * (1 - Mathf.Sin(angle))) + next * (turn * (1 - Mathf.Cos(angle))));
                }
            }
            sketch.Stroke(points, JumpWidth, Palette.Marker(MakerOf(arrow.Stone.Timeline)), part, 1);
            if (part == 1) DrawChevron(sketch, corners[corners.Length - 1] - new Vector2(1.3f, 0));
        }

        /// <summary>
        /// For each jump a dashed arc from the board that was the latest one then, back to the board it went to. Between two timelines there
        /// is little room, but when the boards stand up it rises high over them. The latest one is the strongest.
        /// </summary>
        void DrawReturns()
        {
            returnsStanding = rig.Standing;
            var sketch = new Sketch { Sheet = Sheet.Ring };
            for (var number = 0; number < returnNames.Count; number++)
            {
                var (jump, name) = returnNames[number];
                var timeline = shown.Timelines.Single(t => t.Id == jump.FromTimeline);
                var (from, to) = (Centre(timeline.Id, jump.LatestThen), Centre(timeline.Id, jump.FromBoard));
                float Top(int board) => Half(timeline.BoardAt(board)!) + HoleStrip + .2f;
                var (start, end) = (Top(jump.LatestThen), Top(jump.FromBoard));
                var length = (from - to).magnitude;
                var high = 1.7f + .25f * (number % 3) + rig.Standing * Mathf.Min(9, .16f * length);

                (Vector2 Centre, Vector2 At) Point(float t) =>
                    (Vector2.Lerp(from, to, t), new Vector2(0, Mathf.Lerp(start, end, t) + high * (1 - Mathf.Pow(Mathf.Abs(2 * t - 1), 2))));

                // One point for about a third of a cell, so that the dashes are the same everywhere.
                var count = Mathf.CeilToInt(length * 3);
                var isLast = number == returnNames.Count - 1;
                
                // Between the colours for paper and for the desk, because it passes over both.
                var color = Palette.Light(jump.Jumper!.Value).Over(Palette.Of(jump.Jumper.Value), .5f).Fade(isLast ? 1 : .65f);
                sketch.Curve(Enumerable.Range(0, count + 1).Select(i => Point((float)i / count)).ToList(), isLast ? .2f : .14f, color, 3);

                var (tip, before) = (Point(1), Point(1 - 1.1f / length));
                var way = (before.Centre + before.At - tip.Centre - tip.At).normalized;
                sketch.OnBoard(tip.Centre);
                foreach (var side in new[] { -1, 1 }) sketch.Line(tip.At, tip.At + way * .75f + Vector2.Perpendicular(way) * (.42f * side), .2f, color);
                // Between two columns: under the boards of the row above are their numbers.
                var columns = jump.LatestThen - jump.FromBoard;
                (name.Board, name.At) = Point(columns % 2 == 0 ? .5f + .5f / columns : .5f);
            }
            sketch.CopyTo(returns);
        }

        void AddTurn(Arrow arrow)
        {
            // Next to the head of the arrow. When that is too narrow, between two rows, where there are no boards either.
            // A jump up arrives from below, so its text goes above.
            var isUp = arrow.Jumper == Side.X;
            var above = arrow.Jumper == Side.O ? -1 : 1;
            var board = Centre(arrow.ToTimeline, arrow.FromBoard + 1);
            AddPin(board, new Vector2(-Table.BoardSize / 2 - 2.6f, 1.9f * above), Texts.Of(arrow.Turn), "turn", TurnsOnArrowsFrom).Across = false;
            var corner = new Vector2(-Table.BoardSize / 2 - TextGap, isUp ? Table.BoardSize / 2 + 3.5f : -Table.BoardSize / 2 - TextGap);
            var pin = AddPin(board, corner, Texts.Of(arrow.Turn), isUp ? "turn-above" : "turn-below", TurnsFrom);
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

            // Where a click does something is bright: on the boards to play, and on the old ones that the player can go back to.
            var past = PastOf(timeline, board);
            var paper = isBright ? Palette.Paper : past == Past.Open ? Palette.OpenPaper : past == Past.Shut ? Palette.ShutPaper
                : isLatest && shown.ToMove != null ? Palette.OldPaper.Over(Palette.Desk, .7f) : Palette.OldPaper;

            // An edge in the colour of the side whose turn it was, or is. It is wider where the player can go back to, and a dark board has none.
            var axes = Table.AxesOf(timeline.Id, board.Number);
            sketch.Sheet = Sheet.Edge;
            var edge = Palette.Of(GameState.MoverOf(board.Number));
            DrawPaper(sketch, half, axes, past == Past.Open ? .26f : .1f, .2f, past == Past.Open ? edge.Over(paper, .85f) : past == Past.Shut ? Palette.Desk.Over(paper, .5f) : edge.Over(paper, .6f));
            sketch.Sheet = Sheet.Paper;
            DrawPaper(sketch, half, axes, 0, .12f, paper);
            DrawHoles(sketch, half, axes, paper);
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

            // The others would only be more to look at.
            if (!axes.Equals(Axes.Straight))
                DrawAxes(sketch, half, axes, isLatest && IsPreviewed(timeline));
        }

        /// <summary>The sheet of a board, with more room at the side of the holes, which turns with the board.</summary>
        /// <param name="more">How much larger than the sheet on every side.</param>
        static void DrawPaper(Sketch sketch, float half, Axes axes, float more, float corner, Color32 color)
        {
            Vector2 x = At(axes.X), top = -At(axes.Y);
            var size = x * (2 * (half + PaperEdge + more)) + top * (2 * half + PaperEdge + HoleStrip + 2 * more);
            sketch.Card(top * ((HoleStrip - PaperEdge) / 2), new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)), corner, color);
        }

        /// <summary>A row of holes that were torn open, and the red line of the margin.</summary>
        static void DrawHoles(Sketch sketch, float half, Axes axes, Color32 paper)
        {
            Vector2 x = At(axes.X), top = -At(axes.Y);
            sketch.Sheet = Sheet.Played;
            sketch.Line(top * (half + .24f) - x * (half + PaperEdge), top * (half + .24f) + x * (half + PaperEdge), .07f, Palette.Margin.Over(paper, .75f));
            var hole = Palette.Hole.Over(paper, .85f);
            for (var i = .5f - half; i < half; i++)
            {
                var at = top * (half + .68f) + x * i;
                sketch.Card(at, .34f, .17f, hole);
                sketch.Line(at, top * (half + HoleStrip) + x * (i + .06f), .09f, hole);
            }
        }

        /// <summary>
        /// The axes start at the corner that was at the top left on the very first board, and turn with it: x and y along the
        /// edges, z out of the front. After a flip z is behind the board. Only boards that were turned have them.
        /// </summary>
        void DrawAxes(Sketch sketch, float half, Axes axes, bool hasFrame)
        {
            const float Length = 2.3f, Width = .2f;
            Vector2 x = At(axes.X), y = At(axes.Y);
            var corner = -x * (half + (hasFrame ? 1.65f : 1.3f)) - y * (half + (hasFrame ? 2.4f : 1.95f));

            sketch.Sheet = Sheet.Pointer;
            Axis(x, Palette.AxisX, new Vector2(-1, 1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, -1));
            Axis(y, Palette.AxisY, new Vector2(-1, 1), new Vector2(0, 0), new Vector2(1, 1), new Vector2(-1, -1));

            // Seen from the front an arrow is a dot, and from behind it is a cross.
            var z = Palette.AxisZ;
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
        static void DrawStone(Sketch sketch, Cell cell, Side side, bool isPlayedHere, Color32 paper, float strength, float part = 1,
            Vector2 shift = default, float size = 1)
        {
            var at = At(cell) + shift;

            // Mixed with the paper instead of transparent, because the two strokes of an X cross.
            var color = Palette.Of(side).Over(paper, isPlayedHere ? strength : strength * .8f);
            var width = (isPlayedHere ? .165f : .07f) * size;

            // Drawn by hand, so every stone is a little different, but always in the same way.
            var seed = cell.X * 7.13f + cell.Y * 3.71f;
            float Shake(int i, float size) => size * Mathf.Sin(seed * 5.3f + i * 2.4f);
            if (side == Side.O)
            {
                // Not quite round, and the end goes a little past the beginning.
                const int Points = 22;
                var ring = new Vector2[Points + 1];
                for (var i = 0; i <= Points; i++)
                {
                    var angle = 1.9f + Shake(1, .4f) + i * 6.75f / Points;
                    var radius = .31f + Shake(2, .012f) - .035f * i / Points + .014f * Mathf.Sin(2 * angle + seed);
                    ring[i] = at + new Vector2(Mathf.Cos(angle) * radius * 1.06f, Mathf.Sin(angle) * radius) * size;
                }
                sketch.Stroke(ring, width, color, part);
                return;
            }
            Line(0, new Vector2(-.29f, .3f), new Vector2(.3f, -.29f), Mathf.Clamp01(part * 2));
            Line(4, new Vector2(.29f, .29f), new Vector2(-.3f, -.3f), Mathf.Clamp01(part * 2 - 1));

            void Line(int first, Vector2 from, Vector2 to, float done)
            {
                const int Points = 6;
                from += new Vector2(Shake(first, .035f), Shake(first + 1, .035f));
                to += new Vector2(Shake(first + 2, .035f), Shake(first + 3, .035f));
                var bow = Vector2.Perpendicular(to - from) * (.04f + Shake(first + 2, .04f));
                var line = new Vector2[Points + 1];
                for (var i = 0; i <= Points; i++) line[i] = at + (Vector2.Lerp(from, to, (float)i / Points) + bow * Mathf.Sin(Mathf.PI * i / Points)) * size;
                sketch.Stroke(line, width, color, done, .75f);
            }
        }

        void DrawMarks(bool nearWins)
        {
            var sketch = new Sketch();
            if (nearWins)
            {
                foreach (var (line, hasCurve) in Clearest(Drawn(Side.X)).Concat(Clearest(Drawn(Side.O))))
                {
                    var color = Palette.Of(line.Side);
                    if (hasCurve || line.Missing.Count == 1) DrawBand(sketch, line.Cells, color.Fade(.25f), color, .8f, hasCurve);
                    sketch.Sheet = Sheet.Ring;
                    foreach (var missing in line.Missing) sketch.OnBoard(CentreOf(missing)).Corners(At(missing.Cell), .42f, hasCurve || line.Missing.Count == 1 ? .13f : .07f, color);
                }

                // What waits is there too, but weaker: only the missing stone, and a thin line through the others.
                foreach (var (line, _) in Clearest(NearWins.Waiting(shown, Side.X)).Concat(Clearest(NearWins.Waiting(shown, Side.O))).Where(n => n.Line.Missing.Count == 1))
                {
                    sketch.Sheet = Sheet.Ring;
                    DrawBand(sketch, line.Cells, Palette.Of(line.Side), Palette.Of(line.Side), .07f);
                    foreach (var missing in line.Missing) sketch.OnBoard(CentreOf(missing)).Corners(At(missing.Cell), .42f, .09f, Palette.Of(line.Side));
                }
            }
            // Of the rows that a jump would finish by older moves only one, or their long curves cover everything. The strip names the others.
            IEnumerable<NearWin> Drawn(Side side)
            {
                var near = NearWins.Of(shown, side);
                return near.Where(n => !n.IsEcho).Concat(near.Where(n => n.IsEcho).Take(1));
            }
            winCellsDrawn = WinCells;
            if (shown.WinningLine is Line win && winCellsDrawn > 0)
            {
                var cells = win.Cells.Take(winCellsDrawn).Select(c => new Spot(c.Timeline, LatestOf(c.Timeline).Number, c.Cell)).ToList();
                DrawBand(sketch, cells, Palette.Gold, Palette.Gold, 1);
                sketch.Sheet = Sheet.Ring;
                foreach (var cell in cells)
                    DrawStone(sketch.OnBoard(CentreOf(cell)), cell.Cell, win.Side, LatestOf(cell.Timeline)[cell.Cell]!.Value.Timeline == cell.Timeline, Palette.Gold, 1);
            }
            sketch.CopyTo(marks);
        }

        /// <summary>
        /// Of the lines over two boards that lie on the same row, only those that need the fewest stones, and only the first of
        /// them with a curve. More would be hard to look at.
        /// </summary>
        static IEnumerable<(NearWin Line, bool HasCurve)> Clearest(IEnumerable<NearWin> lines) => lines.GroupBy(line =>
        {
            Cell a = line.Cells[0].Cell, b = line.Cells[1].Cell;
            var (x, y) = (b.X - a.X, b.Y - a.Y);
            var (first, last) = (line.Cells[0].Timeline, line.Cells[4].Timeline);

            // Across, the same for all cells of one straight row. On one board every line is on its own.
            return first != last ? (Math.Min(first, last), Math.Max(first, last), x, y, a.X * y - a.Y * x) : (first, line.Cells[0].Board, a.X, a.Y, 100 + 10 * x + y);
        }).SelectMany(row =>
        {
            var fewest = row.Min(n => n.Missing.Count);
            return row.Where(n => n.Missing.Count == fewest).Select((n, i) => (n, i == 0));
        });

        /// <summary>A strip over the cells, and a thin curve from one board to the other when there are two.</summary>
        void DrawBand(Sketch sketch, IReadOnlyList<Spot> cells, Color32 color, Color32 link, float width, bool hasCurve = true)
        {
            var parts = cells.GroupBy(c => (c.Timeline, c.Board)).Select(g => (Centre: CentreOf(g.First()), From: At(g.First().Cell), To: At(g.Last().Cell))).ToList();
            sketch.Sheet = Sheet.Band;
            foreach (var (centre, from, to) in parts)
            {
                var reach = (to - from).normalized * .45f;
                sketch.OnBoard(centre).Line(from - reach, to + reach, width, color);
            }
            sketch.Sheet = Sheet.Ring;
            if (parts.Count != 2 || !hasCurve) return;

            // Leaves the first board in the direction of the row and arrives in the same direction, so it bends softly.
            const int Points = 28;
            var (a, b) = (parts[0], parts[1]);
            var way = (At(cells[1].Cell) - At(cells[0].Cell)).normalized * Mathf.Min(4.5f, .4f * (b.Centre - a.Centre).magnitude);
            sketch.Curve(Enumerable.Range(0, Points + 1).Select(i =>
            {
                var t = (float)i / Points;
                float t2 = t * t, t3 = t2 * t;
                return (Vector2.Lerp(a.Centre, b.Centre, 3 * t2 - 2 * t3),
                    (2 * t3 - 3 * t2 + 1) * a.To + (3 * t2 - 2 * t3) * b.From + (t3 - 2 * t2 + t) * way + (t3 - t2) * way);
            }).ToList(), .17f, link);
        }

        /// <summary>Draws everything that moves, at this moment.</summary>
        void Animate()
        {
            DrawPresent();
            DrawFrames();
            if (leaving != null) DrawLeaving();
            foreach (var layer in restingLayers) layer.SetActive(!IsMoving);
            if (IsMoving) targets.Clear();
            if (motion == null)
            {
                newRibbon.Clear();
                newBoard.Clear();
                newShadow.Clear();
                return;
            }

            var timeline = shown.Timelines.Single(t => t.Id == motion.Stone.Timeline);
            var place = motion.PlaceAt(clock);
            var ribbon = new Sketch().OnDesk(InkHeight);
            var arrow = Table.Arrows[Table.Arrows.Count - 1];
            if (arrow.Jumper != null) DrawJump(ribbon, arrow, motion.WayAt(clock));
            var reached = place;
            for (var i = 1; i <= motion.Echoes; i++) reached = Vector2.Lerp(reached, Centre(timeline.Id, motion.Stone.Board + i), motion.EchoAt(clock, i));
            if (arrow.Jumper == null || !motion.IsTravellingAt(clock)) DrawTime(ribbon, timeline, arrow.Jumper == null ? motion.Source : place, reached, true);
            ribbon.CopyTo(newRibbon);

            var (sketch, dark) = (new Sketch(), new Sketch());
            var turn = motion.TurnAt(clock);
            var half = motion.HalfAt(clock);

            // In front of the board it slides out of.
            if (IsMoving) turn ??= p => p + new Vector3(0, 0, .5f);
            // The last one first: each slides out from under the one before it.
            for (var i = motion.Echoes; i > 0; i--)
            {
                var way = motion.EchoAt(clock, i);
                if (way == 0) continue;
                var at = Vector2.Lerp(Centre(timeline.Id, motion.Stone.Board + i - 1), Centre(timeline.Id, motion.Stone.Board + i), way);
                sketch.Add(echoes[i - 1].Board, at);
                dark.Add(echoes[i - 1].Shadow, at);
            }
            DrawBoard(sketch.OnBoard(place, turn), half, timeline, timeline.BoardAt(motion.Stone.Board)!, motion.Stone.Cell, motion.StoneAt(clock));
            DrawPaper(dark.OnBoard(place, turn), half, Table.AxesOf(timeline.Id, motion.Stone.Board), 0, .12f, Palette.Shadow);
            sketch.CopyTo(newBoard);
            dark.CopyTo(newShadow);
        }

        public bool IsLit => lit != null;
        public Overlay? Lit => lit;

        /// <summary>Lays the latest boards of two timelines over each other, on a light. Null puts them back.</summary>
        public void Light(Overlay? overlay)
        {
            lit = overlay;
            lightClock = 0;
            names.style.display = lit != null ? DisplayStyle.None : DisplayStyle.Flex;
            DrawLightTable();
        }

        void DrawLightTable()
        {
            const float SlideSeconds = .4f;
            var sketch = new Sketch();
            if (lit != null)
            {
                var part = App.IsStill ? 1 : Mathf.SmoothStep(0, 1, Mathf.Clamp01(lightClock / SlideSeconds));
                var (lower, upper) = (shown.Timelines.Single(t => t.Id == lit.Lower), shown.Timelines.Single(t => t.Id == lit.Upper));
                var place = Centre(lower.Id, lower.Latest.Number);
                var half = Mathf.Max(Half(lower.Latest), Half(upper.Latest));

                sketch.OnDesk(0).Square(Vector2.zero, 2 * DeskReach, new Color32(24, 16, 10, (byte)(205 * part)));
                sketch.OnBoard(place);
                sketch.Glow(Vector2.zero, 3.6f * half, Palette.Lamp.Fade(.95f * part));

                // The lower sheet first. The upper one slides over it, and the light shines through both.
                var above = Vector2.Lerp(Centre(upper.Id, upper.Latest.Number), place, part);
                Sheet(lower, place, 1);
                Sheet(upper, above, Mathf.Lerp(1, .3f, part));
                if (part == 1)
                {
                    Colours(place);
                    Rows(place);
                    Stones(lower, upper, place, new Vector2(-.2f, .2f));
                }
                Stones(upper, lower, above, new Vector2(.2f, -.2f));
            }
            sketch.CopyTo(lightTable);

            void Sheet(Timeline timeline, Vector2 at, float strength)
            {
                var (half, axes) = (Half(timeline.Latest), Table.AxesOf(timeline.Id, timeline.Latest.Number));
                var paper = new Color32(255, 250, 226, 255);
                DrawPaper(sketch.OnBoard(at), half, axes, .08f, .15f, (MakerOf(timeline.Id) is Side maker ? Palette.Of(maker).Over(paper, .6f) : paper).Fade(strength));
                DrawPaper(sketch, half, axes, 0, .12f, paper.Fade(strength));
                DrawHoles(sketch, half, axes, paper);
                for (var i = -half; i <= half; i++)
                {
                    sketch.Line(new Vector2(i, -half), new Vector2(i, half), .05f, Palette.Grid);
                    sketch.Line(new Vector2(-half, i), new Vector2(half, i), .05f, Palette.Grid);
                }
            }

            // Every cell with a stone that counts has the colour of the sheet it lies on, so that three of one colour and two of
            // the other can be seen. A cell with stones on both sheets has both colours.
            void Colours(Vector2 at)
            {
                sketch.OnBoard(at);
                foreach (var cell in LowerOf().Latest.Stones.Concat(UpperOf().Latest.Stones).Select(s => s.Key).Distinct())
                    Colour(cell, Counts(LowerOf(), cell), Counts(UpperOf(), cell), 1);
            }

            bool Counts(Timeline timeline, Cell cell) => timeline.Latest[cell] is Stone stone && stone.Timeline == timeline.Id;

            void Colour(Cell cell, bool isLower, bool isUpper, float strength)
            {
                const float Half = .47f;
                var at = At(cell);
                Vector2 a = at + new Vector2(-Half, -Half), b = at + new Vector2(Half, -Half), c = at + new Vector2(Half, Half), d = at + new Vector2(-Half, Half);
                if (isLower) sketch.Triangle(a, c, d, Palette.LowerSheet.Fade(strength));
                if (isLower && !isUpper) sketch.Triangle(a, b, c, Palette.LowerSheet.Fade(strength));
                if (isUpper) sketch.Triangle(a, b, c, Palette.UpperSheet.Fade(strength));
                if (isUpper && !isLower) sketch.Triangle(a, c, d, Palette.UpperSheet.Fade(strength));
            }

            Timeline LowerOf() => shown.Timelines.Single(t => t.Id == lit!.Lower);
            Timeline UpperOf() => shown.Timelines.Single(t => t.Id == lit!.Upper);

            // Only stones that were played on their timeline count for a row over two boards, so the others are faint, and not
            // drawn at all over a stone of the other sheet. Stones of both sides in one cell share it.
            void Stones(Timeline timeline, Timeline other, Vector2 at, Vector2 corner)
            {
                sketch.OnBoard(at);
                foreach (var stone in timeline.Latest.Stones)
                {
                    var isPlayedHere = stone.Value.Timeline == timeline.Id;
                    var isShared = other.Latest[stone.Key] is Stone there && there.Side != stone.Value.Side;
                    if (!isPlayedHere && !isShared && other.Latest[stone.Key] != null && (other.Latest[stone.Key]!.Value.Timeline == other.Id || timeline.Id > other.Id)) continue;
                    DrawStone(sketch, stone.Key, stone.Value.Side, isPlayedHere, Palette.Paper, isPlayedHere ? 1 : .4f, 1,
                        isShared ? corner : Vector2.zero, isShared ? .58f : 1);
                }
            }

            void Rows(Vector2 at)
            {
                sketch.OnBoard(at);
                if (lit!.Win is Line win) Frame(win.Cells[0].Cell, win.Cells[win.Cells.Count - 1].Cell, Palette.Of(win.Side), .16f);
                else if (lit.Five is Five five) Frame(five.Cells[0], five.Cells[five.Cells.Count - 1], Palette.Grey, .08f);
                foreach (var (row, isFirst) in Clearest(lit.Rows.Count > 0 ? lit.Rows : lit.Waiting))
                {
                    if (!isFirst && row.Missing.Count > 1) continue;
                    Frame(row.Cells[0].Cell, row.Cells[row.Cells.Count - 1].Cell, Palette.Of(row.Side), .1f);

                    // The missing stone has to be on this sheet.
                    foreach (var missing in row.Missing)
                    {
                        var isLower = missing.Timeline == lit.Lower;
                        var isTaken = Counts(isLower ? UpperOf() : LowerOf(), missing.Cell);
                        Colour(missing.Cell, isLower || isTaken, !isLower || isTaken, isTaken ? 1 : .55f);
                        sketch.Corners(At(missing.Cell), .36f, .09f, Palette.Of(row.Side));
                    }
                }
            }

            void Frame(Cell from, Cell to, Color32 color, float width)
            {
                var way = (At(to) - At(from)).normalized;
                var (reach, side) = (way * .5f, Vector2.Perpendicular(way) * .5f);
                var corners = new[] { At(from) - reach - side, At(to) + reach - side, At(to) + reach + side, At(from) - reach + side };
                for (var i = 0; i < 4; i++) sketch.Line(corners[i], corners[(i + 1) % 4] + (corners[(i + 1) % 4] - corners[i]).normalized * width / 2, width, color);
            }
        }

        /// <summary>Marks the cells that the lesson talks about.</summary>
        public void Point(IReadOnlyList<Spot> spots)
        {
            pointedAt = spots;
            DrawTargets();
        }

        void DrawTargets()
        {
            var sketch = new Sketch { Sheet = Sheet.Pointer };
            var breath = App.IsStill ? 0 : .1f * Mathf.Sin(Clock.Now * 5);
            foreach (var spot in pointedAt)
            {
                sketch.OnBoard(CentreOf(spot)).Square(At(spot.Cell), 1, Palette.Gold.Fade(.45f));
                sketch.Ring(At(spot.Cell), .72f + breath, .16f, Palette.Gold);
                sketch.Ring(At(spot.Cell), .76f + breath, .05f, Palette.Ink);
            }
            sketch.CopyTo(targets);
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
                var width = Table.BoardSize + 3.2f;
                sketch.Line(new Vector2(x, -DeskReach), new Vector2(x, DeskReach), width, color.Fade(.13f));

                // Two dashed lines of chalk, far enough up and down for any window that shows a board.
                const float Dash = 1.5f, Space = 1.1f, Beyond = 70;
                var (min, max) = Table.Bounds;
                for (var y = Mathf.Floor((min.Y - Beyond) / (Dash + Space)) * (Dash + Space); y < max.Y + Beyond; y += Dash + Space)
                    foreach (var side in new[] { -1, 1 })
                        sketch.Line(new Vector2(x + side * width / 2, y), new Vector2(x + side * width / 2, y + Dash), .16f, color.Fade(.75f));
            }
            sketch.CopyTo(present);
        }

        /// <summary>The boards to play have a wide frame that breathes. The one that a preview made is golden.</summary>
        void DrawFrames()
        {
            var sketch = new Sketch();
            var breath = App.IsStill ? 0 : .07f * Mathf.Sin(Clock.Now * 3.2f);
            foreach (var timeline in shown.Timelines)
            {
                if (IsNewest(timeline, timeline.Latest) && IsMoving || !IsPreviewed(timeline) && !IsDue(timeline)) continue;
                var (half, axes) = (Half(timeline.Latest), Table.AxesOf(timeline.Id, timeline.Latest.Number));
                sketch.OnBoard(Centre(timeline.Id, timeline.Latest.Number));
                sketch.Sheet = Sheet.Glow;
                if (IsPreviewed(timeline)) DrawPaper(sketch, half, axes, .9f + breath, .8f, Palette.Gold);
                sketch.Sheet = Sheet.Frame;
                if (IsDue(timeline)) DrawPaper(sketch, half, axes, .5f + breath, .5f, Palette.Of(shown.ToMove!.Value));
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
                if (Texts.Tip(before, s.Timeline, s.Board) is string price)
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
            if (lit != null && lightClock < 1)
            {
                lightClock += Clock.Delta;
                DrawLightTable();
            }
            if (!IsWinDrawn)
            {
                winClock += Clock.Delta;
                if (WinCells != winCellsDrawn) DrawMarks(marksNearWins);
            }
            if (leaving != null && shown == before)
            {
                leavingClock += Pace * Clock.Delta;
                if (leavingClock >= (leavingFrom == 0 ? LeavingSeconds : LeavingRestSeconds)) leaving = null;
                DrawLeaving();
            }
            if (IsMoving)
            {
                clock += Pace * Clock.Delta;
                Animate();
            }
            else
            {
                DrawFrames();
                if (pointedAt.Count > 0) DrawTargets();
            }
        }

        void LateUpdate()
        {
            if (placedVersion == rig.Version || Table == null || float.IsNaN(rig.PanelSize.x)) return;
            placedVersion = rig.Version;
            if (returnsStanding != rig.Standing) DrawReturns();
            var width = 7 * rig.CellWidth;

            // The names of the timelines are always there, so they shrink with the space between two rows.
            names.style.fontSize = Mathf.Clamp(1.4f * rig.CellWidth, 12, 24);
            var isAcross = rig.IsAcross;
            foreach (var pin in pins)
            {
                var isShown = width >= pin.From && width < pin.To && pin.Across != !isAcross;
                pin.Element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;
                Place(pin);
            }
            PlaceNow();
            PlaceTip();
        }

        /// <summary>Above the boards of the column, or below them when something covers it there, or nowhere: half a word helps nobody.</summary>
        void PlaceNow()
        {
            if (!(nowPin is (Pin pin, Vector2 above, Vector2 below))) return;
            var size = pin.Element.Q<Label>().layout.size;
            if (!(size.x > 0)) return;
            foreach (var (at, up) in new[] { (above, 1f), (below, 0f) })
            {
                // Boards that stand have others in front of them, and the word would lie on one of those.
                if (up == 0 && rig.Standing > 0) break;
                pin.At = at;
                var point = ToPanel(pin) + new Vector2(0, up == 1 ? 0 : size.y);
                var place = new Rect(point.x - size.x / 2, point.y - size.y, size.x, size.y);
                if (IsCovered(place)) continue;
                pin.Element.style.translate = new Translate(point.x, point.y);
                pin.Element.style.display = DisplayStyle.Flex;
                return;
            }
            pin.Element.style.display = DisplayStyle.None;
        }
    }
}
