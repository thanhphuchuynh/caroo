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
        NotEnoughEnergy,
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

        /// <summary>By id, lowest first. Neighbours in this list are adjacent timelines.</summary>
        public IReadOnlyList<Timeline> Timelines { get; }

        /// <summary>The lowest latest-board number among open timelines, or null when none is open.</summary>
        public int? PresentNumber { get; }

        public Side? ToMove { get; }
        public IReadOnlyList<int> PlayableTimelines { get; }
        public GameResult Result { get; }

        /// <summary>The line that ended the game, or null.</summary>
        public Line? WinningLine { get; }

        public IReadOnlyList<Move> History { get; }

        GameState(GameSetup setup, PlayerSetup x, PlayerSetup o, IReadOnlyList<Timeline> timelines, IReadOnlyList<Move> history, Line? winningLine)
        {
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
                Enumerable.Range(0, setup.Timelines).Select(id => new Timeline(id, Board.Start(setup.Radius, id, setup.X.Stones, setup.O.Stones))).ToArray(), new Move[0], null);

        public int Energy(Side side) => HandOf(side).Energy;
        public int ExpandCards(Side side) => HandOf(side).ExpandCards;
        public int RotateCards(Side side) => HandOf(side).RotateCards;

        /// <summary>X plays on even boards, O on odd ones.</summary>
        public static Side MoverOf(int boardNumber) => boardNumber % 2 == 0 ? Side.X : Side.O;

        /// <summary>How often this side can still go back in time. Every timeline that was not there from the start is one jump.</summary>
        public int JumpsLeft(Side side)
        {
            var allowed = (side == Side.X ? Setup.X : Setup.O).Jumps;
            if (allowed == PlayerSetup.AnyNumber) return allowed;
            for (var i = 0; i < Timelines.Count; i++)
                if (side == Side.X ? Timelines[i].Id >= Setup.Timelines : Timelines[i].Id < 0) allowed--;
            return allowed;
        }

        /// <summary>What playing on this board costs its mover: 0 on a latest board, null when there is no such board.</summary>
        public int? JumpCost(int timeline, int board)
        {
            var index = IndexOf(timeline);
            return index < 0 || Timelines[index].BoardAt(board) == null ? (int?)null : CostOf(Timelines[index], board);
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

            if (isJump && JumpsLeft(side) == 0) return Fail(MoveError.NoJumpLeft);
            var cost = CostOf(source, move.Board);
            var hand = HandOf(side);
            if (cost > hand.Energy) return Fail(MoveError.NotEnoughEnergy);

            var expands = move.Card == Card.Expand;
            var rotates = move.Card.IsRotation();
            if ((expands && hand.ExpandCards == 0) || (rotates && hand.RotateCards == 0)) return Fail(MoveError.NoCardLeft);
            if (expands && !board.CanGrow) return Fail(MoveError.BoardAtMax);

            var target = !isJump ? source.Id : side == Side.X ? Timelines[Timelines.Count - 1].Id + 1 : Timelines[0].Id - 1;
            var placed = board.Place(move.Cell, new Stone(side, target), expands);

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
                var shift = isJump && side == Side.O ? 1 : 0;
                var result = new Timeline[isJump ? count + 1 : count];
                for (var i = 0; i < count; i++) result[i + shift] = Timelines[i];
                result[index + shift] = isJump ? source.WithPlayed(move.Board, move.Cell) : source.WithNext(move.Cell, next);
                if (isJump) result[side == Side.X ? count : 0] = new Timeline(target, next);
                return result;
            }

            MoveResult Succeed(IReadOnlyList<Timeline> next, Line? winningLine, bool usedRotation)
            {
                var left = new PlayerSetup(hand.Energy - cost,
                    hand.ExpandCards - (expands ? 1 : 0), hand.RotateCards - (usedRotation ? 1 : 0), hand.FlatJumps, hand.Jumps);
                return new MoveResult(MoveError.None, new GameState(Setup,
                    side == Side.X ? left : x, side == Side.O ? left : o, next, HistoryWith(move), winningLine));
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

        /// <summary>
        /// One energy for each of the mover's own turns, rounded up: the timeline may have stopped on the opponent's. With
        /// flat jumps it is one energy however far.
        /// </summary>
        int CostOf(Timeline timeline, int board)
        {
            var turns = (timeline.Latest.Number - board + 1) / 2;
            return HandOf(MoverOf(board)).FlatJumps ? Math.Min(turns, 1) : turns;
        }
    }
}
