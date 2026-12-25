using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>Games that begin with two timelines, as the full game does.</summary>
    [Parallelizable(ParallelScope.All)]
    public class TwoTimelinesTests
    {
        static readonly GameSetup Two = GameSetup.Default;

        static GameState Play(string moves) => TestGame.Play(GameState.Start(Two), moves.Split(','));

        [Test]
        public void Start_HasTwoEmptyBoards_AndXPlaysBoth()
        {
            var state = GameState.Start(Two);
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(state.Timelines.Select(t => (t.Id, t.FirstNumber, t.Latest.Stones.Count())), Is.EqualTo(new[] { (0, 0, 0), (1, 0, 0) }));

            state = TestGame.Play(state, "1 0 0 0");
            Assert.That((state.ToMove, state.PlayableTimelines), Is.EqualTo((Side.X, new[] { 0 })));
            state = TestGame.Play(state, "0 0 0 0");
            Assert.That((state.ToMove, state.PlayableTimelines), Is.EqualTo((Side.O, new[] { 0, 1 })));
        }

        [Test]
        public void TheFullGame_HasTwo_AndTheLessonHasOne() =>
            Assert.That((GameSetup.Default.Timelines, Lesson.Setup.Timelines), Is.EqualTo((2, 1)));

        [Test]
        public void StonesOnBothFirstTimelines_CountForARowOverThem()
        {
            var state = Play("0 0 -2 0, 1 0 1 0, 0 1 -3 3, 1 1 -3 3, 0 2 -1 0, 1 2 2 0, 0 3 3 3, 1 3 3 3, 0 4 0 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(state.WinningLine!.IsCross);
        }

        [Test]
        public void Jumps_MakeTimelinesOutsideTheFirstTwo()
        {
            var opened = Play("0 0 0 0, 1 0 0 0, 0 1 1 1, 1 1 1 1");
            var byX = TestGame.Play(opened, "0 0 2 2");
            Assert.That(TestGame.Ids(byX), Is.EqualTo(new[] { 0, 1, 2 }));
            var byO = TestGame.Play(TestGame.Play(opened, "0 2 1 0", "1 2 1 0"), "1 1 2 2");
            Assert.That(TestGame.Ids(byO), Is.EqualTo(new[] { -1, 0, 1 }));
        }

        [TestCase(0)]
        [TestCase(4)]
        public void OtherNumbers_AreRefused(int timelines) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSetup(new PlayerSetup(6, 1, 1), new PlayerSetup(6, 1, 1), timelines));

        [Test]
        public void Record_SaysThatThereAreTwo()
        {
            const string Text = "caro5d 1\nX 6 1 1\nO 6 1 1\ntimelines 2\n0 0 0 0\n1 0 1 0\nend\n";
            var state = Play("0 0 0 0, 1 0 1 0");
            Assert.That(GameRecord.Write(state), Is.EqualTo(Text));
            Assert.That(TestGame.Dump(GameRecord.Read(Text)), Is.EqualTo(TestGame.Dump(state)));
            for (var length = 0; length < Text.TrimEnd().Length; length++)
                Assert.That(() => GameRecord.Read(Text.Substring(0, length)), Throws.TypeOf<FormatException>().With.Message.StartsWith("Line "));
        }

        [TestCase("timelines 4")]
        [TestCase("timelines")]
        [TestCase("timelines two")]
        [TestCase("timelines 2 2")]
        [TestCase("timelines-2")]
        public void Record_WithABadNumber_IsRefused(string line)
        {
            var error = Assert.Throws<FormatException>(() => GameRecord.Read($"caro5d 1\nX 6 1 1\nO 6 1 1\n{line}\nend\n"));
            Assert.That(error!.Message, Does.StartWith("Line 4: "));
        }

        [Test]
        public void Table_KnowsHowTheBoardsOfBothTimelinesWereTurned()
        {
            var table = new Table(Play("0 0 0 0, 1 0 1 0 rot90"));
            Assert.That(table.AxesOf(1, 0), Is.EqualTo(Axes.Straight));
            Assert.That(table.AxesOf(1, 1), Is.EqualTo(Axes.Straight.After(Card.Rotate90)));
            Assert.That(table.AxesOf(0, 1), Is.EqualTo(Axes.Straight));
        }

        /// <summary>With one timeline the first fourteen turns are plain caro on a small board, and somebody new sees nothing of the game.</summary>
        [Test]
        public void TheFirstGame_HasTwoTimelinesAndNoCards()
        {
            var first = GameSetup.First;
            Assert.That(first.Timelines, Is.EqualTo(2));
            foreach (var hand in new[] { first.X, first.O })
                Assert.That((hand.Energy, hand.ExpandCards, hand.RotateCards), Is.EqualTo((6, 0, 0)));
        }

        /// <summary>Whole games of the bot, so that every helper has seen such games.</summary>
        [Test]
        public void HelpersAndBot_ManageWholeGames([Range(0, 5)] int seed)
        {
            var (bot, state) = (new Bot(seed), GameState.Start(Two));
            while (state.Result == GameResult.InProgress)
            {
                foreach (var side in new[] { Side.X, Side.O })
                {
                    var lab = Threats.Of(state, side).Where(t => Threats.IsReady(state, t, 0, state.PresentNumber!.Value + 1)).ToList();
                    if (NearWins.Of(state, side).Count > 0) Assert.That(lab, Is.Not.Empty, GameRecord.Write(state));
                }
                Assert.That(() => (Texts.Chance(state), Texts.Danger(state), Overlay.Of(state).Count, new Table(state).Arrows.Count), Throws.Nothing);
                state = TestGame.Play(state, bot.Choose(state).ToString());
            }
        }
    }
}
