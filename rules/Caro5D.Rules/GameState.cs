using System;
using System.Collections.Generic;
using System.Linq;

namespace Caro5D.Rules
{
    public enum GameResult { InProgress, XWins, OWins, Draw }

    /// <summary>Why a move is not allowed. The first problem found is reported, in this order.</summary>
    public enum MoveError
    {
        None,
        GameOver,
        NoSuchTimeline,
        NoSuchBoard,
        OpponentsBoard,
        BoardWaiting,
        CellOutside,
        CellOccupied,
        CellAlreadyPlayed,

        /// <summary>This player has gone back in time as often as one game allows.</summary>
        NoJumpLeft,

        /// <summary>The board is older than the last jump of this side. A time machine does not go back that far.</summary>
        BeforeLastJump,
        NoCardLeft,

        /// <summary>The card Expand on a board of 11 by 11, which is as large as a board gets.</summary>
        BoardAtMax,

        /// <summary>The rotated board would finish a line at once, for either side.</summary>
        RotationMakesLine,

        /// <summary>The same player would still have a board to play, so the opponent could not answer.</summary>
        RotationKeepsTurn,
    }

    public readonly struct MoveResult
    {
        public MoveError Error { get; }

        /// <summary>The new state, or the unchanged old one when there is an error.</summary>
        public GameState State { get; }

        internal MoveResult(MoveError error, GameState state)
        {
            Error = error;
            State = state;
        }
    }

    /// <summary>A jump that wins by moves that happen again. See <see cref="GameState.EchoWins"/>.</summary>
    public sealed class EchoWin
    {
        /// <summary>The stone that has to come before the jump, on the board beside the new timeline. Null when none is needed.</summary>
        public Move? First { get; }

        public Move Jump { get; }
        public Line Line { get; }

        internal EchoWin(Move? first, Move jump, Line line) => (First, Jump, Line) = (first, jump, line);
    }

    /// <summary>A whole game at one moment. Never changes; a move gives a new state.</summary>
    public sealed class GameState
    {
        static readonly Card[] AllCards = (Card[])Enum.GetValues(typeof(Card));

        readonly PlayerSetup x;
        readonly PlayerSetup o;

        public GameSetup Setup { get; }

        /// <summary>The number of stones when X and when O went back last, or -1 before that.</summary>
        readonly int xJumped, oJumped;

        /// <summary>
        /// The timelines that belong to the game: those of the start, and the newest one of each side. By id, lowest first, and
        /// neighbours in this list are adjacent, whatever their ids are. When a side makes another timeline, its one before
        /// drifts away: nobody plays there any more, and its stones count for nothing.
        /// </summary>
        public IReadOnlyList<Timeline> Timelines { get; }

        /// <summary>How many timelines have drifted away.</summary>
        public int DriftedAway
        {
            get
            {
                var (first, last) = (Timelines[0].Id, Timelines[Timelines.Count - 1].Id);
                return Math.Max(0, -first - 1) + Math.Max(0, last - Setup.Timelines);
            }
        }

        /// <summary>The lowest latest-board number among open timelines, or null when none is open.</summary>
        public int? PresentNumber { get; }

        public Side? ToMove { get; }
        public IReadOnlyList<int> PlayableTimelines { get; }
        public GameResult Result { get; }

        /// <summary>The line that ended the game, or null.</summary>
        public Line? WinningLine { get; }

        public IReadOnlyList<Move> History { get; }

        GameState(GameSetup setup, PlayerSetup x, PlayerSetup o, IReadOnlyList<Timeline> timelines, IReadOnlyList<Move> history, Line? winningLine,
            int xJumped, int oJumped)
        {
            (this.xJumped, this.oJumped) = (xJumped, oJumped);
            Setup = setup;
            this.x = x;
            this.o = o;
            Timelines = timelines;
            History = history;
            WinningLine = winningLine;
            PresentNumber = LowestOpenNumber(timelines);
            Result = winningLine != null ? (winningLine.Side == Side.X ? GameResult.XWins : GameResult.OWins)
                : PresentNumber == null ? GameResult.Draw
                : GameResult.InProgress;
            var isOver = Result != GameResult.InProgress;
            ToMove = isOver ? (Side?)null : MoverOf(PresentNumber!.Value);
            PlayableTimelines = isOver
                ? new int[0]
                : OpenAt(timelines, PresentNumber!.Value);
        }

