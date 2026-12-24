using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Lab
{
    enum Verdict { No, Win, OutOfBudget }

    /// <summary>Ordinary: the defender never jumps and plays no cards. Full: every legal reply.</summary>
    enum Defence { Ordinary, Full }

    /// <summary>
    /// Looks for a strike: turns in a row that each threaten to win at once, until the defender cannot stop it.
    /// Win is certain against the chosen defence. No only means that no strike of this kind exists: the attacker does not
    /// try stones that neither build a threat nor stop one.
    /// </summary>
    sealed class StrikeSearch
    {
        static readonly Card[] AllCards = (Card[])Enum.GetValues(typeof(Card));

        /// <summary>Rotated[card][i] is where the stone on cell i goes.</summary>
        static readonly int[][] Rotated = AllCards.Select(card => Enumerable.Range(0, 121)
            .Select(i => card.IsRotation() ? Bits.Index(card.Rotate(Bits.CellAt(i))) : i).ToArray()).ToArray();

        readonly long budget;
        readonly Defence defence;

        /// <summary>The attacker's move that starts the win, after a Win.</summary>
        public Move? FirstMove { get; private set; }

        /// <summary>How many moves were tried so far.</summary>
        public long Used { get; private set; }

        /// <param name="budget">How many moves this object may try in its life. Counted instead of time, so results repeat.</param>
        public StrikeSearch(long budget, Defence defence = Defence.Ordinary)
        {
            this.budget = budget;
            this.defence = defence;
        }

        /// <summary>Does the side to move win within this many of its own turns?</summary>
        public Verdict Attack(GameState state, int turns) => WithinBudget(() =>
        {
            FirstMove = FindAttack(state, state.ToMove!.Value, turns);
            return FirstMove != null;
        });

        /// <summary>The attacker's opponent is to move. Does every reply still lose within this many attacker turns?</summary>
        public Verdict Hold(GameState state, Side attacker, int turns) => WithinBudget(() => Holds(state, attacker, turns));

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

        Move? FindAttack(GameState state, Side attacker, int turns)
        {
            if (Threats.WinningMove(state) is Move winning) return winning;
            if (turns <= 1) return null;
            foreach (var next in Attacks(state, attacker))
                if (next.ToMove == attacker ? FindAttack(next, attacker, turns) != null : Holds(next, attacker, turns - 1))
                    return next.History[state.History.Count];
            return null;
        }

        bool Holds(GameState state, Side attacker, int turns)
        {
            if (state.ToMove == null) return state.WinningLine?.Side == attacker;
            if (state.ToMove == attacker) return FindAttack(state, attacker, turns) != null;
            if (Threats.WinningMove(state, allowJumps: defence == Defence.Full) != null) return false;
            var threats = Threats.Of(state, attacker);
            if (threats.Count == 0) return false;
            foreach (var next in defence == Defence.Full ? AllReplies(state, attacker.Opponent()) : OrdinaryReplies(state, threats))
                if (!Holds(next, attacker, turns)) return false;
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

        IEnumerable<GameState> Attacks(GameState state, Side attacker)
        {
            Bits blocks = default;
            foreach (var threat in Threats.Of(state, attacker.Opponent())) blocks |= threat.Cells;

            // All playable boards are played before the turn ends, so their order only matters when a jump can cut in.
            var playable = Playable(state);
            if (state.Energy(attacker) == 0) playable = playable.GetRange(0, 1);

            foreach (var (timeline, board) in playable.Concat(Threats.Past(state, attacker)))
            {
                var free = timeline.FreeCells(board);
                var isJump = board.Number < timeline.Latest.Number;
                var useful = (UsefulCells(state, timeline, board, attacker, Card.None) | blocks) & free;
                foreach (var card in AllCards)
                {
                    if (card == Card.Expand && state.ExpandCards(attacker) == 0) continue;
                    if (card.IsRotation() && (state.RotateCards(attacker) == 0 || (!isJump && state.Timelines.Count == 1))) continue;
                    var cells = card.IsRotation() ? UsefulCells(state, timeline, board, attacker, card) & free : useful;
                    foreach (var next in TryAll(state, timeline, board, cells, card)) yield return next;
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
        /// Cells on lines that could become a threat by the end of this turn if a stone is played there. With a rotation
        /// only lines across boards count, because rotating changes nothing on one board.
        /// </summary>
        static Bits UsefulCells(GameState state, Timeline timeline, Board board, Side side, Card card)
        {
            var isJump = board.Number < timeline.Latest.Number;
            var own = Rotate(board.Of(side), card);
            var enemies = Rotate(board.Of(side.Opponent()), card);
            var here = isJump ? default : Rotate(board.PlayedHere(side), card);
            Bits useful = default;

            if (!card.IsRotation())
            {
                var count = LineTable.CountFor(board.Radius);
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & enemies).Any) continue;
                    var missing = line.All.Without(own);
                    if (missing.Count() <= 2) useful |= missing;
                }
            }

            var timelines = state.Timelines;
            if (isJump)
            {
                AddAcross(timelines[side == Side.X ? timelines.Count - 1 : 0]);
            }
            else
            {
                for (var i = 0; i < timelines.Count; i++)
                    if (Math.Abs(timelines[i].Id - timeline.Id) == 1) AddAcross(timelines[i]);
            }
            return card.IsRotation() ? Rotate(useful, Inverse(card)) : useful;

            void AddAcross(Timeline neighbour)
            {
                var other = neighbour.Latest;
                var there = other.PlayedHere(side);
                if (!there.Any) return;
                var blocked = enemies | other.Of(side.Opponent());
                var missingThere = neighbour.IsOpen && other.Number == state.PresentNumber ? 2 : 1;
                var count = LineTable.CountFor(Math.Max(board.Radius, other.Radius));
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & blocked).Any) continue;
                    AddSplit(line.First3, line.Last2);
                    AddSplit(line.First2, line.Last3);
                    AddSplit(line.Last3, line.First2);
                    AddSplit(line.Last2, line.First3);
                }

                void AddSplit(Bits onBoard, Bits onOther)
                {
                    var missing = onBoard.Without(here);
                    if (missing.Count() <= 2 && onOther.Without(there).Count() <= missingThere) useful |= missing;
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
