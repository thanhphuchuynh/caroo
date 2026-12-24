using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>A move that is shown but not played yet.</summary>
    public sealed class Pending
    {
        static readonly Card[] AllCards = (Card[])Enum.GetValues(typeof(Card));

        public Move Move { get; }
        public GameState After { get; }

        /// <summary>Every card, in the order of the enum, with the reason it cannot be played here.</summary>
        public IReadOnlyList<(Card Card, MoveError Error)> Choices { get; }

        internal Pending(GameState before, Move move, GameState after)
        {
            Move = move;
            After = after;
            Choices = AllCards.Select(card => (card, before.TryApply(With(move, card)).Error)).ToArray();
        }

        internal static Move With(Move move, Card card) => new Move(move.Timeline, move.Board, move.Cell, card);
    }

    /// <summary>
    /// Turns clicks into moves. An ordinary stone is played at once; a jump or a card costs something that never comes
    /// back, so it is previewed first.
    /// </summary>
    public sealed class Session
    {
        public GameState State { get; private set; }
        public Pending? Pending { get; private set; }

        /// <summary>The game to draw: the previewed one, if any.</summary>
        public GameState Shown => Pending?.After ?? State;

        /// <summary>True when the next click opens a preview instead of playing.</summary>
        public bool WantsCard { get; set; }

        /// <summary>Why the last action did nothing, or why the row it made does not count, or nothing.</summary>
        public string Message { get; private set; } = "";

        public Session(GameState start) => State = start;

        public void Click(Spot spot)
        {
            var move = new Move(spot.Timeline, spot.Board, spot.Cell);
            if (!(Try(move) is GameState after)) return;
            if (Pending != null || WantsCard || State.JumpCost(spot.Timeline, spot.Board) > 0) Pending = new Pending(State, move, after);
            else Play(after);
        }

        public void ChooseCard(Card card)
        {
            if (Pending == null) return;
            var move = Pending.With(Pending.Move, card);
            if (Try(move) is GameState after) Pending = new Pending(State, move, after);
        }

        public void Confirm()
        {
            if (Pending != null) Play(Pending.After);
        }

        public void Cancel()
        {
            Pending = null;
            WantsCard = false;
            Message = "";
        }

        GameState? Try(Move move)
        {
            var result = State.TryApply(move);
            Message = result.Error == MoveError.None ? "" : Texts.Of(result.Error, State, move);
            return result.Error == MoveError.None ? result.State : null;
        }

        void Play(GameState after)
        {
            Message = NotALine.At(after, new Step(State, after).Stone) is NotALine line ? Texts.Of(line) : "";
            State = after;
            Pending = null;
            WantsCard = false;
        }
    }
}