        public static GameState Start(GameSetup setup) =>
            new GameState(setup, setup.X, setup.O,
                Enumerable.Range(0, setup.Timelines).Select(id => new Timeline(id, Board.Start(setup.Radius, id, setup.X.Stones, setup.O.Stones))).ToArray(), new Move[0], null, -1, -1);

        /// <summary>How often this side can still go back in time.</summary>
        public int JumpsLeft(Side side) => HandOf(side).Jumps;

        /// <summary>
        /// Whether the time machine of this side goes back that far: not to before its last journey, so only to boards that
        /// came to be after it. The first journey goes anywhere.
        /// </summary>
        public bool Reaches(Side side, Board board) => (side == Side.X ? Setup.X : Setup.O).GoesAnywhere || board.Born > (side == Side.X ? xJumped : oJumped);

        /// <summary>
        /// Whether this side can go back to that board, now or when its turn comes: an old board of its own turn that its time
        /// machine still reaches.
        /// </summary>
        public bool IsOpen(Side side, int timeline, int board) =>
            Result == GameResult.InProgress && JumpsLeft(side) > 0 && MoverOf(board) == side && IsOld(timeline, board)
            && Timelines.First(t => t.Id == timeline).BoardAt(board) is Board old && Reaches(side, old);

        /// <summary>True once this side has gone back in time.</summary>
        public bool HasJumped(Side side) => (side == Side.X ? xJumped : oJumped) >= 0;

        /// <summary>
        /// The timeline of this side that drifts away when the side goes back in time, or null when it has none of its own yet.
        /// </summary>
        public Timeline? LeavesWithJump(Side side)
        {
            var end = Timelines[side == Side.X ? Timelines.Count - 1 : 0];
            return (side == Side.X ? end.Id >= Setup.Timelines : end.Id < 0) ? end : null;
        }

        /// <summary>The timeline that a new one of this side will lie next to.</summary>
        public Timeline NextToJump(Side side)
        {
            var back = LeavesWithJump(side) != null ? 1 : 0;
            return Timelines[side == Side.X ? Timelines.Count - 1 - back : back];
        }

        public int ExpandCards(Side side) => HandOf(side).ExpandCards;
        public int RotateCards(Side side) => HandOf(side).RotateCards;

        /// <summary>X plays on even boards, O on odd ones.</summary>
        public static Side MoverOf(int boardNumber) => boardNumber % 2 == 0 ? Side.X : Side.O;

        /// <summary>True for a board that is no longer the latest one of its timeline. Playing there is going back in time.</summary>
        public bool IsOld(int timeline, int board)
        {
            var index = IndexOf(timeline);
            return index >= 0 && Timelines[index].BoardAt(board) != null && board < Timelines[index].Latest.Number;
        }

