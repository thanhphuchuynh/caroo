using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Easy wins, blocks and builds rows, but it does not look ahead, never goes back in time and plays no cards.</summary>
    public enum Level { Easy, Normal }

    /// <summary>
    /// Plays by simple tactics: win, strike, block, build lines, and sometimes jump or play a card. It is the computer that
    /// people play against, and it compares rule variants, but it does not say how strong players would do. The same seed
    /// plays the same game.
    /// </summary>
    public sealed class Bot
    {
        const long StrikeBudget = 20_000;
        const int StrikeTurns = 2;
        const double JumpChance = 0.08;

        /// <summary>How many plain stones, the best ones first, are tried when there is a forced win.</summary>
        const int PlainStones = 8;

        /// <summary>How much better than the best plain move a card has to be. Cards do not come back.</summary>
        const double CardMargin = 150;
        const double OpponentWinsNext = 1e7;

        /// <summary>Worth of a line without enemy stones, by how many stones it still needs.</summary>
        static readonly double[] LineWorth = { 1e6, 900, 60, 8, 1, 0 };

        readonly Random random;
        readonly Level level;

        public Bot(int seed, Level level = Level.Normal) => (random, this.level) = (new Random(seed), level);

        public Move Choose(GameState state)
        {
            if (Threats.WinningMove(state, allowJumps: level != Level.Easy) is Move winning) return winning;

            var side = state.ToMove!.Value;
            var opponent = side.Opponent();
            var played = state.History.Count;
            var mayJump = level != Level.Easy && played >= 7 && random.NextDouble() < JumpChance;

            var plain = new List<Option>();
            foreach (var timeline in state.Timelines)
                if (state.PlayableTimelines.Contains(timeline.Id)) AddAll(plain, timeline, timeline.Latest);
            plain = BestFirst(plain);
            if (level == Level.Easy) return plain[0].Move;

            if (played >= 4 && Strike(state, plain) is Move strike) return strike;

            var options = new List<Option>();
            if (mayJump)
                foreach (var (timeline, board) in Threats.Past(state, side)) AddAll(options, timeline, board);
            options = options.Count > 0 ? BestFirst(options) : plain;

            if (played >= 5 && (state.ExpandCards(side) > 0 || state.RotateCards(side) > 0))
            {
                var enough = options[0].Score + CardMargin;
                foreach (var without in options.Take(6).ToList())
                    for (var card = Card.Expand; card <= Card.FlipAntiDiagonal; card++)
                        Add(options, new Move(without.Move.Timeline, without.Move.Board, without.Move.Cell, card), enough);
                options = BestFirst(options);
            }

            foreach (var option in options.Take(4))
                if (option.Next.ToMove != opponent
                    || new StrikeSearch(StrikeBudget).Attack(option.Next, StrikeTurns) != Verdict.Win) return option.Move;
            return options[0].Move;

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
        /// The first move of a forced win, or null. The search stops at the first win it finds, and that may begin with stones in
        /// a corner and three jumps. A person has to follow it, so this takes a win with as few jumps as possible, and in it the
        /// best plain stone that does not spoil it.
        /// </summary>
        static Move? Strike(GameState state, List<Option> plain)
        {
            var side = state.ToMove!.Value;
            if (Search(state.Energy(side)).Attack(state, StrikeTurns) != Verdict.Win) return null;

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
            return score + Math.Abs(score) * 0.15 * (random.NextDouble() - 0.5) + 20 * random.NextDouble();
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
