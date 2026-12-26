using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>A game against somebody at another device.</summary>
    public class RemoteSessionTests
    {
        static Session Remote(GameState state, Side other = Side.O, Rival rival = Rival.Friend) => new Session(state, other, null, rival);

        static Spot At(string move)
        {
            var m = Move.Parse(move);
            return new Spot(m.Timeline, m.Board, m.Cell);
        }

        [Test]
        public void TheOtherSide_IsNoComputer()
        {
            Assert.That((Remote(TestGame.Play()).IsRemote, new Session(TestGame.Play(), Side.O).IsRemote, new Session(TestGame.Play()).IsRemote), Is.EqualTo((true, false, false)));
            Assert.That(Remote(TestGame.Play()).Counts, Is.False, "the tally of the levels is for the computer");
            Assert.That(new Session(TestGame.Play(), Side.O).Counts);
        }

        /// <summary>The last stone completes the turn, and then the other app may have shown it already.</summary>
        [Test]
        public void AStone_ComesBack_OnlyInsideTheTurn()
        {
            var one = Remote(TestGame.Play());
            one.Click(At("0 0 0 0"));
            Assert.That((one.CanUndo, one.State.History.Count), Is.EqualTo((false, 1)));
            one.PlayForComputer(Move.Parse("0 1 1 1"));
            Assert.That(one.CanUndo, Is.False);
            one.Undo();
            Assert.That(one.State.History.Count, Is.EqualTo(2));

            // After the jump of X and the answer of O both timelines are due.
            var two = Remote(TestGame.Play((TestGame.Trick + "1 3 3 3").Split(',')));
            Assert.That(two.State.PlayableTimelines.Count, Is.EqualTo(2), "the turn has to have two stones");
            var due = two.State.LegalMoves().Where(m => !two.State.IsOld(m.Timeline, m.Board)).ToList();
            two.Click(At(due.First().ToString()));
            Assert.That((two.CanUndo, two.IsComputersTurn), Is.EqualTo((true, false)));
            two.Undo();
            Assert.That((two.State.History.Count, two.IsPractice), Is.EqualTo((6, false)));
            two.Click(At(due.First().ToString()));
            two.Click(At(due.Last().ToString()));
            Assert.That((two.CanUndo, two.IsComputersTurn), Is.EqualTo((false, true)));
        }

        [TestCase(OnlineEnd.Resigned, true, Side.O)]
        [TestCase(OnlineEnd.Resigned, false, Side.X)]
        [TestCase(OnlineEnd.TimedOut, true, Side.O)]
        [TestCase(OnlineEnd.TimedOut, false, Side.X)]
        [TestCase(OnlineEnd.Stopped, true, null)]
        [TestCase(OnlineEnd.Stopped, false, null)]
        public void AfterTheEnd_NothingCanBePlayed(OnlineEnd end, bool own, Side? winner)
        {
            var session = Remote(TestGame.Play(TestGame.Ten));
            session.Want(Card.Expand);
            session.Click(At("0 10 3 0"));
            Assert.That((session.Pending != null, session.IsOver, session.Winner), Is.EqualTo((true, false, (Side?)null)));
            session.End(end, own);
            Assert.That((session.Pending, session.Wants, session.IsOver, session.Winner), Is.EqualTo(((Pending?)null, Card.None, true, winner)));
            session.Want(Card.Expand);
            session.Click(At("0 10 3 0"));
            session.Click(At("0 4 3 0"));
            session.Confirm();
            Assert.That((session.Pending, session.Wants, session.CanUndo, session.State.History.Count), Is.EqualTo(((Pending?)null, Card.None, false, 10)));

            var waiting = Remote(TestGame.Play("0 0 0 0"));
            Assert.That(waiting.IsComputersTurn);
            waiting.End(end, own);
            Assert.That(waiting.IsComputersTurn, Is.False);
        }

        [Test]
        public void AGameByTheRules_IsOverWithItsWinner()
        {
            var won = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0");
            Assert.That((Remote(won).IsOver, Remote(won).Winner, new Session(won).Winner), Is.EqualTo((true, Side.X, Side.X)));
            Assert.That(Remote(TestGame.Play()).IsOver, Is.False);
        }

        [Test]
        public void ItSays_WhoIsThere()
        {
            Assert.That((Texts.Who(Side.O, Side.O, Rival.Friend), Texts.Who(Side.O, Side.O, Rival.Stranger), Texts.Who(Side.X, Side.O, Rival.Friend), Texts.Who(Side.O, Side.O)),
                Is.EqualTo(("Friend", "Opponent", "You", "Computer")));
            var session = Remote(TestGame.Play());
            Assert.That(Texts.Status(session), Is.EqualTo("Your turn"));
            session.Click(At("0 0 0 0"));
            Assert.That(Texts.Status(session), Is.EqualTo("Your opponent is thinking"));
            session.PlayForComputer(Move.Parse("0 1 2 2 expand"));
            Assert.That(session.Message, Is.EqualTo("Your opponent played the card Expand."));

            var trick = Remote(TestGame.Play(TestGame.Trick.Split(',').Take(4).ToArray()), Side.X, Rival.Stranger);
            trick.PlayForComputer(Move.Parse("0 2 -2 0"));
            Assert.That(trick.Message, Does.StartWith("Your opponent went back to board 2 of timeline 0"));

            var won = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0");
            Assert.That((Texts.Status(Remote(won, Side.X)), Texts.Status(Remote(won))), Is.EqualTo(("Your opponent wins", "You win")));
            Assert.That((Texts.Status(new Session(won, Side.X)), Texts.Status(new Session(won))), Is.EqualTo(("The computer wins", "X wins")));
        }

        [TestCase(OnlineEnd.Resigned, true, "You gave up")]
        [TestCase(OnlineEnd.Resigned, false, "Your opponent gave up. You win")]
        [TestCase(OnlineEnd.TimedOut, true, "Your time is over. Your opponent wins")]
        [TestCase(OnlineEnd.TimedOut, false, "Your opponent ran out of time. You win")]
        [TestCase(OnlineEnd.Stopped, true, "The other app sent a move that is not allowed. Nobody wins")]
        [TestCase(OnlineEnd.Stopped, false, "The other app stopped the game. Nobody wins")]
        public void ItSays_HowItEnded(OnlineEnd end, bool own, string text)
        {
            var session = Remote(TestGame.Play());
            session.End(end, own);
            Assert.That(Texts.Status(session), Is.EqualTo(text));
        }

        [Test]
        public void TheScreens() => Assert.That(new[]
        {
            Texts.Clock(0), Texts.Clock(9), Texts.Clock(135), Texts.Searching(75), Texts.InRoom("ABCDEF"), Texts.Here(Rival.Stranger, 7), Texts.Here(Rival.Friend, 1),
            Texts.OtherIsAway(Rival.Stranger, 45), Texts.OtherIsAway(Rival.Friend, 90000), Texts.OfStrangers(new Tally(3, 2, 1, 2)), Texts.ContinueOnline(false), Texts.ContinueOnline(true),
            Texts.Of(OnlineError.NoRoom), Texts.Of(OnlineError.Full), Texts.Of(OnlineError.Version), Texts.Of(OnlineError.Busy), Texts.Of(OnlineError.None),
        }, Is.EqualTo(new[]
        {
            "0:00", "0:09", "2:15", "Looking for an opponent · 1:15", "Room ABC DEF · waiting for your friend", "Opponent found · 7", "Your friend is here · 1",
            "Nothing heard from the other app for 45 seconds", "Your friend is away. The game waits", "Online · won 3, lost 2 · streak 1", "Continue online game", "Continue online game · your turn",
            "There is no room with this code.", "Somebody else is in this room already.", "One of you has an older version of the game.", "Too many tries. Wait a minute.", "",
        }));
    }

    /// <summary>The same in Vietnamese. Nothing else runs at the same time, because the language is the same for everybody.</summary>
    [NonParallelizable]
    public class VietnameseRemoteTextTests
    {
        [OneTimeSetUp]
        public void SpeakVietnamese() => Texts.Language = Language.Vietnamese;

        [OneTimeTearDown]
        public void SpeakEnglishAgain() => Texts.Language = Language.English;

        [Test]
        public void TheGame()
        {
            Assert.That((Texts.Who(Side.O, Side.O, Rival.Friend), Texts.Who(Side.O, Side.O, Rival.Stranger)), Is.EqualTo(("Bạn bè", "Đối thủ")));
            string After(OnlineEnd end, bool own)
            {
                var session = new Session(TestGame.Play("0 0 0 0"), Side.O, null, Rival.Friend);
                if (end != OnlineEnd.None) session.End(end, own);
                return Texts.Status(session);
            }
            Assert.That(new[] { After(OnlineEnd.None, true), After(OnlineEnd.Resigned, true), After(OnlineEnd.Resigned, false), After(OnlineEnd.TimedOut, true),
                After(OnlineEnd.TimedOut, false), After(OnlineEnd.Stopped, true), After(OnlineEnd.Stopped, false) }, Is.EqualTo(new[]
            {
                "Đối thủ đang nghĩ", "Bạn đã bỏ cuộc", "Đối thủ bỏ cuộc. Bạn thắng", "Bạn hết giờ. Đối thủ thắng", "Đối thủ hết giờ. Bạn thắng",
                "App bên kia gửi một nước không hợp lệ. Không ai thắng", "App bên kia đã dừng ván. Không ai thắng",
            }));
            var before = TestGame.Play("0 0 0 0");
            Assert.That(Texts.OfComputer(before, before.TryApply(Move.Parse("0 1 2 2 expand")).State, Rival.Friend), Is.EqualTo("Đối thủ dùng thẻ Mở rộng."));
        }

        [Test]
        public void TheScreens() => Assert.That(new[]
        {
            Texts.Searching(75), Texts.InRoom("ABCDEF"), Texts.Here(Rival.Stranger, 7), Texts.Here(Rival.Friend, 1), Texts.OtherIsAway(Rival.Stranger, 45), Texts.OtherIsAway(Rival.Friend, 90000),
            Texts.OfStrangers(new Tally(3, 2, 1, 2)), Texts.ContinueOnline(true),
            Texts.Of(OnlineError.NoRoom), Texts.Of(OnlineError.Full), Texts.Of(OnlineError.Version), Texts.Of(OnlineError.Busy),
        }, Is.EqualTo(new[]
        {
            "Đang tìm đối thủ · 1:15", "Phòng ABC DEF · đang chờ bạn của bạn", "Đã có đối thủ · 7", "Bạn của bạn tới rồi · 1", "Không thấy tín hiệu của app bên kia 45 giây rồi", "Bạn của bạn đang đi vắng. Ván vẫn chờ",
            "Qua mạng · thắng 3, thua 2 · chuỗi thắng 1", "Chơi tiếp ván qua mạng · tới lượt bạn",
            "Không có phòng nào có mã này.", "Phòng này đã có người khác.", "Một trong hai người đang dùng bản cũ.", "Thử quá nhiều lần. Chờ một phút.",
        }));
    }
}
