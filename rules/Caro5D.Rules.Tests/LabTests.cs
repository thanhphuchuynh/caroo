using System;
using System.IO;
using System.Linq;
using Caro5D.Lab;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class LabTests
    {
        static readonly GameState Fork = TestGame.PlayWith("0,0,0", "0,0,0", TestGame.Fork);

        [Test]
        public void Openings_FindAWinThatStartsQuietly()
        {
            var found = Openings.Attack(Fork, quiet: 1, turns: 2, budgetPerJob: 1_000_000, threads: 4);
            Assert.That(found.Verdict, Is.EqualTo(Verdict.Win));
            Assert.That(found.FirstMove!.ToString(), Is.EqualTo("0 8 0 0"));

            Assert.That(Openings.Attack(Fork, quiet: 0, turns: 2, budgetPerJob: 1_000_000, threads: 4).Verdict, Is.EqualTo(Verdict.No));
        }

        [Test]
        public void Openings_SayWhenTheBudgetRanOut() =>
            Assert.That(Openings.Attack(Fork, quiet: 1, turns: 2, budgetPerJob: 10, threads: 4).Verdict, Is.EqualTo(Verdict.OutOfBudget));

        [Test]
        public void Openings_DoNotDependOnThreads()
        {
            var start = TestGame.PlayWith("6,1,1", "6,1,1", "0 0 0 0, 0 1 1 0");
            var one = Openings.Attack(start, quiet: 1, turns: 2, budgetPerJob: 1_000_000, threads: 1);
            var four = Openings.Attack(start, quiet: 1, turns: 2, budgetPerJob: 1_000_000, threads: 4);
            Assert.That(one.Verdict, Is.EqualTo(Verdict.No));
            Assert.That((four.Verdict, four.Used), Is.EqualTo((one.Verdict, one.Used)));
        }

        [Test]
        public void Play_DoesNotDependOnThreads()
        {
            string[] Histories(int threads) =>
                Match.Play(TestGame.TwoTimelinesOneJump, 6, threads).Select(g => string.Join(", ", g.History)).ToArray();

            var one = Histories(1);
            Assert.That(Histories(4), Is.EqualTo(one));
            Assert.That(one.Distinct().Count(), Is.EqualTo(6), "every seed plays its own game");
        }

        [Test]
        public void Summary_CountsGames()
        {
            var games = new[]
            {
                TestGame.Play("0 0 -2 0 expand", "0 1 -3 3", "0 2 -1 0", "0 3 -1 3", "0 4 0 0", "0 5 1 3", "0 6 1 0", "0 7 3 3", "0 8 2 0"),
                TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Trick + "1 3 3 3, 0 4 2 0, 1 4 -1 0"),
                TestGame.Play(WinTests.FullBoardMoves()),
            };
            Assert.That(Match.Summary(games), Is.EqualTo(
                "X 6,1,1 | O 6,1,1 | 3 games | X 67% O 0% draw 33% | cross 50% of wins | " +
                "moves: median 9, shortest tenth 8, longest 49 | timelines 1.3 | used jump 33% expand 33% rotate 0%"));
            Assert.That(Match.Summary(new[] { games[2] }), Does.Contain("cross 0% of wins"), "no win at all");
        }

        [Test]
        public void Duel_DoesNotDependOnThreads() =>
            Assert.That(Match.Duel(TestGame.TwoTimelinesOneJump, Level.Normal, Level.Easy, 3, 4).Summary,
                Is.EqualTo(Match.Duel(TestGame.TwoTimelinesOneJump, Level.Normal, Level.Easy, 3, 1).Summary));

        [Test]
        public void Duel_PlaysBothColours()
        {
            var duel = Match.Duel(TestGame.TwoTimelinesOneJump, Level.Easy, Level.Easy, 4, 2);
            Assert.That(duel.Turns.Count, Is.EqualTo(8));
            Assert.That(duel.Summary, Does.StartWith("Easy vs Easy | 8 games | A wins "));
        }

        /// <summary>
        /// Every level is clearly harder than the one before, in the game as people play it. Looking for wins further ahead
        /// did not make the hard level stronger, playing promising stones to the end did. Hard wins three of four games against
        /// Normal: with stones on the board from the start some games are half decided before the first move.
        /// </summary>
        [TestCase(Level.Normal, Level.Easy, 30)]
        [TestCase(Level.Hard, Level.Normal, 24)]
        public void EveryLevel_IsHarderThanTheOneBefore(Level level, Level before, int wins)
        {
            var duel = Match.Duel(GameSetup.Default, level, before, 20, 5);
            Assert.That(duel.WonByA, Is.GreaterThanOrEqualTo(wins), duel.Summary);
        }

        /// <summary>After a few jumps a turn has five or six boards. There are many ways to share out the stones, and one of them holds.</summary>
        [Test]
        public void Normal_RarelyLosesWithABlockAtHand() =>
            Assert.That(Match.Duel(TestGame.TwoTimelinesOneJump, Level.Normal, Level.Normal, 12, 4).LostWithABlockAtHand, Is.LessThanOrEqualTo(1));

        [Test]
        public void Mining_FindsOnlyPositionsThatFitTheGroup([Values(PuzzleGroup.Join, PuzzleGroup.Force)] PuzzleGroup group)
        {
            var found = Mine.Candidates(group, 40, 4);
            Assert.That(found, Is.Not.Empty);
            foreach (var candidate in found)
            {
                Assert.That(Puzzles.Fits(group, candidate.Start), GameRecord.Write(candidate.Start));
                Assert.That(candidate.Start.Timelines.Sum(t => t.Latest.Stones.Count()), Is.InRange(6, 16));
                Assert.That(candidate.Ways, Is.GreaterThan(0));
            }
            Assert.That(found.Select(c => c.Ways), Is.Ordered.Ascending, "the ones with the fewest right first stones come first");
        }

        [TestCase("puzzles 0 join")]
        [TestCase("puzzles 5 dance")]
        [TestCase("puzzles 5")]
        public void Mining_WithWrongArguments_ShowsTheUsage(string arguments) =>
            Assert.That(Lab.Program.Main(arguments.Split(' ')), Is.EqualTo(2));

        [Test]
        public void Sounds_AreWrittenAsFilesToListenTo()
        {
            var folder = Path.Combine(Path.GetTempPath(), "caro5d-sounds-" + Guid.NewGuid());
            try
            {
                Assert.That(Lab.Program.Main(new[] { "sounds", folder }), Is.EqualTo(0));
                var files = Directory.GetFiles(folder, "*.wav");
                Assert.That(files.Length, Is.EqualTo(Enum.GetValues(typeof(Sound)).Length));
                foreach (var file in files) Assert.That(File.ReadAllBytes(file).Take(4), Is.EqualTo(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test, NonParallelizable]
        public void Record_PrintsAWholeGame()
        {
            var console = Console.Out;
            var printed = new StringWriter();
            Console.SetOut(printed);
            try
            {
                Assert.That(Lab.Program.Main(new[] { "record", "3", "6,1,1", "5,0,1" }), Is.EqualTo(0));
            }
            finally
            {
                Console.SetOut(console);
            }

            var game = GameRecord.Read(printed.ToString());
            Assert.That(game.Result, Is.Not.EqualTo(GameResult.InProgress));
            Assert.That((game.Setup.O.Jumps, game.Setup.O.ExpandCards, game.Setup.O.RotateCards), Is.EqualTo((5, 0, 1)));
            Assert.That(GameRecord.Write(game), Is.EqualTo(printed.ToString()));
        }

        [TestCase("")]
        [TestCase("dance")]
        [TestCase("play x")]
        [TestCase("play 0 6,1,1 6,1,1")]
        [TestCase("play 5 9,9,9 6,1,1")]
        [TestCase("play 5 6,1 6,1,1")]
        [TestCase("record")]
        [TestCase("record x 6,1,1 6,1,1")]
        [TestCase("record -1 6,1,1 6,1,1")]
        [TestCase("record 3 6,1,1 6,1")]
        [TestCase("record 3 6,1,1 6,1,1 3")]
        [TestCase("play 3 6,1,1 6,1,1 x")]
        [TestCase("duel 0 normal easy")]
        [TestCase("duel 4 normal king")]
        [TestCase("duel 4 normal")]
        [TestCase("duel 4 normal easy 3")]
        [TestCase("openings 1")]
        [TestCase("openings -1 2 6,1,1 6,1,1")]
        [TestCase("openings 1 two 6,1,1 6,1,1")]
        [TestCase("run")]
        [TestCase("run 0 normal")]
        [TestCase("run 3 king")]
        [TestCase("run 3 normal second")]
        [TestCase("run 3 normal first first")]
        [TestCase("run-with battery 3")]
        [TestCase("run-with pencil 3 normal")]
        [TestCase("run-with battery 0 normal")]
        [TestCase("run-with battery 3 king")]
        public void BadArguments_PrintUsage(string arguments) =>
            Assert.That(Lab.Program.Main(arguments.Split(' ')), Is.EqualTo(2));
    }
}
