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
        public IReadOnlyList<Move> History { get; }

        GameState(GameSetup setup, PlayerSetup x, PlayerSetup o, IReadOnlyList<Timeline> timelines, IReadOnlyList<Move> history)
        {
            Setup = setup;
            this.x = x;
            this.o = o;
            Timelines = timelines;
            History = history;
            PresentNumber = timelines.Where(t => t.IsOpen).Min(t => (int?)t.Latest.Number);
            Result = GameResult.InProgress;
            ToMove = PresentNumber is int present ? MoverOf(present) : (Side?)null;
            PlayableTimelines = timelines.Where(t => t.IsOpen && t.Latest.Number == PresentNumber).Select(t => t.Id).ToArray();
        }

        public static GameState Start(GameSetup setup) =>
            new GameState(setup, setup.X, setup.O, new[] { new Timeline(0, Board.Empty(StartRadius)) }, new Move[0]);

        public int Energy(Side side) => HandOf(side).Energy;
        public int ExpandCards(Side side) => HandOf(side).ExpandCards;
        public int RotateCards(Side side) => HandOf(side).RotateCards;

        public MoveResult TryApply(Move move)
        {
            MoveResult Fail(MoveError error) => new MoveResult(error, this);

            var source = Timelines.FirstOrDefault(t => t.Id == move.Timeline);
            if (source == null) return Fail(MoveError.NoSuchTimeline);
            var board = source.BoardAt(move.Board);
            if (board == null) return Fail(MoveError.NoSuchBoard);

            var side = ToMove!.Value;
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

            var target = !isJump ? source.Id : side == Side.X ? Timelines[Timelines.Count - 1].Id + 1 : Timelines[0].Id - 1;
            var next = board.Place(move.Cell, new Stone(side, target), expand: false);

            var timelines = Timelines.ToList();
            timelines[timelines.IndexOf(source)] =
                isJump ? source.WithPlayed(move.Board, move.Cell) : source.WithNext(move.Cell, next);
            if (isJump) timelines.Insert(side == Side.X ? timelines.Count : 0, new Timeline(target, next));

            var spent = new PlayerSetup(hand.Energy - cost, hand.ExpandCards, hand.RotateCards);
            return new MoveResult(MoveError.None, new GameState(Setup,
                side == Side.X ? spent : x, side == Side.O ? spent : o, timelines, History.Append(move).ToArray()));
        }

        PlayerSetup HandOf(Side side) => side == Side.X ? x : o;

        static Side MoverOf(int boardNumber) => boardNumber % 2 == 0 ? Side.X : Side.O;
    }
}
