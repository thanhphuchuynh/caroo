using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// Easy wins, blocks and builds rows, and goes back in time when that threatens something, but it plays each stone on its
    /// own, does not look ahead and plays no cards. Hard thinks like Normal and then plays the most promising stones to the end of the game many times, to
    /// see which of them wins. It also gets away into the past when every ordinary turn loses.
    /// </summary>
    public enum Level { Easy, Normal, Hard }

    /// <summary>
    /// Plays by simple tactics: win, strike, block, build lines, go back in time to threaten, and sometimes play a card. It is the computer that
    /// people play against, and it compares rule variants, but it does not say how strong players would do. The same seed
    /// plays the same game.
    /// </summary>
    public sealed class Bot
    {
        const long StrikeBudget = 20_000;
        const int StrikeTurns = 2;

        /// <summary>
        /// Before this many stones there is nothing worth going back to. Easy waits longer, so that a new player has seen the
        /// first board fill up a little.
        /// </summary>
        const int JumpFrom = 7, EasyJumpFrom = 14;

        /// <summary>How many of the best moves are checked against a strike of the opponent.</summary>
        const int StrikeOptions = 4;

        /// <summary>How many of the best jumps the hard level tries to get away with.</summary>
        const int EscapeOptions = 12;

        /// <summary>
        /// The hard level plays this many stones to the end, and up to this many jumps with them, each so many times. A game
        /// that takes longer than this many stones more counts as half won.
        /// </summary>
        const int TrialOptions = 8, TrialJumps = 2, Trials = 20, TrialStones = 40;

        /// <summary>From these stones on there is something to try.</summary>
        const int TrialsFrom = 2;

        /// <summary>
        /// How many of the trials a stone has to win more than one with a better score, and a jump or a card more than a plain
        /// stone. Without it the trials, which have chance in them, would spend what does not come back for nothing.
        /// </summary>
        const double OrderMargin = 0.2, JumpMargin = 2, CardTrialMargin = 1;

        /// <summary>How much of the chance in a score the hard level keeps.</summary>
        const double HardNoise = 0.3;

        /// <summary>How many stones are tried to see whether a turn can still end without a loss.</summary>
        const int SafeTries = 3000;

        /// <summary>How many plain stones, the best ones first, are tried when there is a forced win.</summary>
        const int PlainStones = 8;

        /// <summary>How much better than the best plain move a card has to be. Cards do not come back.</summary>
        const double CardMargin = 150;
        const double OpponentWinsNext = 1e7;

        /// <summary>Worth of a line without enemy stones, by how many stones it still needs.</summary>
        static readonly double[] LineWorth = { 1e6, 900, 60, 8, 1, 0 };

        readonly Random random;
        readonly Level level;

        /// <summary>For the trials of the hard level, which need a quick player: one that never goes back in time.</summary>
        readonly bool stays;

        public Bot(int seed, Level level = Level.Normal) : this(seed, level, stays: false)
        {
        }

        Bot(int seed, Level level, bool stays) => (random, this.level, this.stays) = (new Random(seed), level, stays);

        public Move Choose(GameState state)
        {
            if (Threats.WinningMove(state, allowJumps: level != Level.Easy) is Move winning) return winning;

            var side = state.ToMove!.Value;
            var opponent = side.Opponent();
            var played = state.History.Count + state.Setup.X.Stones.Count + state.Setup.O.Stones.Count;

            var plain = new List<Option>();
            foreach (var timeline in state.Timelines)
                if (state.PlayableTimelines.Contains(timeline.Id)) AddAll(plain, timeline, timeline.Latest);
            plain = BestFirst(plain);
            if (stays) return plain[0].Move;

            if (level != Level.Easy && played >= 4 && Strike(state, plain) is Move strike) return strike;

            // One can go back once in a game. It is worth it for a line on the new timeline that the next stone would
            // finish, so that the opponent has to answer there, and for nothing else: a jump without one looks like a whim,
            // and it makes all later turns one board longer.
            if (played >= (level == Level.Easy ? EasyJumpFrom : JumpFrom))
            {
                // Most old boards cannot give a threat whatever is played there, and they are not looked at.
                var edge = state.Timelines[side == Side.X ? state.Timelines.Count - 1 : 0].Latest;
                var jumps = new List<Option>();
                foreach (var (timeline, board) in Threats.Past(state, side))
                    if (CouldThreaten(board, edge, side)) AddAll(jumps, timeline, board);
                foreach (var jump in BestFirst(jumps))
                {
                    if (jump.Score <= plain[0].Score) break;
                    if (!Threats.MadeWith(jump.Next, side, mostMissing: 1)) continue;
                    if (level == Level.Easy || IsSafe(jump)) return jump.Move;
                    break;
                }
            }
            if (level == Level.Easy) return plain[0].Move;

            var options = plain;

            if (played >= 5 && (state.ExpandCards(side) > 0 || state.RotateCards(side) > 0))
            {
                var enough = options[0].Score + CardMargin;
                foreach (var without in options.Take(6).ToList())
                    for (var card = Card.Expand; card <= Card.FlipAntiDiagonal; card++)
                        Add(options, new Move(without.Move.Timeline, without.Move.Board, without.Move.Cell, card), enough);
                options = BestFirst(options);
            }

            if (level == Level.Hard && played >= TrialsFrom && Tried() is Move winner) return winner;

            var looked = 0;
            foreach (var option in options)
            {
                if (option.Next.ToMove != side && looked++ == StrikeOptions) break;
                if (IsSafe(option)) return option.Move;
            }

            // Every ordinary turn loses. In the past the opponent has to win all over again, and the lost boards wait.
            if (level == Level.Hard)
            {
                var escapes = new List<Option>();
                foreach (var (timeline, board) in Threats.Past(state, side)) AddAll(escapes, timeline, board);
                foreach (var jump in BestFirst(escapes).Take(EscapeOptions))
                    if (jump.Next.ToMove == opponent && IsSafe(jump)) return jump.Move;
            }
            return options[0].Move;

            // The stone that wins the most games when both sides go on like the easy level. That level wins, blocks and builds
            // rows, and it is quick, so this says more about a position than any look at its lines. Null when nothing is safe.
            Move? Tried()
            {
                var candidates = options.Take(3 * TrialOptions).Where(IsSafe).Take(TrialOptions).ToList();
                var past = new List<Option>();
                foreach (var (timeline, board) in Threats.Past(state, side)) AddAll(past, timeline, board);
                candidates.AddRange(BestFirst(past).Take(EscapeOptions).Where(jump => jump.Next.ToMove == opponent && IsSafe(jump)).Take(TrialJumps));

                Move? best = null;
                var most = double.NegativeInfinity;
                for (var c = 0; c < candidates.Count; c++)
                {
                    var move = candidates[c].Move;
                    var won = -OrderMargin * c - (state.IsOld(move.Timeline, move.Board) ? JumpMargin : 0) - (move.Card != Card.None ? CardTrialMargin : 0);
                    for (var trial = 0; trial < Trials; trial++) won += Trial(candidates[c].Next);
                    if (won > most) (best, most) = (move, won);
                }
                return best;
            }

            double Trial(GameState at)
            {
                var both = new Bot(random.Next(), Level.Easy, stays: true);
                for (var stone = 0; stone < TrialStones && at.Result == GameResult.InProgress; stone++) at = at.TryApply(both.Choose(at)).State;
                return at.WinningLine == null ? 0.5 : at.WinningLine.Side == side ? 1 : 0;
            }

            bool IsSafe(Option option)
            {
                if (option.Next.ToMove != side)
                    return option.Next.ToMove != opponent || new StrikeSearch(StrikeBudget).Attack(option.Next, StrikeTurns) != Verdict.Win;

                // The turn goes on. This stone must leave the others a way to stop every win, also a win on a board that
                // going back has just made again.
                var tries = SafeTries;
                return Threats.Of(option.Next, opponent).Count == 0 || CanEndSafely(option.Next, side, ref tries);
            }

            void AddAll(List<Option> to, Timeline timeline, Board board)
            {
                for (var cells = timeline.FreeCells(board); cells.Any; cells = cells.WithoutFirst())
                    Add(to, new Move(timeline.Id, board.Number, cells.FirstCell()), double.NegativeInfinity);
            }

            void Add(List<Option> to, Move move, double moreThan)
            {
                var result = state.TryApply(move);
                if (result.Error != MoveError.None) return;
                var score = Score(result.State, side);
                if (score > moreThan) to.Add(new Option(move, result.State, score));
            }
        }

        /// <summary>
        /// False when no stone on this old board can make a line that is one stone short, with the timeline that going back
        /// there makes. Such a line needs three stones of the side in a row of five on the old board, or three stones side by
        /// side that were played on the timeline at the edge, which becomes the neighbour. Saves trying every cell of every
        /// old board.
        /// </summary>
        static bool CouldThreaten(Board old, Board edge, Side side)
        {
            var own = old.Of(side);
            var enemies = old.Of(side.Opponent());
            var played = edge.PlayedHere(side);
            var enemiesOfBoth = enemies | edge.Of(side.Opponent());
            var onOld = LineTable.CountFor(old.Radius);
            var count = LineTable.CountFor(Math.Max(old.Radius, edge.Radius));
            for (var l = 0; l < count; l++)
            {
                ref readonly var line = ref LineTable.Lines[l];
                if (l < onOld && !(line.All & enemies).Any && (line.All & own).Count() >= 3) return true;
                if (!(line.All & enemiesOfBoth).Any && (!line.First3.Without(played).Any || !line.Last3.Without(played).Any)) return true;
            }
            return false;
        }

        /// <summary>
        /// True when the side whose turn goes on can still end it without leaving a win at once. Every board to play gets one
        /// stone and their order does not matter, so the first board is tried with each cell that stops a threat there, and
        /// with one other cell. True as well when the tries run out, because then nothing is known.
        /// </summary>
        static bool CanEndSafely(GameState state, Side side, ref int tries)
        {
            if (state.ToMove == null) return true;
            if (state.ToMove != side) return Threats.WinningMove(state) == null;

            var timelines = state.Timelines;
            var present = state.PresentNumber!.Value;
            var first = 0;
            while (!IsToPlay(first)) first++;

            Bits stops = default;
            foreach (var threat in Threats.Of(state, side.Opponent()))
            {
                if (!Threats.IsReady(state, threat, 0, present + 1)) continue;
                if (threat.First == first || threat.Second == first) stops |= threat.Cells;
                // No stone can come to this line any more.
                else if (!IsToPlay(threat.First) && (threat.Second < 0 || !IsToPlay(threat.Second))) return false;
            }

            var timeline = timelines[first];
            var free = timeline.FreeCells(timeline.Latest);
            var cells = free & stops;
            var others = free.Without(stops);
            if (others.Any) cells |= Bits.At(others.FirstIndex());
            for (; cells.Any; cells = cells.WithoutFirst())
            {
                if (--tries < 0) return true;
                var next = state.TryApply(new Move(timeline.Id, present, cells.FirstCell()));
                if (next.Error == MoveError.None && CanEndSafely(next.State, side, ref tries)) return true;
            }
            return false;

            bool IsToPlay(int index) => timelines[index].IsOpen && timelines[index].Latest.Number == present;
        }

        /// <summary>
        /// The first move of a forced win, or null. The search stops at the first win it finds, and that may begin with stones in
        /// a corner and three jumps. A person has to follow it, so this takes a win with as few jumps as possible, and in it the
        /// best plain stone that does not spoil it.
        /// </summary>
        static Move? Strike(GameState state, List<Option> plain)
        {
            var side = state.ToMove!.Value;
            if (Search(state.JumpsLeft(side)).Attack(state, StrikeTurns) != Verdict.Win) return null;

            var jumps = 0;
            var search = Search(jumps);
            while (search.Attack(state, StrikeTurns) != Verdict.Win) search = Search(++jumps);
            foreach (var option in plain.Take(PlainStones))
                if ((option.Next.ToMove == side ? Search(jumps).Attack(option.Next, StrikeTurns)
                    : Search(jumps).Hold(option.Next, side, StrikeTurns - 1)) == Verdict.Win) return option.Move;
            return search.FirstMove;

            StrikeSearch Search(int mostJumps) => new StrikeSearch(StrikeBudget, mostTimelines: state.Timelines.Count + mostJumps);
        }

        readonly struct Option
        {
            public readonly Move Move;
            public readonly GameState Next;
            public readonly double Score;

            public Option(Move move, GameState next, double score)
            {
                Move = move;
                Next = next;
                Score = score;
            }
        }

        // OrderBy keeps equal scores in their first order, so a game repeats exactly.
        static List<Option> BestFirst(List<Option> options) => options.OrderByDescending(o => o.Score).ToList();

        double Score(GameState state, Side side)
        {
            var opponent = side.Opponent();
            var score = Worth(state, side) - 1.1 * Worth(state, opponent);
            if (state.ToMove == opponent && Threats.WinningMove(state) != null) score -= OpponentWinsNext;
            // A little noise, so that games differ from each other.
            return score + (level == Level.Hard ? HardNoise : 1) * (Math.Abs(score) * 0.15 * (random.NextDouble() - 0.5) + 20 * random.NextDouble());
        }

        static double Worth(GameState state, Side side)
        {
            var worth = 0.0;
            var timelines = state.Timelines;
            for (var i = 0; i < timelines.Count; i++)
            {
                var board = timelines[i].Latest;
                var own = board.Of(side);
                var enemies = board.Of(side.Opponent());
                var count = LineTable.CountFor(board.Radius);
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if (!(line.All & enemies).Any) worth += LineWorth[line.All.Without(own).Count()];
                }
                if (i + 1 < timelines.Count) worth += 0.5 * WorthAcross(board, timelines[i + 1].Latest, side);
            }
            return worth;
        }

        static double WorthAcross(Board first, Board second, Side side)
        {
            var ownFirst = first.PlayedHere(side);
            var ownSecond = second.PlayedHere(side);
            if (!ownFirst.Any || !ownSecond.Any) return 0;

            var inheritedFirst = first.Of(side).Without(ownFirst);
            var inheritedSecond = second.Of(side).Without(ownSecond);
            var enemies = first.Of(side.Opponent()) | second.Of(side.Opponent());
            var count = LineTable.CountFor(Math.Max(first.Radius, second.Radius));
            var worth = 0.0;
            for (var l = 0; l < count; l++)
            {
                ref readonly var line = ref LineTable.Lines[l];
                if ((line.All & enemies).Any) continue;
                AddSplit(line.First3, line.Last2);
                AddSplit(line.First2, line.Last3);
                AddSplit(line.Last3, line.First2);
                AddSplit(line.Last2, line.First3);
            }
            return worth;

            void AddSplit(Bits onFirst, Bits onSecond)
            {
                if ((onFirst & inheritedFirst).Any || (onSecond & inheritedSecond).Any) return;
                worth += LineWorth[onFirst.Without(ownFirst).Count() + onSecond.Without(ownSecond).Count()];
            }
        }
    }
}
