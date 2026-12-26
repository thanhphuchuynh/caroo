using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    enum Verdict { No, Win, OutOfBudget }

    /// <summary>Ordinary: the defender never jumps and plays no cards. Full: every legal reply.</summary>
    enum Defence { Ordinary, Full }

    /// <summary>
    /// Looks for a strike: turns in a row that each end with a threat to win, until the defender cannot stop it.
    /// Win is certain against the chosen defence. No only means that no strike exists: a plan with a quiet turn in it,
    /// one that ends without a threat, is not found.
    /// </summary>
    sealed class StrikeSearch
    {
        static readonly Card[] AllCards = (Card[])Enum.GetValues(typeof(Card));

        /// <summary>Rotated[card][i] is where the stone on cell i goes.</summary>
        static readonly int[][] Rotated = AllCards.Select(card => Enumerable.Range(0, 121)
            .Select(i => card.IsRotation() ? Bits.Index(card.Rotate(Bits.CellAt(i))) : i).ToArray()).ToArray();

        readonly long budget;
        readonly Defence defence;
        readonly int mostJumps;

        /// <summary>The attacker does not jump when it has no more jumps left than this.</summary>
        int keeps;

        /// <summary>The attacker's move that starts the win, after a Win.</summary>
        public Move? FirstMove { get; private set; }

        /// <summary>How many moves were tried so far.</summary>
        public long Used { get; private set; }

        /// <param name="budget">How many moves this object may try in its life. Counted instead of time, so results repeat.</param>
        /// <param name="mostJumps">How often the attacker may go back in time on the way.</param>
        public StrikeSearch(long budget, Defence defence = Defence.Ordinary, int mostJumps = int.MaxValue)
        {
            this.budget = budget;
            this.defence = defence;
            this.mostJumps = mostJumps;
        }

        /// <summary>Does the side to move win within this many of its own turns?</summary>
        public Verdict Attack(GameState state, int turns) => WithinBudget(() =>
        {
            keeps = state.JumpsLeft(state.ToMove!.Value) - mostJumps;
            FirstMove = FindAttack(state, state.ToMove!.Value, turns);
            return FirstMove != null;
        });

        /// <summary>The attacker's opponent is to move. Does every reply still lose within this many attacker turns?</summary>
        public Verdict Hold(GameState state, Side attacker, int turns) => WithinBudget(() =>
        {
            keeps = state.JumpsLeft(attacker) - mostJumps;
            return Holds(state, attacker, turns, isTurnStart: true);
        });

        sealed class OutOfBudgetException : Exception { }

        static Verdict WithinBudget(Func<bool> search)
        {
            try
            {
                return search() ? Verdict.Win : Verdict.No;
            }
            catch (OutOfBudgetException)
            {
                return Verdict.OutOfBudget;
            }
        }

        GameState? Try(GameState state, Move move)
        {
            if (Used == budget) throw new OutOfBudgetException();
            Used++;
            var result = state.TryApply(move);
            return result.Error == MoveError.None ? result.State : null;
        }

        IEnumerable<GameState> TryAll(GameState state, Timeline timeline, Board board, Bits cells, Card card)
        {
            for (; cells.Any; cells = cells.WithoutFirst())
                if (Try(state, new Move(timeline.Id, board.Number, cells.FirstCell(), card)) is GameState next) yield return next;
        }

        bool MayJump(GameState state, Side attacker) => state.JumpsLeft(attacker) > keeps;

        Move? FindAttack(GameState state, Side attacker, int turns)
        {
            if (Threats.WinningMove(state, MayJump(state, attacker)) is Move winning) return winning;
            if (turns <= 1) return null;
            foreach (var next in Attacks(state, attacker, turns))
                if (next.ToMove == attacker ? FindAttack(next, attacker, turns) != null : Holds(next, attacker, turns - 1, isTurnStart: true))
                    return next.History[state.History.Count];
            return null;
        }

        bool Holds(GameState state, Side attacker, int turns, bool isTurnStart)
        {
            if (state.ToMove == null) return state.WinningLine?.Side == attacker;
            if (state.ToMove == attacker) return FindAttack(state, attacker, turns) != null;
            if (Threats.WinningMove(state, allowJumps: defence == Defence.Full) != null) return false;
            var threats = Threats.Of(state, attacker);
            // The strike ends when the attacker's turn leaves no threat, not when the defender stops them all halfway.
            // Before the attacker's last turn only a threat that this turn can finish counts.
            var next = turns > 1 ? int.MaxValue : state.PresentNumber!.Value + 1;
            if (isTurnStart && !threats.Any(t => Threats.IsReady(state, t, 0, next))) return false;
            foreach (var reply in defence == Defence.Full ? AllReplies(state, attacker.Opponent()) : OrdinaryReplies(state, threats))
                if (!Holds(reply, attacker, turns, isTurnStart: false)) return false;
            return true;
        }

        IEnumerable<GameState> AllReplies(GameState state, Side defender)
        {
            foreach (var (timeline, board) in Playable(state).Concat(Threats.Past(state, defender)))
                foreach (var card in AllCards)
                    foreach (var next in TryAll(state, timeline, board, timeline.FreeCells(board), card)) yield return next;
        }

        /// <summary>Ordinary replies on one board. A threat that is ready next turn has to be stopped, so other cells lose.</summary>
        IEnumerable<GameState> OrdinaryReplies(GameState state, IReadOnlyList<Threat> threats)
        {
            var present = state.PresentNumber!.Value;
            foreach (var threat in threats)
            {
                if (!Threats.IsReady(state, threat, present, present + 1)) continue;
                var onFirst = IsPlayable(threat.First);
                var onSecond = threat.Second >= 0 && IsPlayable(threat.Second);
                if (!onFirst && !onSecond) return Enumerable.Empty<GameState>();

                var timeline = state.Timelines[onFirst ? threat.First : threat.Second];
                var free = timeline.FreeCells(timeline.Latest);
                var blocks = TryAll(state, timeline, timeline.Latest, free & threat.Cells, Card.None);
                // With both boards still to play, the stone that stops the line may come on the other one.
                return onFirst && onSecond
                    ? blocks.Concat(TryAll(state, timeline, timeline.Latest, free.Without(threat.Cells), Card.None))
                    : blocks;
            }

            var (any, latest) = Playable(state)[0];
            return TryAll(state, any, latest, any.FreeCells(latest), Card.None);

            bool IsPlayable(int index) => state.PlayableTimelines.Contains(state.Timelines[index].Id);
        }

        /// <summary>
        /// The last stone of a turn is tried only where the turn can end with a threat. The stones before it are tried
        /// everywhere, because the threat may come from a board that is still to be played.
        /// </summary>
        IEnumerable<GameState> Attacks(GameState state, Side attacker, int turns)
        {
            var present = state.PresentNumber!.Value;
            var threats = Threats.Of(state, attacker);
            var mustBreakLine = Threats.Of(state, attacker.Opponent()).Any(t => t.Second >= 0);
            var hasRotate = state.RotateCards(attacker) > 0;

            // Every playable board is played before the turn ends. Their order matters only when a jump can cut in, or
            // when a board can be rotated, which only the last stone of a turn may do.
            var playable = Playable(state);
            var isLast = playable.Count == 1;
            var past = MayJump(state, attacker) ? Threats.Past(state, attacker) : new List<(Timeline, Board)>();
            if (past.Count == 0 && !hasRotate) playable = playable.GetRange(0, 1);

            foreach (var (timeline, board) in playable.Concat(past))
            {
                var free = timeline.FreeCells(board);
                var isJump = board.Number < timeline.Latest.Number;
                var endsTurn = isJump ? board.Number < present : isLast;

                // With one more turn to go, a line helps only if every board it still needs can be played by then.
                var lastNumber = turns > 2 ? int.MaxValue : isJump && endsTurn ? board.Number + 2 : present + 2;

                // Turning the only board is no use until a jump and one more turn after it.
                var canRotate = hasRotate && endsTurn && (isJump || turns > 2 || state.Timelines.Count > 1);
                foreach (var card in AllCards)
                {
                    if (card == Card.Expand && (state.ExpandCards(attacker) == 0 || !board.CanGrow)) continue;
                    if (card.IsRotation() && !canRotate) continue;
                    var cells = endsTurn ? LastStone(card)
                        // Before the last turn, a jump that builds nothing only gives the defender one more board.
                        : isJump && turns == 2 ? Lines(attacker, card, 2)
                        : free;
                    foreach (var next in TryAll(state, timeline, board, cells & free, card)) yield return next;
                }

                Bits Lines(Side side, Card card, int missing, bool acrossOnly = false) =>
                    LineCells(state, timeline, board, attacker, side, card, missing, lastNumber, turnGoesOn: !endsTurn, acrossOnly);

                Bits LastStone(Card card)
                {
                    // Rotating changes nothing on one board. Unless it makes or breaks a line across boards by itself, the
                    // stone has to be on such a line, or the same stone without the card does as well.
                    if (turns == 2 && card.IsRotation() && !mustBreakLine && !Lines(attacker, card, 1, acrossOnly: true).Any)
                        return Lines(attacker, card, 2, acrossOnly: true);

                    var building = Lines(attacker, card, 2);
                    if (!threats.Any(t => Threats.IsReady(state, t, 0, lastNumber)) && !Lines(attacker, card, 1).Any) return building;

                    // There is a threat wherever the stone goes.
                    if (turns > 2) return free;

                    // The attacker has to win next turn, so a stone on no line of either side is as good as any other.
                    var useful = building | Lines(attacker.Opponent(), card, 1);
                    var rest = free.Without(useful);
                    return rest.Any ? useful | Bits.At(rest.FirstIndex()) : useful;
                }
            }
        }

        static List<(Timeline Timeline, Board Board)> Playable(GameState state)
        {
            var playable = new List<(Timeline, Board)>();
            foreach (var timeline in state.Timelines)
                if (state.PlayableTimelines.Contains(timeline.Id)) playable.Add((timeline, timeline.Latest));
            return playable;
        }

        /// <summary>
        /// The mover plays from this board with this card. Returns the cells of every line through the new board that the
        /// side can still finish and that, before the stone, needs at most this many stones there and one next to it. A
        /// neighbour still to be played this turn may get two, and a card. Boards after the last number get no more stones.
        /// </summary>
        static Bits LineCells(GameState state, Timeline timeline, Board board, Side mover, Side side, Card card,
            int missing, int lastNumber, bool turnGoesOn, bool acrossOnly)
        {
            var isJump = board.Number < timeline.Latest.Number;
            var radius = card == Card.Expand ? board.Radius + 1 : board.Radius;
            var own = Rotate(board.Of(side), card);
            var enemies = Rotate(board.Of(side.Opponent()), card);
            var here = isJump ? default : Rotate(board.PlayedHere(side), card);
            var open = LineTable.Inside(radius).Without(own | enemies);
            Bits cells = default;

            var count = acrossOnly ? 0 : LineTable.CountFor(radius);
            for (var l = 0; l < count; l++)
            {
                ref readonly var line = ref LineTable.Lines[l];
                if (!(line.All & enemies).Any && CanFill(line.All.Without(own))) cells |= line.All;
            }

            var timelines = state.Timelines;
            if (isJump)
            {
                AddNeighbour(state.NextToJump(mover));
            }
            else
            {
                for (var i = 0; i < timelines.Count; i++)
                    if ((i > 0 && timelines[i - 1] == timeline) || (i + 1 < timelines.Count && timelines[i + 1] == timeline)) AddNeighbour(timelines[i]);
            }
            return Rotate(cells, Inverse(card));

            bool CanFill(Bits gaps) => !gaps.Without(open).Any && gaps.Count() <= missing;

            void AddNeighbour(Timeline neighbour)
            {
                var other = neighbour.Latest;
                if (!other.PlayedHere(side).Any) return;
                if (!turnGoesOn || other.Number != state.PresentNumber)
                {
                    AddAcross(other, Card.None, 1);
                    return;
                }
                // This stone may take one of the Expand cards itself.
                var expandsLeft = state.ExpandCards(mover) - (card == Card.Expand ? 1 : 0);
                foreach (var later in AllCards)
                    if (later == Card.None
                        || (later == Card.Expand && expandsLeft > 0 && other.CanGrow)
                        || (later.IsRotation() && state.RotateCards(mover) > 0)) AddAcross(other, later, 2);
            }

            void AddAcross(Board other, Card otherCard, int missingThere)
            {
                var otherRadius = otherCard == Card.Expand ? other.Radius + 1 : other.Radius;
                var there = Rotate(other.PlayedHere(side), otherCard);
                var openThere = other.Number <= lastNumber
                    ? LineTable.Inside(otherRadius).Without(Rotate(other.Taken, otherCard)) : default;
                var blocked = enemies | Rotate(other.Of(side.Opponent()), otherCard);
                var lines = LineTable.CountFor(Math.Max(radius, otherRadius));
                for (var l = 0; l < lines; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & blocked).Any) continue;
                    if (Split(line.First3, line.Last2) || Split(line.First2, line.Last3)
                        || Split(line.Last3, line.First2) || Split(line.Last2, line.First3)) cells |= line.All;
                }

                bool Split(Bits onBoard, Bits onOther)
                {
                    var gapsThere = onOther.Without(there);
                    return gapsThere.Count() <= missingThere && !gapsThere.Without(openThere).Any && CanFill(onBoard.Without(here));
                }
            }
        }

        static Bits Rotate(Bits cells, Card card)
        {
            if (!card.IsRotation()) return cells;
            Bits rotated = default;
            for (; cells.Any; cells = cells.WithoutFirst()) rotated |= Bits.At(Rotated[(int)card][cells.FirstIndex()]);
            return rotated;
        }

        static Card Inverse(Card card) =>
            card == Card.Rotate90 ? Card.Rotate270 : card == Card.Rotate270 ? Card.Rotate90 : card;
    }
}
