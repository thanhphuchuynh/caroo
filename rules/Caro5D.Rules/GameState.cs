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
                result.Insert(side == Side.X ? result.Count : 0, Setup.Echoes && !rotates ? WithEchoes(next) : new Timeline(target, next));
                return result;
            }

            // The moves that followed on the old timeline happen again, up to the last one of the opponent, who may choose anew.
            // The stones belong to the new timeline. One whose cell is taken vanishes, and so does one that would finish a row on its board, or any row of the opponent.
            // A row over both timelines of the side that jumped is what the jump was for, and wins.
            Timeline WithEchoes(Board first)
            {
                var alone = new Timeline(target, first);
                if (LineFinder.Find(new[] { alone }, side) != null) return alone;

                var neighbour = NextToJump(side);
                var boards = new List<Board> { first };
                var last = Math.Min(source.Latest.Number, PresentNumber!.Value - 1);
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

            MoveResult Succeed(IReadOnlyList<Timeline> next, Line? winningLine, bool usedRotation)
            {
                var left = new PlayerSetup(hand.Jumps - (isJump ? 1 : 0), hand.ExpandCards - (expands ? 1 : 0), hand.RotateCards - (usedRotation ? 1 : 0));
                return new MoveResult(MoveError.None, new GameState(Setup,
                    side == Side.X ? left : x, side == Side.O ? left : o, next, HistoryWith(move), winningLine,
                    isJump && side == Side.X ? born : xJumped, isJump && side == Side.O ? born : oJumped));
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