        public MoveResult TryApply(Move move)
        {
            MoveResult Fail(MoveError error) => new MoveResult(error, this);

            if (!(ToMove is Side side)) return Fail(MoveError.GameOver);
            var index = IndexOf(move.Timeline);
            if (index < 0) return Fail(MoveError.NoSuchTimeline);
            var source = Timelines[index];
            var board = source.BoardAt(move.Board);
            if (board == null) return Fail(MoveError.NoSuchBoard);

            var isJump = move.Board < source.Latest.Number;
            if (MoverOf(move.Board) != side) return Fail(MoveError.OpponentsBoard);
            if (!isJump && move.Board > PresentNumber) return Fail(MoveError.BoardWaiting);

            if (!board.Contains(move.Cell)) return Fail(MoveError.CellOutside);
            if ((board.Taken & Bits.Of(move.Cell)).Any) return Fail(MoveError.CellOccupied);
            if ((source.PlayedFrom(move.Board) & Bits.Of(move.Cell)).Any) return Fail(MoveError.CellAlreadyPlayed);

            var hand = HandOf(side);
            if (isJump && hand.Jumps == 0) return Fail(MoveError.NoJumpLeft);
            if (isJump && !Reaches(side, board)) return Fail(MoveError.BeforeLastJump);
            var expands = move.Card == Card.Expand;
            var rotates = move.Card.IsRotation();
            if ((expands && hand.ExpandCards == 0) || (rotates && hand.RotateCards == 0)) return Fail(MoveError.NoCardLeft);
            if (expands && !board.CanGrow) return Fail(MoveError.BoardAtMax);

            var target = !isJump ? source.Id : side == Side.X ? Timelines[Timelines.Count - 1].Id + 1 : Timelines[0].Id - 1;
            var born = History.Count + 1;
            var placed = board.Place(move.Cell, new Stone(side, target), expands, born);

            var timelines = WithBoard(placed);
            var line = LineFinder.Find(timelines, side);
            if (line != null || !rotates) return Succeed(timelines, line, usedRotation: false);

            timelines = WithBoard(placed.Rotate(move.Card));
            if (LineFinder.Find(timelines, Side.X) != null || LineFinder.Find(timelines, Side.O) != null)
                return Fail(MoveError.RotationMakesLine);
            var rotated = Succeed(timelines, null, usedRotation: true);
            return rotated.State.ToMove == side ? Fail(MoveError.RotationKeepsTurn) : rotated;

            IReadOnlyList<Timeline> WithBoard(Board next)
            {
                var count = Timelines.Count;
                if (!isJump)
                {
                    var longer = new Timeline[count];
                    for (var i = 0; i < count; i++) longer[i] = i == index ? source.WithNext(move.Cell, next) : Timelines[i];
                    return longer;
                }

                // The new timeline takes the place at the end of its side. The one that is there now drifts away.
                var leaves = LeavesWithJump(side);
                var result = new List<Timeline>(count + 1);
                for (var i = 0; i < count; i++)
                    if (Timelines[i] != leaves) result.Add(i == index ? source.WithPlayed(move.Board, move.Cell) : Timelines[i]);
                result.Insert(side == Side.X ? result.Count : 0, Setup.Echoes && !rotates ? Echo(side, source, next, target, born, PresentNumber!.Value, NextToJump(side)) : new Timeline(target, next));
                return result;
            }

            MoveResult Succeed(IReadOnlyList<Timeline> next, Line? winningLine, bool usedRotation)
            {
                var left = new PlayerSetup(hand.Jumps - (isJump ? 1 : 0), hand.ExpandCards - (expands ? 1 : 0), hand.RotateCards - (usedRotation ? 1 : 0));
                return new MoveResult(MoveError.None, new GameState(Setup,
                    side == Side.X ? left : x, side == Side.O ? left : o, next, HistoryWith(move), winningLine,
                    isJump && side == Side.X ? born : xJumped, isJump && side == Side.O ? born : oJumped));
            }
        }

        /// <summary>
        /// The moves that followed on the old timeline happen again, up to the last one of the opponent, who may choose anew.
        /// The stones belong to the new timeline. One whose cell is taken vanishes, and so does one that would finish a row on its
        /// board, or any row of the opponent. A row over both timelines of the side that jumped is what the jump was for, and wins.
        /// </summary>
        /// <param name="first">The board that the jump made.</param>
        /// <param name="present">The present when the jump is played.</param>
        /// <param name="neighbour">The timeline that the new one lies next to.</param>
        static Timeline Echo(Side side, Timeline source, Board first, int target, int born, int present, Timeline neighbour)
        {
            var alone = new Timeline(target, first);
            if (LineFinder.Find(new[] { alone }, side) != null) return alone;

            var boards = new List<Board> { first };
            var last = Math.Min(source.Latest.Number, present - 1);
            for (var number = first.Number; number < last; number++)
            {
                // A rotation moved everything, and what was remembered fits no longer.
                var then = source.BoardAt(number + 1)!;
                if (then.IsTurned) break;

                var (now, mover) = (boards[boards.Count - 1], MoverOf(number));
                var grows = then.Radius > source.BoardAt(number)!.Radius && now.CanGrow;
                var again = then.Added is Cell cell && now.Contains(cell) && !(now.Taken & Bits.Of(cell)).Any
                    ? now.Place(cell, new Stone(mover, target), grows, born) : null;
                var line = again == null ? null : LineFinder.Find(new[] { neighbour, new Timeline(target, again) }, mover);
                if (line != null && line.IsCross && mover == side)
                {
                    boards.Add(again!);
                    return new Timeline(target, boards.ToArray());
                }
                if (again == null || line != null) again = now.Pass(grows, born);
                if (again.IsFull) break;
                boards.Add(again);
            }
            // The opponent has to answer.
            while (MoverOf(boards[boards.Count - 1].Number) == side) boards.RemoveAt(boards.Count - 1);
            return new Timeline(target, boards.ToArray());
        }

