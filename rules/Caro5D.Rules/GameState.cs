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
        NotEnoughEnergy,
        NoCardLeft,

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
        const int StartRadius = 3;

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
            PresentNumber = timelines.Where(t => t.IsOpen).Min(t => (int?)t.Latest.Number);
            Result = winningLine != null ? (winningLine.Side == Side.X ? GameResult.XWins : GameResult.OWins)
                : PresentNumber == null ? GameResult.Draw
                : GameResult.InProgress;
            var isOver = Result != GameResult.InProgress;
            ToMove = isOver ? (Side?)null : MoverOf(PresentNumber!.Value);
            PlayableTimelines = isOver
                ? new int[0]
                : timelines.Where(t => t.IsOpen && t.Latest.Number == PresentNumber).Select(t => t.Id).ToArray();
        }

        public static GameState Start(GameSetup setup) =>
            new GameState(setup, setup.X, setup.O, new[] { new Timeline(0, Board.Empty(StartRadius)) }, new Move[0], null);

        public int Energy(Side side) => HandOf(side).Energy;
        public int ExpandCards(Side side) => HandOf(side).ExpandCards;
        public int RotateCards(Side side) => HandOf(side).RotateCards;

        public MoveResult TryApply(Move move)
        {
            MoveResult Fail(MoveError error) => new MoveResult(error, this);

            if (!(ToMove is Side side)) return Fail(MoveError.GameOver);
            var source = Timelines.FirstOrDefault(t => t.Id == move.Timeline);
            if (source == null) return Fail(MoveError.NoSuchTimeline);
            var board = source.BoardAt(move.Board);
            if (board == null) return Fail(MoveError.NoSuchBoard);

            var isJump = move.Board < source.Latest.Number;
            if (MoverOf(move.Board) != side) return Fail(MoveError.OpponentsBoard);
            if (!isJump && move.Board != PresentNumber) return Fail(MoveError.BoardWaiting);

            if (!board.Contains(move.Cell)) return Fail(MoveError.CellOutside);
            if (board[move.Cell] != null) return Fail(MoveError.CellOccupied);
            if (source.WasPlayed(move.Board, move.Cell)) return Fail(MoveError.CellAlreadyPlayed);

            // Rounded up: the timeline may have stopped on the opponent's turn.
            var cost = (source.Latest.Number - move.Board + 1) / 2;
            var hand = HandOf(side);
            if (cost > hand.Energy) return Fail(MoveError.NotEnoughEnergy);

            var expands = move.Card == Card.Expand;
            var rotates = move.Card.IsRotation();
            if ((expands && hand.ExpandCards == 0) || (rotates && hand.RotateCards == 0)) return Fail(MoveError.NoCardLeft);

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
                var result = Timelines.ToList();
                result[result.IndexOf(source)] =
                    isJump ? source.WithPlayed(move.Board, move.Cell) : source.WithNext(move.Cell, next);
                if (isJump) result.Insert(side == Side.X ? result.Count : 0, new Timeline(target, next));
                return result;
            }

            MoveResult Succeed(IReadOnlyList<Timeline> next, Line? winningLine, bool usedRotation)
            {
                var left = new PlayerSetup(hand.Energy - cost,
                    hand.ExpandCards - (expands ? 1 : 0), hand.RotateCards - (usedRotation ? 1 : 0));
                return new MoveResult(MoveError.None, new GameState(Setup,
                    side == Side.X ? left : x, side == Side.O ? left : o, next, History.Append(move).ToArray(), winningLine));
            }
        }

        PlayerSetup HandOf(Side side) => side == Side.X ? x : o;

        static Side MoverOf(int boardNumber) => boardNumber % 2 == 0 ? Side.X : Side.O;
    }
}
