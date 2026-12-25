using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>The twelve puzzles, and what makes a position one of a group.</summary>
    public static class Puzzles
    {
        /// <summary>
        /// Found by the lab in games of the easy level against itself (<c>puzzles 2500 &lt;group&gt;</c>), then chosen by eye:
        /// few stones, one way to begin, and an idea that can be seen. O never has energy or cards, and X only what the
        /// puzzle is about.
        /// </summary>
        public static IReadOnlyList<Puzzle> All { get; } = new[]
        {
            // A row down both boards: one stone on each.
            Of(1, PuzzleGroup.Join, 2, (0, 0, 0), "0 0 -1 -1, 1 0 1 1, 0 1 0 0, 1 1 -1 0, 1 2 1 0, 0 2 1 -1, 0 3 -2 -2, 1 3 3 -2"),
            // The same on a diagonal, which is harder to see.
            Of(2, PuzzleGroup.Join, 2, (0, 0, 0), "0 0 -1 1, 1 0 -1 -1, 0 1 -1 -1, 1 1 -2 -2, 1 2 1 -1, 0 2 0 0, 0 3 -2 0, 1 3 3 -1"),
            // O has three in a row and wants an answer. There is no need: the row over both boards wins first.
            Of(3, PuzzleGroup.Join, 2, (0, 0, 0), "0 0 -1 1, 1 0 -1 -1, 1 1 -1 1, 0 1 1 1, 1 2 1 -1, 0 2 1 -1, 1 3 0 -1, 0 3 2 -1, "
                + "0 4 0 0, 1 4 1 2, 0 5 3 3, 1 5 0 1, 0 6 -1 0, 1 6 1 0, 1 7 1 1, 0 7 -2 1"),

            // Four in a row with both ends free cannot be stopped. One end of the three is closed already.
            Of(4, PuzzleGroup.Force, 1, (0, 0, 0), "0 0 -1 -1, 0 1 0 -3, 0 2 -1 1, 0 3 -1 -3, 0 4 -1 0, 0 5 1 -3"),
            // The stone that makes the four goes into the gap.
            Of(5, PuzzleGroup.Force, 1, (0, 0, 0), "0 0 -1 1, 0 1 -1 -1, 0 2 0 0, 0 3 1 -1, 0 4 0 1, 0 5 -1 -3, 0 6 0 -1, 0 7 0 -2, 0 8 2 1, 0 9 -3 -1"),
            // The four on one board is not enough: the stone on the other board has to stop two rows of O that cross both.
            Of(6, PuzzleGroup.Force, 2, (0, 0, 0), "0 0 1 2, 1 0 1 -1, 0 1 1 -1, 1 1 0 1, 1 2 0 0, 0 2 2 2, 0 3 -3 0, 1 3 -1 1, 0 4 0 2, 1 4 -3 3, 1 5 1 1, 0 5 -2 1"),

            // O has four with both ends free: this board is lost. One turn earlier it was not, and X can be first there.
            Of(7, PuzzleGroup.Past, 1, (1, 0, 0), "0 0 -1 0, 0 1 0 0, 0 2 0 1, 0 3 1 -1, 0 4 1 2, 0 5 -1 1, 0 6 -3 2, 0 7 -2 2"),
            // The same from the side: the stone that should have stopped O went one cell too far.
            Of(8, PuzzleGroup.Past, 1, (1, 0, 0), "0 0 3 2, 0 1 -1 1, 0 2 3 1, 0 3 -1 0, 0 4 3 0, 0 5 -1 -1, 0 6 -1 -3, 0 7 -1 2"),
            // O closed the diagonal two turns ago. Go back to before that, and take the cell.
            Of(9, PuzzleGroup.Past, 1, (2, 0, 0), "0 0 -1 -1, 0 1 0 -1, 0 2 0 0, 0 3 -3 3, 0 4 0 -2, 0 5 -2 2, 0 6 1 1, 0 7 -3 -3, 0 8 2 1, 0 9 2 2, 0 10 -1 1, 0 11 0 1"),

            // The row ends at the edge of the board. The card makes room behind it.
            Of(10, PuzzleGroup.Cards, 1, (0, 1, 0), "0 0 -1 0, 0 1 2 -2, 0 2 0 0, 0 3 2 0, 0 4 -2 0, 0 5 1 3"),
            // The same at the lower edge, with a gap, while O has three in a row of its own.
            Of(11, PuzzleGroup.Cards, 1, (0, 1, 0), "0 0 -2 3, 0 1 1 0, 0 2 -2 0, 0 3 1 1, 0 4 -2 1, 0 5 1 -1"),
            // Turning one board over lays its stones in a row with those of the other one.
            Of(12, PuzzleGroup.Cards, 2, (0, 0, 1), "0 0 0 0, 1 0 1 -1, 1 1 0 0, 0 1 -1 1, 1 2 1 0, 0 2 3 0, 0 3 2 2, 1 3 2 1, 0 4 -1 0, 1 4 2 3, 1 5 1 1, 0 5 0 1"),
        };

        static Puzzle Of(int number, PuzzleGroup group, int timelines, (int Energy, int Expand, int Rotate) x, string moves) =>
            new Puzzle(number, group, TurnsOf(group), new GameSetup(new PlayerSetup(x.Energy, x.Expand, x.Rotate), new PlayerSetup(0, 0, 0), timelines), moves);

        /// <summary>In how many turns the puzzles of a group are won.</summary>
        public static int TurnsOf(PuzzleGroup group) => group == PuzzleGroup.Join ? 1 : 2;

        /// <summary>
        /// True when X is to move and the position teaches what the group is about, against every answer that the rules allow:
        /// Join is won in this turn, and only by a row over two boards. Force is won in two turns and not in one, with
        /// no energy and no cards. Past is won in two turns with the energy, and not without going back. Cards is won in two
        /// turns with the card, and not without it.
        /// </summary>
        internal static bool Fits(PuzzleGroup group, GameState start)
        {
            if (start.ToMove != Side.X) return false;
            var (energy, cards) = (start.Energy(Side.X), start.ExpandCards(Side.X) + start.RotateCards(Side.X));
            if (group == PuzzleGroup.Join)
            {
                var present = start.PresentNumber!.Value;
                var ready = Threats.Of(start, Side.X).Where(t => Threats.IsReady(start, t, present, present)).ToList();
                return energy == 0 && cards == 0 && ready.Count > 0 && ready.All(t => t.Second >= 0);
            }

            if (Wins(start, 1) || !Wins(start, 2)) return false;
            return group == PuzzleGroup.Force ? energy == 0 && cards == 0
                : group == PuzzleGroup.Past ? energy > 0 && cards == 0 && !Wins(start, 2, start.Timelines.Count)
                : energy == 0 && cards > 0 && !Wins(Again(start, new PlayerSetup(0, 0, 0)), 2);
        }

        static bool Wins(GameState state, int turns, int mostTimelines = int.MaxValue) =>
            new StrikeSearch(PuzzleRun.Budget, Defence.Full, mostTimelines).Attack(state, turns) == Verdict.Win;

        /// <summary>The same game, but X began with another hand.</summary>
        static GameState Again(GameState game, PlayerSetup x) =>
            game.History.Aggregate(GameState.Start(new GameSetup(x, game.Setup.O, game.Setup.Timelines, game.Setup.Radius)), (state, move) => state.TryApply(move).State);
    }
}