        /// <summary>
        /// How this side would win by moves that happen again, without a card: now, or in its next turn if the opponent does nothing
        /// about it. First those that need only the jump, then those that need a stone on the board beside it before, in the same turn.
        /// At most one for each old board and each row. Without the rule <see cref="GameSetup.Echoes"/> there are none.
        /// </summary>
        public IEnumerable<EchoWin> EchoWins(Side side)
        {
            if (!Setup.Echoes || Result != GameResult.InProgress || JumpsLeft(side) == 0) yield break;

            var neighbour = NextToJump(side);
            var beside = neighbour.Latest;
            var there = beside.PlayedHere(side);
            var present = PresentNumber!.Value + (ToMove == side ? 0 : 1);

            // What happens again after each old board: only the stones of this side that were played after it.
            var target = side == Side.X ? Timelines[Timelines.Count - 1].Id + 1 : Timelines[0].Id - 1;
            Bits anyAgain = default;
            var past = new List<(Timeline Source, Board Old, Bits Again, Bits Others)>();
            foreach (var source in Timelines)
                for (var number = source.Latest.Number - 1; number >= source.FirstNumber; number--)
                {
                    var old = source.BoardAt(number)!;
                    if (MoverOf(number) != side || !Reaches(side, old)) continue;
                    var (again, others) = (default(Bits), default(Bits));
                    for (var later = number + 2; later <= Math.Min(source.Latest.Number, present - 1) && !source.BoardAt(later)!.IsTurned; later++)
                        if (!(source.BoardAt(later)!.Added is Cell cell)) continue;
                        else if (MoverOf(later - 1) == side) again |= Bits.Of(cell);
                        else others |= Bits.Of(cell);
                    if (!again.Any) continue;
                    past.Add((source, old, again, others));
                    anyAgain |= again;
                }
            if (past.Count == 0) yield break;

            // A stone before the jump needs a turn that goes on after it.
            var isDue = neighbour.IsOpen && beside.Number <= present && Timelines.Count(t => t.IsOpen && t.Latest.Number <= present) > 1;
            var open = isDue ? LineTable.Inside(beside.Radius).Without(beside.Taken) : default;

            // Which cells the new timeline has to have, and which one is missing on the board beside it.
            var (ready, needy) = (new List<(Bits Row, Bits Missing, Bits All)>(), new List<(Bits, Bits, Bits)>());
            var (enemies, widest) = (beside.Of(side.Opponent()), Timelines.Max(t => t.Latest.Radius));
            for (var l = 0; l < LineTable.CountFor(widest); l++)
            {
                var line = LineTable.Lines[l];
                if ((line.All & enemies).Any || !(line.All & there).Any || !(line.All & anyAgain).Any) continue;
                Split(line.First3, line.Last2);
                Split(line.First2, line.Last3);
                Split(line.Last3, line.First2);
                Split(line.Last2, line.First3);

                void Split(Bits onBeside, Bits onNew)
                {
                    if (!onNew.Without(anyAgain).AtMostOne) return;
                    var missing = onBeside.Without(there);
                    if (!missing.Any) ready.Add((onNew, missing, line.All));
                    else if (missing.AtMostOne && !missing.Without(open).Any) needy.Add((onNew, missing, line.All));
                }
            }
            if (ready.Count + needy.Count == 0) yield break;

            foreach (var rows in new[] { ready, needy })
                foreach (var (source, old, again, others) in past)
                    foreach (var (row, missing, all) in rows)
                    {
                        var fromJump = row.Without(again);
                        if (!fromJump.AtMostOne || (all & old.Of(side.Opponent())).Any) continue;
                        // With nothing missing the stone of the jump takes the cell of a stone that comes in the way, or lies where it changes
                        // nothing. All those cells are alike, so a few of them are enough.
                        var free = LineTable.Inside(old.Radius).Without(old.Taken | source.PlayedFrom(old.Number));
                        var tries = fromJump.Any ? fromJump & free : (free & others & all) | FirstOf(free.Without(again | others));
                        if (tries.Any && Win(source, old, tries, row, missing) is EchoWin win) yield return win;
                    }

            EchoWin? Win(Timeline source, Board old, Bits tries, Bits row, Bits missing)
            {
                var born = History.Count + 1;
                var (first, next) = ((Move?)null, neighbour);
                if (missing.Any)
                {
                    var cell = CellsOf(missing, beside.Radius).Single();
                    first = new Move(neighbour.Id, beside.Number, cell);
                    next = neighbour.WithNext(cell, beside.Place(cell, new Stone(side, neighbour.Id), false, born));
                }
                foreach (var cell in CellsOf(tries, old.Radius))
                {
                    var made = Echo(side, source, old.Place(cell, new Stone(side, target), false, born), target, born, present, next);
                    if (!row.Without(made.Latest.PlayedHere(side)).Any && LineFinder.Find(new[] { next, made }, side) is Line line && line.IsCross)
                        return new EchoWin(first, new Move(source.Id, old.Number, cell), line);
                }
                return null;
            }

            static Bits FirstOf(Bits cells)
            {
                Bits few = default;
                for (var (i, left) = (0, 3); i < 121 && left > 0; i++)
                    if ((cells & Bits.At(i)).Any) (few, left) = (few | Bits.At(i), left - 1);
                return few;
            }

            static IEnumerable<Cell> CellsOf(Bits cells, int radius)
            {
                for (var y = -radius; y <= radius; y++)
                    for (var x = -radius; x <= radius; x++)
                        if ((cells & Bits.Of(new Cell(x, y))).Any) yield return new Cell(x, y);
            }
        }

