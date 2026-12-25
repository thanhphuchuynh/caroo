using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class ThreatTests
    {
        /// <summary>Follows the winning moves until the turn ends.</summary>
        static GameState Finish(GameState state)
        {
            var side = state.ToMove;
            while (state.ToMove == side && Threats.WinningMove(state) is Move move) state = TestGame.Play(state, move.ToString());
            return state;
        }

        [Test]
        public void OneStoneOnEachBoard_WinsAcross()
        {
            var state = TestGame.PlayWith("6,0,0", "6,0,0", TestGame.Trick + "1 3 3 3");
            var end = Finish(state);
            Assert.That(end.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(end.WinningLine!.IsCross, Is.True);
            Assert.That(end.History.Count, Is.EqualTo(state.History.Count + 2));
        }

        [Test]
        public void EnemyStoneInTheLine_Stops()
        {
            var state = TestGame.PlayWith("6,0,0", "6,0,0", TestGame.Trick + "1 3 -1 0");
            Assert.That(state.ToMove, Is.EqualTo(Side.X));
            Assert.That(Threats.WinningMove(state), Is.Null);
        }

        [Test]
        public void MissedWin_IsFoundByJumping()
        {
            var state = TestGame.PlayWith("6,0,0", "6,0,0", TestGame.Missed);
            Assert.That(Threats.WinningMove(state)?.ToString(), Is.EqualTo("0 8 3 0"));
            Assert.That(Finish(state).Result, Is.EqualTo(GameResult.XWins));
            Assert.That(Threats.WinningMove(state, allowJumps: false), Is.Null);
            Assert.That(Threats.WinningMove(TestGame.PlayWith("0,0,0", "6,0,0", TestGame.Missed)), Is.Null, "no energy");
        }

        /// <summary>Four more stones after the win that X missed on board 8. Going back there is three turns now.</summary>
        const string MissedLongAgo = TestGame.Missed + ", 0 10 -3 0, 0 11 3 3, 0 12 3 -3, 0 13 -3 3";

        static GameState WithOneEnergy(bool flatJumps, string moves) =>
            TestGame.Play(GameState.Start(new GameSetup(new PlayerSetup(1, 0, 0, flatJumps), new PlayerSetup(1, 0, 0))), moves.Split(','));

        [Test]
        public void Past_AsksTheRulesWhatGoingBackCosts()
        {
            var state = WithOneEnergy(flatJumps: true, string.Join(",", TestGame.Ten));
            Assert.That(Threats.Past(state, Side.X).Select(p => p.Board.Number), Is.EqualTo(new[] { 8, 6, 4, 2, 0 }));
            Assert.That(Threats.Past(state, Side.O).Select(p => p.Board.Number), Is.EqualTo(new[] { 9 }), "O pays for every turn");
        }

        [Test]
        public void MissedWinLongAgo_IsFoundWithFlatJumps()
        {
            var state = WithOneEnergy(flatJumps: true, MissedLongAgo);
            Assert.That(Threats.WinningMove(state)?.ToString(), Is.EqualTo("0 8 3 0"));
            Assert.That(Finish(state).Result, Is.EqualTo(GameResult.XWins));
            Assert.That(new Bot(1).Choose(state).ToString(), Is.EqualTo("0 8 3 0"));
            Assert.That(Texts.Chance(state), Is.EqualTo("X can win now, back on board 8 of timeline 0"));
            Assert.That(Texts.Price(state, 0, 8), Is.EqualTo("1 energy"));

            var usual = WithOneEnergy(flatJumps: false, MissedLongAgo);
            Assert.That(Threats.WinningMove(usual), Is.Null);
            Assert.That(Texts.Chance(usual), Is.Empty);
            Assert.That(Texts.Price(usual, 0, 8), Is.EqualTo("costs 3, you have 1"));
        }

        /// <summary>Also with flat jumps for both sides: the search has to find the wins on old boards that only they put in reach.</summary>
        [Test]
        public void WinningMove_MatchesBruteForce([Values] bool flatJumps)
        {
            int wins = 0, onlyByJumping = 0, mixedSizes = 0;
            Parallel.For(0, 200, seed =>
            {
                var random = new Random(seed);
                var state = GameState.Start(new GameSetup(new PlayerSetup(6, 1, 1, flatJumps), new PlayerSetup(6, 1, 1, flatJumps)));
                while (state.Result == GameResult.InProgress)
                {
                    if (state.PlayableTimelines.Count <= 2)
                    {
                        var move = Threats.WinningMove(state);
                        if ((move != null) != RuleOracle.CanWinThisTurn(state))
                            Assert.Fail($"found {move?.ToString() ?? "nothing"} in\n{GameRecord.Write(state)}");
                        if (move != null)
                        {
                            Interlocked.Increment(ref wins);
                            if (Threats.WinningMove(state, allowJumps: false) == null) Interlocked.Increment(ref onlyByJumping);
                            if (state.Timelines.Select(t => t.Latest.Radius).Distinct().Count() > 1) Interlocked.Increment(ref mixedSizes);
                            Assert.That(Finish(state).WinningLine?.Side, Is.EqualTo(state.ToMove));
                        }
                    }
                    state = state.TryApply(RandomPlayTests.Pick(state, random)).State;
                }
            });

            // Guards against games that never reach the interesting positions.
            Assert.That(wins, Is.GreaterThan(50));
            Assert.That(onlyByJumping, Is.GreaterThan(5));
            Assert.That(mixedSizes, Is.GreaterThan(10));
        }
    }
}
