using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>
    /// Going back in time as often as wanted. A time machine cannot go back to before its last journey, and a side has only
    /// one timeline of its own that still belongs to the game: the one before it has drifted away.
    /// </summary>
    public class TimeMachineTests
    {
        /// <summary>X went back to board 4 and both played on there, until both timelines are due again.</summary>
        internal static readonly string[] Once = TestGame.Ten.Concat(new[] { "0 4 3 0", "1 5 3 1", "1 6 3 -1", "1 7 3 2", "1 8 -2 3", "1 9 -2 -3" }).ToArray();

        static MoveError Try(GameState state, string move) => state.TryApply(Move.Parse(move)).Error;

        static int[] Ids(GameState state) => state.Timelines.Select(t => t.Id).ToArray();

        [Test]
        public void TheFirstJump_GoesAnywhere()
        {
            var state = TestGame.Play(TestGame.Ten);
            Assert.That(new[] { "0 0 2 1", "0 2 2 1", "0 8 2 1" }.Select(m => Try(state, m)), Is.All.EqualTo(MoveError.None));
        }

        [Test]
        public void TheNextJump_GoesOnlyToBoardsThatCameAfterIt()
        {
            var state = TestGame.Play(Once);
            Assert.That(state.ToMove, Is.EqualTo(Side.X));
            Assert.That(new[] { "0 0 2 1", "0 4 2 1", "0 8 2 1" }.Select(m => Try(state, m)), Is.All.EqualTo(MoveError.BeforeLastJump));
            Assert.That(new[] { "1 6 2 1", "1 8 2 1" }.Select(m => Try(state, m)), Is.All.EqualTo(MoveError.None));
        }

        [Test]
        public void EachSide_HasItsOwnMachine()
        {
            var state = TestGame.Play(Once.Take(11).ToArray());
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(new[] { "0 1 2 1", "0 7 2 1" }.Select(m => Try(state, m)), Is.All.EqualTo(MoveError.None));
        }

        [Test]
        public void ASecondTimelineOfOneSide_LetsTheFirstDriftAway()
        {
            var before = TestGame.Play(Once);
            Assert.That((Ids(before), before.DriftedAway), Is.EqualTo((new[] { 0, 1 }, 0)));
            var state = before.TryApply(Move.Parse("1 6 2 1")).State;
            Assert.That(Ids(state), Is.EqualTo(new[] { 0, 2 }));
            Assert.That((state.DriftedAway, state.PresentNumber, state.ToMove), Is.EqualTo((1, (int?)7, (Side?)Side.O)));
            Assert.That(state.Timelines[1].Latest.Stones.Count(), Is.EqualTo(7), "it has the stones of the board that it came from");
            Assert.That(Try(state, "1 9 2 2"), Is.EqualTo(MoveError.NoSuchTimeline));

            // Only the root and the new one are due when it has caught up.
            state = TestGame.Play(state, "2 7 2 2", "2 8 -3 1", "2 9 -3 2");
            Assert.That((state.PresentNumber, state.PlayableTimelines), Is.EqualTo(((int?)10, new[] { 0, 2 })));
        }

        [Test]
        public void O_AddsAboveTheRoot_AndLosesItsOwnOldOne()
        {
            var state = TestGame.Play(TestGame.Ten.Take(9).Concat(new[] { "0 3 3 0", "-1 4 3 1", "-1 5 3 -1", "-1 6 3 2", "-1 7 -2 3", "-1 8 -2 -3" }).ToArray());
            Assert.That((state.ToMove, Ids(state)), Is.EqualTo(((Side?)Side.O, new[] { -1, 0 })));
            Assert.That(Try(state, "0 3 2 1"), Is.EqualTo(MoveError.BeforeLastJump));
            Assert.That(Ids(state.TryApply(Move.Parse("-1 5 2 1")).State), Is.EqualTo(new[] { -2, 0 }));
        }

        /// <summary>The newest timeline lies next to the root, whatever its number is.</summary>
        [Test]
        public void ARowGoesFromTheRoot_ToTheNewestTimeline()
        {
            var state = TestGame.Play("0 0 -3 2", "0 1 3 3", "0 2 -2 2", "0 3 3 -3", "0 0 0 3", "1 1 -3 -3", "1 2 0 -3", "1 3 2 -3",
                "1 2 -1 2", "2 3 3 1", "0 4 3 0", "2 4 0 2", "0 5 -3 0", "2 5 1 -2");
            Assert.That((Ids(state), state.Result), Is.EqualTo((new[] { 0, 2 }, GameResult.InProgress)));
            var won = state.TryApply(Move.Parse("2 6 1 2")).State;
            Assert.That((won.Result, won.WinningLine?.IsCross), Is.EqualTo((GameResult.XWins, (bool?)true)));
        }

        [Test]
        public void TheTimelinesOfTheStart_NeverDriftAway()
        {
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), "0 0 0 0", "1 0 0 0", "0 1 1 1", "1 1 1 1",
                "0 0 2 0", "2 1 3 3", "0 2 3 3", "1 2 3 3", "2 2 3 0", "0 3 3 -3", "1 3 3 -3", "2 3 3 -3");
            Assert.That(Ids(state), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(Ids(state.TryApply(Move.Parse("2 2 3 1")).State), Is.EqualTo(new[] { 0, 1, 3 }));
        }

        [Test]
        public void EveryGame_HasNoLimit()
        {
            Assert.That(new[] { GameSetup.Default.X, GameSetup.Default.O, GameSetup.First.X, GameSetup.First.O }.Select(p => p.Jumps), Is.All.EqualTo(PlayerSetup.NoLimit));
            Assert.That(GameState.Start(GameSetup.Default).JumpsLeft(Side.X), Is.EqualTo(PlayerSetup.NoLimit));
        }

        [Test]
        public void WhatIsWrong_IsSaid()
        {
            var state = TestGame.Play(GameState.Start(GameSetup.Default), Once);
            Assert.That(Texts.Of(MoveError.BeforeLastJump, state, Move.Parse("0 4 2 1")), Is.EqualTo("Too old. You can only go back to boards that came after your last jump."));
            Assert.That((Texts.Tip(state, 0, 4), Texts.Tip(state, 1, 6), Texts.Tip(state, 0, 5)),
                Is.EqualTo(("older than your last jump", "go back in time to here, and timeline +1 drifts away", "only O can go back here")));
            Assert.That((Texts.BackInTime(state, Side.X), Texts.BackInTime(state, Side.O)), Is.EqualTo(("Back in time: newer boards", "Back in time: any board")));
            Assert.That(Texts.Rules, Does.Contain("only to boards that came after your last jump").And.Contain("drifts away"));
        }

        /// <summary>The table lights these boards up, so they have to be the ones where a click does something.</summary>
        [Test, Parallelizable(ParallelScope.All)]
        public void ABoardIsOpen_WhenThereIsAMoveOnIt([Range(0, 5)] int seed)
        {
            var random = new System.Random(seed);
            var (open, shut) = (0, 0);
            for (var state = GameState.Start(seed % 2 == 0 ? GameSetup.Default : TestGame.TwoTimelines); state.Result == GameResult.InProgress; state = state.TryApply(RandomPlayTests.Pick(state, random)).State)
            {
                var side = state.ToMove!.Value;
                var played = state.LegalMoves().Where(m => state.IsOld(m.Timeline, m.Board)).Select(m => (m.Timeline, m.Board)).ToHashSet();
                foreach (var timeline in state.Timelines)
                    foreach (var board in timeline.Boards)
                    {
                        var isOpen = state.IsOpen(side, timeline.Id, board.Number);
                        Assert.That(isOpen, Is.EqualTo(played.Contains((timeline.Id, board.Number))), $"timeline {timeline.Id}, board {board.Number} after {state.History.Count} moves");
                        if (isOpen) open++;
                        else shut++;
                    }
            }
            Assert.That((open > 20, shut > 20), Is.EqualTo((true, true)), $"{open} open, {shut} shut");
        }

        [Test]
        public void ABoardIsOpen_AlsoWhileTheOtherSideMoves_AndNeverAfterTheGame()
        {
            var state = TestGame.Play(GameState.Start(GameSetup.Default), Once);
            Assert.That(state.ToMove, Is.EqualTo((Side?)Side.X));
            Assert.That((state.IsOpen(Side.X, 1, 6), state.IsOpen(Side.X, 0, 4), state.IsOpen(Side.O, 0, 5)), Is.EqualTo((true, false, true)));
            Assert.That((state.IsOpen(Side.X, 0, 99), state.IsOpen(Side.X, 7, 0)), Is.EqualTo((false, false)), "there is no such board");
            var won = TestGame.Play("0 0 -2 0", "0 1 -3 3", "0 2 -1 0", "0 3 -1 3", "0 4 0 0", "0 5 1 3", "0 6 1 0", "0 7 3 3", "0 8 2 0");
            Assert.That((won.Result, won.IsOpen(Side.X, 0, 0)), Is.EqualTo((GameResult.XWins, false)));
        }

        [Test]
        public void ThePreview_SaysWhatDriftsAway()
        {
            string[] Lines(GameState state, string move)
            {
                var session = new Session(state);
                var m = Move.Parse(move);
                session.Click(new Spot(m.Timeline, m.Board, m.Cell));
                return Texts.Preview(state, session.Pending!).Take(2).ToArray();
            }
            Assert.That(Lines(TestGame.Play(TestGame.Ten), "0 4 3 0"), Is.EqualTo(new[] { "New board: timeline +1, board 5, next to timeline 0", "Back in time: 5 left" }));
            Assert.That(Lines(TestGame.Play(Once), "1 6 2 1"), Is.EqualTo(new[] { "New board: timeline +2, board 7, next to timeline 0", "Timeline +1 drifts away" }));
        }

        [Test]
        public void TheHourglass_GoesAnywhere()
        {
            var setup = new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, 1, 1, goesAnywhere: true), new PlayerSetup(PlayerSetup.NoLimit, 1, 1));
            var state = TestGame.Play(GameState.Start(setup), Once);
            Assert.That((Try(state, "0 0 2 1"), Texts.BackInTime(state, Side.X)), Is.EqualTo((MoveError.None, "Back in time: any board")));
            Assert.That(GameRecord.Write(state), Does.StartWith("caro5d 1\nX 99 1 1 anywhere\nO 99 1 1\n"));
            Assert.That(GameRecord.Write(GameRecord.Read(GameRecord.Write(state))), Is.EqualTo(GameRecord.Write(state)));
        }

        /// <summary>The table shows neighbours next to each other, and an arrow never starts at a board that is not there.</summary>
        [Test]
        public void TheTable_StaysSmall()
        {
            var state = TestGame.Play(TestGame.Play(Once), "1 6 2 1", "2 7 2 2", "2 8 -3 1", "2 9 -3 2");
            var table = new Table(state);
            Assert.That(table.Centre(2, 0).Y, Is.EqualTo(new Table(TestGame.Play(Once)).Centre(1, 0).Y), "the new one lies where the old one was");
            Assert.That(table.Arrows.Select(a => a.ToTimeline).Distinct(), Is.EquivalentTo(new[] { 0, 2 }));
            var jump = table.Arrows.Single(a => a.Jumper != null);
            Assert.That((jump.FromTimeline, jump.IsFromAfar), Is.EqualTo((1, true)));
            Assert.That(new Table(TestGame.Play(Once)).Arrows.Single(a => a.Jumper != null).IsFromAfar, Is.False);
            Assert.That(Overlay.Of(state).Select(o => (o.Lower, o.Upper)), Is.EqualTo(new[] { (0, 2) }));
        }

        /// <summary>However many timelines there were, nobody ever has to play more boards than the root and one of each side.</summary>
        [Test]
        public void RandomGames_StaySmall([Range(1, 40)] int seed)
        {
            var random = new Random(seed);
            var state = GameState.Start(GameSetup.Default);
            var jumps = 0;
            while (state.Result == GameResult.InProgress && state.History.Count < 150)
            {
                var side = state.ToMove!.Value;
                var moves = state.LegalMoves().ToList();
                var old = moves.Where(m => state.IsOld(m.Timeline, m.Board)).ToList();
                var wants = old.Count > 0 && random.Next(4) == 0;
                var next = state.TryApply(wants ? old[random.Next(old.Count)] : moves[random.Next(moves.Count)]).State;
                if (next.Timelines.Any(t => state.Timelines.All(s => s.Id != t.Id))) jumps++;
                Assert.That(next.Timelines.Count, Is.LessThanOrEqualTo(3));
                Assert.That(Ids(next), Is.Ordered.And.Contain(0));
                Assert.That(next.Timelines.Count - 1 + next.DriftedAway, Is.EqualTo(jumps));
                Assert.That(side == Side.X || next.Timelines.Count(t => t.Id < 0) <= 1);
                state = next;
            }
            Assert.That(jumps, Is.GreaterThan(3), "the game has to go back often, or this checks nothing");
            var again = GameRecord.Read(GameRecord.Write(state));
            Assert.That(GameRecord.Write(again), Is.EqualTo(GameRecord.Write(state)));
        }
    }
}