        /// <summary>Every allowed move, found one at a time: ordinary moves first, then jumps. Empty when the game is over.</summary>
        public IEnumerable<Move> LegalMoves()
        {
            if (!(ToMove is Side side)) yield break;

            var present = Timelines.Where(t => PlayableTimelines.Contains(t.Id)).Select(t => (t.Id, Board: t.Latest));
            var past = Timelines.SelectMany(t => t.Boards.Take(t.Boards.Count - 1).Select(b => (t.Id, Board: b)))
                .Where(b => MoverOf(b.Board.Number) == side);

            foreach (var (id, board) in present.Concat(past))
                for (var y = -board.Radius; y <= board.Radius; y++)
                    for (var x = -board.Radius; x <= board.Radius; x++)
                        foreach (var card in AllCards)
                        {
                            var move = new Move(id, board.Number, new Cell(x, y), card);
                            if (TryApply(move).Error == MoveError.None) yield return move;
                        }
        }

        // Plain loops from here on: these run for every move that is tried.

        static int? LowestOpenNumber(IReadOnlyList<Timeline> timelines)
        {
            int? lowest = null;
            for (var i = 0; i < timelines.Count; i++)
                if (timelines[i].IsOpen && !(lowest <= timelines[i].Latest.Number)) lowest = timelines[i].Latest.Number;
            return lowest;
        }

        static int[] OpenAt(IReadOnlyList<Timeline> timelines, int number)
        {
            var count = 0;
            for (var i = 0; i < timelines.Count; i++) if (IsOpenAt(timelines[i])) count++;
            var ids = new int[count];
            for (var i = timelines.Count - 1; i >= 0; i--) if (IsOpenAt(timelines[i])) ids[--count] = timelines[i].Id;
            return ids;

            bool IsOpenAt(Timeline timeline) => timeline.IsOpen && timeline.Latest.Number == number;
        }

        int IndexOf(int timelineId)
        {
            for (var i = 0; i < Timelines.Count; i++) if (Timelines[i].Id == timelineId) return i;
            return -1;
        }

        Move[] HistoryWith(Move move)
        {
            var history = new Move[History.Count + 1];
            for (var i = 0; i < History.Count; i++) history[i] = History[i];
            history[History.Count] = move;
            return history;
        }

        PlayerSetup HandOf(Side side) => side == Side.X ? x : o;
    }
}
