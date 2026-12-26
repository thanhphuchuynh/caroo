using System;
using System.Diagnostics;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What the Magnifier shows: the stones of a win by force, or a turn that holds, or what the hard level would play.</summary>
    [Parallelizable(ParallelScope.All)]
    public class AdviceTests
    {
        const long Plenty = 10_000_000;

        static readonly PlayerSetup Hand = new PlayerSetup(6, 1, 1);
        static readonly PlayerSetup Nothing = new PlayerSetup(0, 0, 0);

        /// <summary>Two boards from the start. X has three in a row with both ends free on timeline 0, and X moves next.</summary>
        static readonly string[] OpenThreeOfTwoBoards =
        {
            "0 0 0 0", "1 0 -3 -3", "0 1 -3 -3", "1 1 3 3", "0 2 1 0", "1 2 3 -3", "0 3 3 -3", "1 3 -3 3", "0 4 -1 0", "1 4 0 3", "0 5 -3 3", "1 5 0 -3",
        };

        /// <summary>X took the fork: two open threes at once. O is to move, and nobody has jumps or cards.</summary>
        static GameState ForkTaken => TestGame.PlayWith("0,0,0", "0,0,0", TestGame.Fork + ", 0 8 0 0");

        /// <summary>The advice for this game and the game after its stones. All advice is a whole turn of legal stones.</summary>
        static (Advice Advice, GameState After) Ask(GameState state)
        {
            var watch = Stopwatch.StartNew();
            var advice = Advice.For(state);
            TestContext.Out.WriteLine($"{advice.Kind} in {watch.ElapsedMilliseconds} ms: {string.Join(", ", advice.Moves)}");

            Assert.That(advice.Moves, Is.Not.Empty);
            var after = TestGame.Play(state, advice.Moves.Select(m => m.ToString()).ToArray());
            Assert.That(after.ToMove, Is.Not.EqualTo(state.ToMove), "the turn is over");
            return (advice, after);
        }

        [Test]
        public void AnOpenThree_WinsByForce()
        {
            var (advice, after) = Ask(TestGame.Play(TestGame.OpenThree.Split(',')));
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Wins));
            Assert.That(after.Result == GameResult.XWins || new StrikeSearch(Plenty).Hold(after, Side.X, 1) == Verdict.Win, "O cannot stop it");
        }

        [Test]
        public void AWinAtOnce_IsOneStone()
        {
            var (advice, after) = Ask(TestGame.Play((TestGame.FourToBlock + ", 0 7 -3 -3").Split(',')));
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Wins));
            Assert.That(advice.Moves.Select(m => m.ToString()), Is.EqualTo(new[] { "0 8 3 0" }));
            Assert.That(after.Result, Is.EqualTo(GameResult.XWins));
        }

        [Test]
        public void WithTwoBoardsToPlay_AWinByForce_IsAStoneForEach()
        {
            var (advice, after) = Ask(TestGame.Play(GameState.Start(new GameSetup(Nothing, Nothing, 2)), OpenThreeOfTwoBoards));
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Wins));
            Assert.That(advice.Moves.Select(m => m.Timeline), Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(new StrikeSearch(Plenty).Hold(after, Side.X, 1), Is.EqualTo(Verdict.Win), "O cannot stop it");
        }

        /// <summary>
        /// From a game between the bots. X has five boards to play, jumps left, and a win by force. The first one that the search
        /// finds puts four stones in a corner and goes back in time three times.
        /// </summary>
        const string FiveBoardsAndAWin =
            "0 0 1 0, 1 0 1 1, 1 1 1 0, 0 1 0 0, 1 2 -1 1, 0 2 -2 1, 1 3 0 1, 0 3 0 -1, 0 4 0 1, 1 4 -1 2 rot270, 1 5 0 1, 0 5 -1 -1, " +
            "0 6 1 1, 1 6 0 0, 0 7 1 -1, 1 1 2 -1, -1 2 1 -1, -1 3 -1 2 rot90, -1 4 -1 -1, -1 5 0 1, -1 6 -1 0, -1 7 -1 2, -1 5 -1 0, " +
            "-2 6 0 1, -2 7 -2 1, 1 5 0 0, -3 6 0 1, -3 7 -1 0, 1 7 -1 2";

        [Test]
        public void AWinByForce_IsOneThatAPersonCanFollow()
        {
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), FiveBoardsAndAWin.Split(','));
            Assert.That((state.PlayableTimelines.Count, state.JumpsLeft(Side.X)), Is.EqualTo((5, 6)));

            var (advice, after) = Ask(state);
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Wins));
            Assert.That(after.Timelines, Has.Count.EqualTo(state.Timelines.Count), "nobody goes back in time for it");
            Assert.That(advice.Moves.Select(m => m.Timeline), Is.EquivalentTo(state.PlayableTimelines), "a stone for each board");
            Assert.That(advice.Moves.Select(m => m.Card), Has.All.EqualTo(Card.None));
            Assert.That(new StrikeSearch(Plenty).Hold(after, Side.X, 1), Is.EqualTo(Verdict.Win), "O cannot stop it");
        }

        /// <summary>
        /// From another game between the bots, X to move with two boards. There is a win by force, with a stone that goes back in
        /// time. The hard level does not find it, and the stone it would play gives the win away.
        /// </summary>
        const string AWinTheHardLevelMisses = "1 0 0 1, 0 0 -1 1, 1 1 -1 1, 0 1 0 0, 1 2 0 0, 0 2 -1 0, 0 3 -1 -1, 1 3 0 -1, 0 4 -2 -1, 1 4 1 2, 1 5 -1 0, 0 5 1 1";

        [Test]
        public void AWinThatTheHardLevelMisses_IsShownAllTheSame()
        {
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), AWinTheHardLevelMisses.Split(','));
            var (advice, after) = Ask(state);
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Wins));
            Assert.That(advice.Moves[0].ToString(), Is.Not.EqualTo(new Bot(state.History.Count, Level.Hard).Choose(state).ToString()));
            Assert.That(new StrikeSearch(Plenty).Hold(after, Side.X, 1), Is.EqualTo(Verdict.Win), "O cannot stop it");
        }

        [Test]
        public void ARowThatMustBeStopped_IsStopped()
        {
            var (advice, after) = Ask(TestGame.Play(TestGame.FourToBlock.Split(',')));
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Holds));
            Assert.That(advice.Moves.Select(m => m.ToString()), Is.EqualTo(new[] { "0 7 3 0" }), "the free end of the row");
            Assert.That(new StrikeSearch(Plenty).Attack(after, 2), Is.EqualTo(Verdict.No), "X has no win by force within two turns");
        }

        [Test]
        public void OnTheEmptyBoard_NothingWins_AndEveryBoardGetsAStone([Values(1, 2)] int timelines)
        {
            var (advice, after) = Ask(GameState.Start(new GameSetup(Hand, Hand, timelines)));
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Holds));
            Assert.That(advice.Moves.Select(m => m.Timeline), Is.EquivalentTo(Enumerable.Range(0, timelines)));
            Assert.That(after.ToMove, Is.EqualTo(Side.O));
        }

        [Test]
        public void TheLastStoneOfAGameThatNobodyWins_Holds()
        {
            var moves = WinTests.FullBoardMoves();
            var (advice, after) = Ask(TestGame.PlayWith("0,0,0", "0,0,0", string.Join(",", moves.Take(moves.Length - 1))));
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Holds));
            Assert.That(advice.Moves.Select(m => m.ToString()), Is.EqualTo(new[] { moves[moves.Length - 1] }));
            Assert.That(after.Result, Is.EqualTo(GameResult.Draw));
        }

        [Test]
        public void WhenEveryStoneLoses_ItIsNotSure_AndShowsWhatTheHardLevelPlays()
        {
            var state = ForkTaken;
            foreach (var move in state.LegalMoves())
                Assert.That(new StrikeSearch(Plenty).Attack(TestGame.Play(state, move.ToString()), 2), Is.EqualTo(Verdict.Win), $"lost after {move}");

            var (advice, _) = Ask(state);
            Assert.That(advice.Kind, Is.EqualTo(AdviceKind.Unsure));
            Assert.That(advice.Moves.Select(m => m.ToString()), Is.EqualTo(new[] { new Bot(state.History.Count, Level.Hard).Choose(state).ToString() }));
        }

        [Test]
        public void TheSameGame_GetsTheSameAdvice()
        {
            var games = new[]
            {
                GameState.Start(TestGame.TwoTimelines), TestGame.Play(TestGame.OpenThree.Split(',')), TestGame.Play(TestGame.FourToBlock.Split(',')), ForkTaken,
                TestGame.Play(GameState.Start(TestGame.TwoTimelines), OpenThreeOfTwoBoards),
            };
            foreach (var game in games)
            {
                var (first, second) = (Advice.For(game), Advice.For(game));
                Assert.That((second.Kind, string.Join(", ", second.Moves)), Is.EqualTo((first.Kind, string.Join(", ", first.Moves))));
            }
        }

        [Test]
        public void InTheMiddleOfATurn_TheAdviceIsTheRestOfIt()
        {
            var start = TestGame.Play(GameState.Start(new GameSetup(Nothing, Nothing, 2)), OpenThreeOfTwoBoards);
            var whole = Advice.For(start);
            var (rest, _) = Ask(TestGame.Play(start, whole.Moves[0].ToString()));
            Assert.That(rest.Kind, Is.EqualTo(AdviceKind.Wins));
            Assert.That(rest.Moves.Select(m => m.ToString()), Is.EqualTo(new[] { whole.Moves[1].ToString() }));

            var (other, _) = Ask(TestGame.Play(GameState.Start(TestGame.TwoTimelines), "0 0 0 0"));
            Assert.That(other.Kind, Is.EqualTo(AdviceKind.Holds));
            Assert.That(other.Moves.Select(m => m.Timeline), Is.EqualTo(new[] { 1 }));
        }

        /// <summary>
        /// Whole games between the bots as people play them, asked at every turn: with cards, with boards to go back to, and
        /// with the two or three boards that this makes. The budget is small, so that it is quick. That another turn holds
        /// where the one of the hard level does not has become rare, so no game is asked for it.
        /// </summary>
        [Test]
        public void InAWholeGame_AllAdvice_IsWhatItSays([Range(0, 3)] int seed)
        {
            const long budget = 60_000;
            var (x, o) = (new Bot(seed), new Bot(seed + 50));
            var (wins, holds, others, unsure) = (0, 0, 0, 0);
            Side? mover = null;
            for (var state = GameState.Start(GameSetup.Default); state.Result == GameResult.InProgress;
                state = state.TryApply((state.ToMove == Side.X ? x : o).Choose(state)).State)
            {
                var side = state.ToMove!.Value;
                if (side == mover) continue;
                mover = side;

                var advice = Advice.For(state, budget);
                var said = $"{advice.Kind}: {string.Join(", ", advice.Moves)}\n{GameRecord.Write(state)}";
                Assert.That(advice.Moves, Is.Not.Empty, said);
                var after = TestGame.Play(state, advice.Moves.Select(m => m.ToString()).ToArray());
                Assert.That(after.ToMove, Is.Not.EqualTo(side), said);

                var isOfHardLevel = advice.Moves[0].ToString() == new Bot(state.History.Count, Level.Hard).Choose(state).ToString();
                if (advice.Kind == AdviceKind.Wins)
                {
                    wins++;
                    Assert.That(after.WinningLine?.Side == side || new StrikeSearch(Plenty).Hold(after, side, 1) == Verdict.Win, said);
                }
                else if (advice.Kind == AdviceKind.Holds)
                {
                    if (isOfHardLevel) holds++;
                    else others++;
                    Assert.That(after.ToMove == null || new StrikeSearch(budget).Attack(after, 2) == Verdict.No, said);
                }
                else
                {
                    unsure++;
                    Assert.That(isOfHardLevel, said);
                }
            }
            TestContext.Out.WriteLine($"{wins} win, {holds} hold with the turn of the hard level and {others} with another, {unsure} unsure");
            Assert.That(new[] { wins, holds }, Has.All.GreaterThan(0));
        }

        [Test]
        public void WhenNobodyIsToMove_ThereIsNothingToAdvise() =>
            Assert.Throws<ArgumentException>(() => Advice.For(TestGame.Play((TestGame.FourToBlock + ", 0 7 -3 -3, 0 8 3 0").Split(','))));

        static Advice Of(AdviceKind kind, params string[] moves) => new Advice(kind, moves.Select(Move.Parse).ToArray());

        [Test]
        public void EveryKindOfAdvice_SaysWhatItIs() =>
            Assert.That(new[]
            {
                Texts.Of(Of(AdviceKind.Wins, "0 6 2 0")), Texts.Of(Of(AdviceKind.Wins, "0 6 2 0", "1 6 0 0")),
                Texts.Of(Of(AdviceKind.Holds, "0 7 3 0")), Texts.Of(Of(AdviceKind.Unsure, "0 9 1 1")),
            }, Is.EqualTo(new[]
            {
                "This stone wins by force.", "These stones win by force.",
                "This holds: after it nothing can be forced against you.", "Nothing is certain here. This is what the hard level would play.",
            }));

        [Test]
        public void AStoneWithACard_NamesTheCard()
        {
            Assert.That(Texts.Of(Of(AdviceKind.Wins, "0 6 2 0 expand")), Is.EqualTo("This stone wins by force. Play it with the card Expand."));
            // Several stones, and more than one card: every card is named with the timeline of its stone.
            Assert.That(Texts.Of(Of(AdviceKind.Holds, "0 6 2 0", "1 6 0 0 rot90", "2 6 0 0 expand")),
                Is.EqualTo("This holds: after it nothing can be forced against you. On timeline +1: Rotate 90°. On timeline +2: Expand."));
            Assert.That(Texts.Of(Of(AdviceKind.Wins, "0 6 2 0 expand", "1 6 0 0")), Is.EqualTo("These stones win by force. On timeline 0: Expand."));
        }

        [Test]
        public void TheEraser_SaysThatItIsUsedUp() =>
            Assert.That(Texts.Erased, Is.EqualTo("Your last turn is taken back. The eraser is used up."));
    }

    /// <summary>The same texts in Vietnamese. Nothing else runs at the same time, because the language is the same for everybody.</summary>
    [NonParallelizable]
    public class VietnameseAdviceTests
    {
        [OneTimeSetUp]
        public void SpeakVietnamese() => Texts.Language = Language.Vietnamese;

        [OneTimeTearDown]
        public void SpeakEnglishAgain() => Texts.Language = Language.English;

        static Advice Of(AdviceKind kind, params string[] moves) => new Advice(kind, moves.Select(Move.Parse).ToArray());

        [Test]
        public void EveryKindOfAdvice_SaysWhatItIs() =>
            Assert.That(new[]
            {
                Texts.Of(Of(AdviceKind.Wins, "0 6 2 0")), Texts.Of(Of(AdviceKind.Wins, "0 6 2 0", "1 6 0 0")),
                Texts.Of(Of(AdviceKind.Holds, "0 7 3 0")), Texts.Of(Of(AdviceKind.Unsure, "0 9 1 1")),
            }, Is.EqualTo(new[]
            {
                "Quân này thắng chắc.", "Các quân này thắng chắc.",
                "Đi thế này thì giữ được: sau đó không ai ép được bạn.", "Ở đây không có gì chắc. Mức khó sẽ đi thế này.",
            }));

        [Test]
        public void AStoneWithACard_NamesTheCard()
        {
            Assert.That(Texts.Of(Of(AdviceKind.Wins, "0 6 2 0 expand")), Is.EqualTo("Quân này thắng chắc. Đánh kèm thẻ Mở rộng."));
            Assert.That(Texts.Of(Of(AdviceKind.Holds, "0 6 2 0", "1 6 0 0 rot90", "2 6 0 0 expand")),
                Is.EqualTo("Đi thế này thì giữ được: sau đó không ai ép được bạn. Ở timeline +1: Xoay 90°. Ở timeline +2: Mở rộng."));
        }

        [Test]
        public void TheEraser_SaysThatItIsUsedUp() => Assert.That(Texts.Erased, Is.EqualTo("Đã xóa lượt vừa rồi. Cục tẩy đã dùng hết."));
    }
}
