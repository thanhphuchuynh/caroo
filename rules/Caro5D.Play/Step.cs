using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What the last move did, worked out from the games before and after it.</summary>
    public readonly struct Step
    {
        public Side Side { get; }
        public Move Move { get; }

        /// <summary>True when the move made a new timeline.</summary>
        public bool IsJump { get; }

        /// <summary>The rotation that was applied, or None. A winning move does not rotate, whatever card it carries.</summary>
        public Card Turn { get; }

        /// <summary>The stone on the board that the move made.</summary>
        public Spot Stone { get; }

        /// <summary>The last board that came to be with it: the one of the stone, or a later one when older moves happened again.</summary>
        public int LastBoard { get; }

        public Step(GameState before, GameState after)
        {
            Move = after.History[after.History.Count - 1];
            Side = GameState.MoverOf(Move.Board);
            IsJump = before.IsOld(Move.Timeline, Move.Board);
            Turn = after.RotateCards(Side) < before.RotateCards(Side) ? Move.Card : Card.None;
            var made = Side == Side.X ? after.Timelines.Last() : after.Timelines.First();
            LastBoard = IsJump ? made.Latest.Number : Move.Board + 1;
            Stone = new Spot(IsJump ? made.Id : Move.Timeline, Move.Board + 1, Turn == Card.None ? Move.Cell : Turn.Rotate(Move.Cell));
        }
    }
}
