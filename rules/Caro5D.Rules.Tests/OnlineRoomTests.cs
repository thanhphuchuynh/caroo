using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class OnlineRoomTests
    {
        static OnlineRoom Room(int seat, params string[] lines)
        {
            var room = new OnlineRoom(seat);
            foreach (var line in lines) room.Read(line);
            return room;
        }

        static string Written(GameState state) => GameRecord.Write(state);

        [Test]
        public void Game_HasTheStonesOfItsSeed()
        {
            var empty = Room(0);
            Assert.That((empty.Number, empty.End, empty.Lines), Is.EqualTo((0, OnlineEnd.None, 0)));

            var (first, full) = (Room(0, "game 1 first 7 0"), Room(1, "game 1 full 8 0"));
            Assert.That(Written(first.State), Is.EqualTo(Written(GameState.Start(Opening.On(GameSetup.First, 7)))));
            Assert.That(Written(full.State), Is.EqualTo(Written(GameState.Start(Opening.On(GameSetup.Default, 8)))));
            Assert.That((first.Mine, full.Mine, Room(1, "game 1 full 8 1").Mine, first.Number, first.Lines), Is.EqualTo((Side.X, Side.O, Side.X, 1, 1)));
        }

        /// <summary>Games of the computer against itself, passed on turn by turn. They have turns over several boards, jumps and cards.</summary>
        [Test]
        public void WholeGames_AreTheSameOnBothSides([Range(1, 12)] int seed)
        {
            var start = $"game 1 full {seed} 1";
            var (o, x) = (Room(0, start), Room(1, start));
            var bot = new Bot(seed, Level.Easy);
            var played = x.State;
            var turns = 0;
            while (played.Result == GameResult.InProgress)
            {
                var sender = played.ToMove == Side.X ? x : o;
                Assert.That(sender.Turn(played), Is.Null, "nothing was played yet");
                string? line = null;
                while (line == null)
                {
                    played = played.TryApply(bot.Choose(played)).State;
                    line = sender.Turn(played);
                    Assert.That(line == null, Is.EqualTo(played.ToMove == sender.Mine), "a turn is sent when it is complete");
                }
                Assert.That(line, Does.StartWith(played.Result == GameResult.InProgress ? $"turn {++turns} " : $"last {++turns} "));
                x.Read(line);
                o.Read(line);
                Assert.That((Written(x.State), Written(o.State)), Is.EqualTo((Written(played), Written(played))));
            }
            var winner = played.WinningLine?.Side;
            Assert.That((x.End, x.Winner, o.End, o.Winner), Is.EqualTo((OnlineEnd.Played, winner, OnlineEnd.Played, winner)));
        }

        static readonly string[] Begun = { "game 1 full 1 0", "turn 1 0 0 3 3" };

        [TestCase("resign 0", OnlineEnd.Resigned, Side.O, true)]
        [TestCase("resign 1", OnlineEnd.Resigned, Side.X, false)]
        [TestCase("timeout 0", OnlineEnd.TimedOut, Side.O, true)]
        [TestCase("timeout 1", OnlineEnd.TimedOut, Side.X, false)]
        [TestCase("stop 0", OnlineEnd.Stopped, null, true)]
        [TestCase("stop 1", OnlineEnd.Stopped, null, false)]
        public void Ends(string line, OnlineEnd end, Side? winner, bool byMe)
        {
            var room = Room(0, Begun.Append(line).ToArray());
            Assert.That((room.End, room.Winner, room.IsOwnEnd), Is.EqualTo((end, winner, byMe)));
            Assert.That(room.State.History.Count, Is.EqualTo(1));
        }

        [Test]
        public void AnotherGame_NeedsBoth()
        {
            var room = Room(1, Begun.Append("resign 0").Append("again 0").ToArray());
            Assert.That((room.WantsAgain, room.OtherWantsAgain, room.OtherLeft), Is.EqualTo((false, true, false)));
            room.Read("again 1");
            Assert.That(room.WantsAgain);
            room.Read("game 2 full 9 1");
            Assert.That((room.Number, room.Mine, room.End, room.Winner, room.WantsAgain, room.OtherWantsAgain, room.State.History.Count),
                Is.EqualTo((2, Side.X, OnlineEnd.None, (Side?)null, false, false, 0)));
            room.Read("turn 1 0 0 3 3");
            room.Read("resign 0");
            room.Read("left 0");
            Assert.That((room.OtherLeft, room.Lines), Is.EqualTo((true, 9)));
        }

        /// <summary>The server and the other app are written by somebody else. Whatever they send, only a real game comes out.</summary>
        [TestCase("")]
        [TestCase("hello")]
        [TestCase("turn")]
        [TestCase("turn 1 0 0 3 2")]
        [TestCase("turn 3 0 1 3 2")]
        [TestCase("turn 2")]
        [TestCase("turn 2 ")]
        [TestCase("turn 2 0 1")]
        [TestCase("turn 2 0 1 3 3")]
        [TestCase("turn 2 0 0 3 2")]
        [TestCase("turn 2 5 1 3 2")]
        [TestCase("turn 2 0 1 9 9")]
        [TestCase("turn 2 0 1 99999999999 0")]
        [TestCase("turn 2 0 1 2000000000 0")]
        [TestCase("turn 2 0 1 3 2 rot90x")]
        [TestCase("turn 2 0 1 3 2, 0 2 3 1")]
        [TestCase("turn 2 0 1 3 2, 0 2 3 1, 0 3 3 0")]
        [TestCase("turn 2 0 1 3 2,")]
        [TestCase("turn x 0 1 3 2")]
        [TestCase("last 2 0 1 3 2")]
        [TestCase("game 2 full 5 0")]
        [TestCase("again 0")]
        [TestCase("left 0")]
        [TestCase("resign")]
        [TestCase("resign 2")]
        [TestCase("resign 0 0")]
        [TestCase("timeout x")]
        public void BrokenLines_ChangeNothing(string line)
        {
            var room = Room(0, Begun);
            Assert.That(() => room.Read(line), Throws.TypeOf<FormatException>());
            Assert.That((room.Number, room.End, room.Lines, room.State.History.Count), Is.EqualTo((1, OnlineEnd.None, 2, 1)));
            room.Read("turn 2 0 1 3 2");
            Assert.That(room.State.History.Count, Is.EqualTo(2));
        }

        [TestCase("turn 1 0 0 3 3")]
        [TestCase("resign 0")]
        [TestCase("game 2 full 5 0")]
        [TestCase("game 1 other 5 0")]
        [TestCase("game 1 full -5 0")]
        [TestCase("game 1 full 99999999999 0")]
        [TestCase("game 1 full 5 2")]
        [TestCase("game 1 full 5")]
        public void BrokenStart(string line)
        {
            var room = Room(0);
            Assert.That(() => room.Read(line), Throws.TypeOf<FormatException>());
            Assert.That((room.Number, room.Lines), Is.EqualTo((0, 0)));
        }

        /// <summary>A turn over two boards that sends only one of its stones, and a turn that wins but says it does not.</summary>
        [Test]
        public void HalfATurn_AndAWinThatIsNotSaid()
        {
            var room = Room(0, "game 1 full 1 0");
            var bot = new Bot(3, Level.Easy);
            var (halves, wins) = (0, 0);
            for (var state = room.State; state.Result == GameResult.InProgress;)
            {
                var played = state;
                do played = played.TryApply(bot.Choose(played)).State; while (played.ToMove == state.ToMove);
                var line = room.Turn(played)!;
                if (line.Contains(","))
                {
                    halves++;
                    Assert.That(() => room.Read(line.Substring(0, line.LastIndexOf(','))), Throws.TypeOf<FormatException>());
                }
                if (line.StartsWith("last"))
                {
                    wins++;
                    Assert.That(() => room.Read("turn" + line.Substring(4)), Throws.TypeOf<FormatException>());
                }
                room.Read(line);
                state = played;
            }
            Assert.That((halves > 0, wins), Is.EqualTo((true, 1)), "the game has to have both, or this checks nothing");
        }

        /// <summary>
        /// Two apps meet only when they have the same number, and then the same lines must give the same game. When this test
        /// fails, the rules or the first stones have changed: raise OnlineRoom.RulesVersion and put the new values here.
        /// </summary>
        [Test]
        public void RulesVersion_GoesUpWhenTheGameChanges()
        {
            uint sum = 2166136261;
            void Add(string text)
            {
                foreach (var letter in text) sum = (sum ^ letter) * 16777619;
            }
            for (var seed = 1; seed <= 6; seed++)
            {
                var state = Room(0, $"game 1 {(seed % 2 == 0 ? "first" : "full")} {seed} 0").State;
                Add(Written(state));
                uint dice = (uint)seed;
                for (var i = 0; i < 40 && state.Result == GameResult.InProgress; i++)
                {
                    var moves = state.LegalMoves().ToList();
                    dice = dice * 1664525 + 1013904223;
                    var move = moves[(int)(dice >> 8) % moves.Count];
                    Add($"{moves.Count} {move}");
                    state = state.TryApply(move).State;
                }
                Add(state.Result.ToString());
            }
            Assert.That((OnlineRoom.RulesVersion, sum), Is.EqualTo((2, 1623139773u)));
        }
    }
}
