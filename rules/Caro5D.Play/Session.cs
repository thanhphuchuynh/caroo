using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>A move that is shown but not played yet.</summary>
    public sealed class Pending
    {
        internal static readonly Card[] AllCards = (Card[])Enum.GetValues(typeof(Card));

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

    /// <summary>Who plays the side that is not the player.</summary>
    public enum Rival { Computer, Friend, Stranger }

    /// <summary>
    /// Turns clicks into moves. An ordinary stone is played at once; a jump or a card costs something that never comes
    /// back, so it is previewed first.
    /// </summary>
    public sealed class Session
    {
        // The words of a written game that are not stones.
        const string Stays = "stays", Erased = "erased", Advised = "advised", Practice = "practice";

        public GameState State { get; private set; }
        public Pending? Pending { get; private set; }

        /// <summary>The game to draw: the previewed one, if any.</summary>
        public GameState Shown => Pending?.After ?? State;

        /// <summary>The card that the next click previews, or None. Any rotation stands for all of them.</summary>
        public Card Wants { get; private set; }

        /// <summary>Why the last action did nothing, or why the row it made does not count, or nothing.</summary>
        public string Message { get; private set; } = "";

        /// <summary>The side that the computer plays, or somebody at another device. Null for two people at this one.</summary>
        public Side? Computer { get; }

        public Rival Rival { get; }

        /// <summary>True when the moves of the other side come over the internet.</summary>
        public bool IsRemote => Rival != Rival.Computer;

        public bool IsComputersTurn => Computer != null && !IsOver && State.ToMove == Computer;

        /// <summary>How a game over the internet ended that the rules had not ended yet.</summary>
        public OnlineEnd Ended { get; private set; }

        /// <summary>True when that was because of the player at this device.</summary>
        public bool IsOwnEnd { get; private set; }

        public bool IsOver => Ended != OnlineEnd.None || State.Result != GameResult.InProgress;

        /// <summary>Null while the game goes on, and when nobody won.</summary>
        public Side? Winner => Ended == OnlineEnd.Resigned || Ended == OnlineEnd.TimedOut ? (IsOwnEnd ? Computer : Computer!.Value.Opponent()) : State.WinningLine?.Side;

        /// <summary>Somebody gave up, or the time was over, or an app stopped the game. Nothing can be played any more.</summary>
        public void End(OnlineEnd end, bool isOwn)
        {
            Cancel();
            (Ended, IsOwnEnd) = (end, isOwn);
        }

        /// <summary>
        /// The games before each stone that can be taken back, the latest on top. Between two people those are the stones that the
        /// last side has played since the other one, and against the computer all stones of the player. In a run only those
        /// that the computer has not answered.
        /// </summary>
        readonly Stack<GameState> taken = new Stack<GameState>();

        readonly IReadOnlyCollection<Item>? items;

        /// <summary>In a run: the game before the first stone of the player's last turn that the computer has answered.</summary>
        GameState? answered;

        bool erased, advised;

        /// <param name="items">What the player holds in a game of a run, or null outside a run.</param>
        /// <param name="rival">Who plays the side of the computer.</param>
        public Session(GameState start, Side? computer = null, IReadOnlyCollection<Item>? items = null, Rival rival = Rival.Computer) =>
            (State, Computer, this.items, Rival) = (start, computer, items, rival);

        /// <summary>
        /// True for a game of a run. There a stone comes back only inside the turn that goes on, or no game could be lost.
        /// </summary>
        public bool IsRun => items != null;

        /// <summary>
        /// A side can take its stones back until the opponent plays. Often a turn is only one stone, so waiting for the end of
        /// the turn would not help against a wrong click. The computer does not mind: there the player can go back as far as
        /// wanted, also after the end, to try something else. In a run it is as between two people. Over the internet the last
        /// stone of a turn stays too, because the other app may have shown it already.
        /// </summary>
        public bool CanUndo => Pending == null && taken.Count > 0 && (IsRemote ? !IsOver && !IsComputersTurn : (Computer != null && !IsRun) || State.Result == GameResult.InProgress);

        public void Undo()
        {
            if (!CanUndo) return;
            var before = taken.Pop();
            for (var i = before.History.Count; i < State.History.Count; i++)
                IsPractice |= GameState.MoverOf(State.History[i].Board) == Computer;
            State = before;
            Cancel();
        }

        bool Has(Item item) => items != null && items.Contains(item);

        /// <summary>
        /// True when the Eraser can be used: once per game, when the computer has answered a turn and the player is to move, or
        /// when that answer has just won the game. Never after the player won, and never in a game that nobody won.
        /// </summary>
        public bool CanErase => !erased && answered != null && Has(Item.Eraser)
            && (State.ToMove != null ? !IsComputersTurn : State.WinningLine is Line win && win.Side == Computer);

        /// <summary>
        /// The Eraser: back to the start of the player's last turn that the computer has answered. The answer is gone with it,
        /// and so are the stones of a turn that was begun since. That is what the item is for, so it makes no practice game.
        /// </summary>
        public void Erase()
        {
            if (!CanErase) return;
            State = answered!;
            taken.Clear();
            erased = true;
            Cancel();
        }

        /// <summary>True when the Magnifier can be asked: once per game, when the player is to move.</summary>
        public bool CanAdvise => !advised && Has(Item.Magnifier) && State.ToMove != null && !IsComputersTurn;

        /// <summary>
        /// Uses the Magnifier up and gives the game to look at with <see cref="Advice.For"/>, or null when it cannot be asked.
        /// The looking takes a while, so it is not done here.
        /// </summary>
        public GameState? TakeAdvice()
        {
            if (!CanAdvise) return null;
            advised = true;
            Cancel();
            return State;
        }

        /// <summary>
        /// The game on one line, to go on with it after the app was closed: its stones in order, and the help that was used.
        /// The stones before "stays" cannot come back any more. A preview is not written.
        /// </summary>
        public string Write()
        {
            var words = State.History.Select(m => m.ToString()).ToList();
            var oldest = !erased && answered != null ? answered : taken.Count > 0 ? taken.Last() : State;
            if (oldest.History.Count > 0) words.Insert(oldest.History.Count, Stays);
            if (erased) words.Add(Erased);
            if (advised) words.Add(Advised);
            if (IsPractice) words.Add(Practice);
            return string.Join(", ", words);
        }

        /// <summary>
        /// The game that <see cref="Write"/> wrote down. The stones that can still come back are played again one by one, the
        /// way a live game plays them, so taking back leads to the same games as before.
        /// </summary>
        /// <exception cref="FormatException">The line is not a game with this setup.</exception>
        public static Session Read(string line, GameSetup setup, Side? computer, IReadOnlyCollection<Item>? items)
        {
            var session = new Session(GameState.Start(setup), computer, items);
            foreach (var word in line.Trim() == "" ? new string[0] : line.Split(',').Select(w => w.Trim()))
            {
                if (word == Stays) session = new Session(session.State, computer, items);
                else if (word == Erased) session.erased = true;
                else if (word == Advised) session.advised = true;
                else if (word == Practice) session.IsPractice = true;
                else
                {
                    var result = session.State.TryApply(Move.Parse(word));
                    if (result.Error != MoveError.None) throw new FormatException($"\"{word}\" is not allowed: {result.Error}.");
                    session.Play(result.State);
                }
            }
            session.Message = "";
            return session;
        }

        /// <summary>
        /// Goes back to an earlier state of this game, to try something else from there. It is asked for with a state that
        /// has the same moves, which need not be the same object. False, and nothing changes, when the game cannot go back
        /// there any more.
        /// </summary>
        public bool RewindTo(GameState state)
        {
            bool IsThat(GameState other) => other.History.Count == state.History.Count
                && other.History.Select(m => m.ToString()).SequenceEqual(state.History.Select(m => m.ToString()));

            if (!taken.Any(IsThat)) return false;
            while (!IsThat(State)) State = taken.Pop();
            IsPractice = true;
            Cancel();
            return true;
        }

        /// <summary>
        /// True once the player took back a stone that the computer had answered, or went back to an earlier turn. A stone
        /// taken back before the answer is a slip of the hand, after it the game is for trying things out.
        /// </summary>
        public bool IsPractice { get; private set; }

        /// <summary>
        /// True when the result of this game goes into the tally: against the computer, with the same hand and as many
        /// stones for both, and not a practice game.
        /// </summary>
        public bool Counts => Computer != null && !IsRemote && !IsPractice && SameHand(State.Setup.X, State.Setup.O);

        static bool SameHand(PlayerSetup x, PlayerSetup o) =>
            (x.Jumps, x.ExpandCards, x.RotateCards, x.Stones.Count) == (o.Jumps, o.ExpandCards, o.RotateCards, o.Stones.Count);

        /// <summary>Plays the stone, or previews it when it is a jump, when a card goes with it, or when a preview is open.</summary>
        public void Click(Spot spot)
        {
            if (IsComputersTurn || Ended != OnlineEnd.None) return;
            var move = new Move(spot.Timeline, spot.Board, spot.Cell);
            var card = Pending?.Move.Card ?? Wants;
            if (!(TryKind(move, card) is Pending next)) return;
            if (Pending != null || card != Card.None || State.IsOld(spot.Timeline, spot.Board)) Pending = next;
            else Play(next.After);
        }

        /// <summary>Takes a card for the preview or for the next click. Taking the same kind again puts it back.</summary>
        public void Want(Card card)
        {
            if (IsComputersTurn || Ended != OnlineEnd.None) return;
            var now = Pending?.Move.Card ?? Wants;
            if (now == card || (now.IsRotation() && card.IsRotation())) card = Card.None;
            if (Pending == null) Wants = card;
            else Pending = TryKind(Pending.Move, card) ?? Pending;
        }

        public void ChooseCard(Card card)
        {
            if (Pending != null) Pending = Try(Pending.With(Pending.Move, card)) ?? Pending;
        }

        public void Confirm()
        {
            if (Pending != null) Play(Pending.After);
        }

        /// <summary>Plays the move that the computer chose, or somebody at another device. The player saw no preview of it, so the message says what it did.</summary>
        public void PlayForComputer(Move move)
        {
            var before = State;
            var result = before.TryApply(move);
            if (!IsComputersTurn || result.Error != MoveError.None)
                throw new InvalidOperationException($"The computer cannot play {move}: {result.Error}");
            var isFirst = before.History.Count == 0 || GameState.MoverOf(before.History[before.History.Count - 1].Board) != Computer;
            var earlier = isFirst ? "" : Message;
            Play(result.State);
            Message = string.Join(" ", new[] { earlier, Texts.OfComputer(before, State, Rival), Message }.Where(t => t != ""));
        }

        public void Cancel()
        {
            Pending = null;
            Wants = Card.None;
            Message = "";
        }

        /// <summary>The move with this card, or with another rotation when this one is not allowed.</summary>
        Pending? TryKind(Move move, Card card)
        {
            var other = !card.IsRotation() ? null : Pending.AllCards.Where(c => c.IsRotation())
                .Select(c => Pending.With(move, c)).FirstOrDefault(m => State.TryApply(m).Error == MoveError.None);
            var wanted = Pending.With(move, card);
            return Try(other != null && State.TryApply(wanted).Error != MoveError.None ? other : wanted);
        }

        Pending? Try(Move move)
        {
            var result = State.TryApply(move);
            Message = Pending != null && IsOnlyPreviewed(move) ? Texts.OnlyPreviewed : Texts.Of(result.Error, State, move);
            return result.Error == MoveError.None ? new Pending(State, move, result.State) : null;
        }

        /// <summary>True for the board that is seen now, but only exists after the move is confirmed.</summary>
        bool IsOnlyPreviewed(Move move)
        {
            var made = new Step(State, Shown).Stone;
            return (move.Timeline, move.Board) == (made.Timeline, made.Board);
        }

        void Play(GameState after)
        {
            Message = NotALine.At(after, new Step(State, after).Stone) is NotALine line ? Texts.Of(line) : "";
            if (Computer == null && taken.Count > 0 && taken.Peek().ToMove != State.ToMove) taken.Clear();
            if (IsRemote && IsComputersTurn) taken.Clear();
            if (IsRun && IsComputersTurn && taken.Count > 0)
            {
                // The answer closes the player's turn: its stones stay, and only the Eraser goes back before the first of them.
                answered = taken.Last();
                taken.Clear();
            }
            if (!IsComputersTurn) taken.Push(State);
            State = after;
            Pending = null;
            Wants = Card.None;
        }
    }
}
