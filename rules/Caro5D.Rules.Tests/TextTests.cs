using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class TextTests
    {
        static readonly GameState Start = GameState.Start(GameSetup.Default);

        [TestCase(MoveError.GameOver, "Ván đã kết thúc.")]
        [TestCase(MoveError.NoSuchTimeline, "Không có bàn này.")]
        [TestCase(MoveError.NoSuchBoard, "Không có bàn này.")]
        [TestCase(MoveError.OpponentsBoard, "Bàn này là lượt của O.")]
        [TestCase(MoveError.BoardWaiting, "Bàn này đang chờ. Đánh ở bàn có viền màu trước.")]
        [TestCase(MoveError.CellOutside, "Ô nằm ngoài bàn.")]
        [TestCase(MoveError.CellOccupied, "Ô này đã có quân.")]
        [TestCase(MoveError.CellAlreadyPlayed, "Từ bàn này đã đánh ô này rồi. Chọn ô khác.")]
        [TestCase(MoveError.NoCardLeft, "Hết thẻ này.")]
        [TestCase(MoveError.RotationMakesLine, "Xoay xong có ngay hàng 5.")]
        [TestCase(MoveError.RotationKeepsTurn, "Còn bàn khác phải đánh.")]
        public void Errors(MoveError error, string text) =>
            Assert.That(Texts.Of(error, TestGame.Play("0 0 0 0", "0 1 1 1"), Move.Parse("0 1 2 2")), Is.EqualTo(text));

        [Test]
        public void NotEnoughEnergy_SaysHowMuch()
        {
            var state = TestGame.PlayWith("2,1,1", "6,1,1", string.Join(",", TestGame.Ten));
            Assert.That(Texts.Of(MoveError.NotEnoughEnergy, state, Move.Parse("0 4 3 0")), Is.EqualTo("Cần 3 năng lượng, còn 2."));
        }

        [Test]
        public void EveryErrorAndCard_HasAText()
        {
            foreach (var error in Enum.GetValues(typeof(MoveError)).Cast<MoveError>().Where(e => e != MoveError.None))
                Assert.That(Texts.Of(error, Start, Move.Parse("0 0 0 0")), Is.Not.Empty, error.ToString());
            Assert.That(Enum.GetValues(typeof(Card)).Cast<Card>().Select(Texts.Of), Is.EqualTo(new[]
                { "Không thẻ", "Mở rộng", "Xoay 90°", "Xoay 180°", "Xoay 270°", "Lật ngang", "Lật dọc", "Lật chéo \\", "Lật chéo /" }));
        }

        [TestCase(NotALineTests.BlockedBelow, "Hàng này chưa tính: O chặn ở timeline 0.")]
        [TestCase(NotALineTests.WithInheritedStone, "Hàng này chưa tính: có quân thừa kế ở timeline +1.")]
        [TestCase(NotALineTests.FourAndOne, "Hàng này chưa tính: phải là 3 quân nối 2 quân.")]
        public void RowsThatDoNotCount(string moves, string text) =>
            Assert.That(Texts.Of(NotALineTests.AtLastStone(NotALineTests.Play(moves))!), Is.EqualTo(text));

        [TestCase(1, "+1")]
        [TestCase(0, "0")]
        [TestCase(-2, "-2")]
        public void Timelines(int id, string text) => Assert.That(Texts.Timeline(id), Is.EqualTo(text));

        static string[] Preview(string start, string move)
        {
            var parsed = Move.Parse(move);
            var session = new Session(TestGame.PlayWith("6,1,1", "6,1,1", start)) { WantsCard = true };
            session.Click(new Spot(parsed.Timeline, parsed.Board, parsed.Cell));
            session.ChooseCard(parsed.Card);
            Assert.That(session.Message, Is.Empty);
            return Texts.Preview(session.State, session.Pending!).ToArray();
        }

        [Test]
        public void Preview_OfAJump() =>
            Assert.That(Preview(TestGame.Trick + "1 3 -1 0, 0 4 -1 1, 1 4 1 1, 0 5 2 2, 1 5 2 0", "0 4 0 2 rot90"), Is.EqualTo(new[]
            {
                "Bàn mới: timeline +2, bàn 5, kề timeline +1",
                "Năng lượng X: 5 còn 4",
                "Đi tiếp: O",
                "Hàng sắp thành: X 0, O 0",
            }));

        [Test]
        public void Preview_OfAJumpByO() =>
            Assert.That(Preview("0 0 0 0, 0 1 1 1, 0 2 2 2", "0 1 3 3")[0], Is.EqualTo("Bàn mới: timeline -1, bàn 2, kề timeline 0"));

        [Test]
        public void Preview_OfAnOrdinaryMove() =>
            Assert.That(Preview("0 0 -1 0, 0 1 -2 0, 0 2 0 0, 0 3 3 -2, 0 4 1 0, 0 5 -3 2", "0 6 2 0 expand"), Is.EqualTo(new[]
            {
                "Bàn mới: timeline 0, bàn 7",
                "Năng lượng X: 6 còn 6",
                "Đi tiếp: O",
                "Hàng sắp thành: X 1, O 0",
            }));

        [Test]
        public void Preview_OfAWin()
        {
            Assert.That(Preview(TestGame.Missed, "0 8 3 0"), Is.EqualTo(new[] { "X thắng ngay." }));
            Assert.That(Preview(TestGame.Missed, "0 8 3 0 rot90"), Is.EqualTo(new[] { "X thắng ngay.", "Thẻ xoay không bị dùng." }));
            Assert.That(Preview(TestGame.Missed, "0 8 3 0 expand"), Is.EqualTo(new[] { "X thắng ngay." }));
        }

        [Test]
        public void Price_OfOldBoards()
        {
            var state = TestGame.Play(TestGame.Ten);
            Assert.That(Texts.Price(state, 0, 4), Is.EqualTo("3 năng lượng"));
            Assert.That(Texts.Price(state, 0, 5), Is.Null, "the opponent's");
            Assert.That(Texts.Price(state, 0, 10), Is.Null, "not old");
            Assert.That(Texts.Price(state, 0, 11), Is.Null, "no such board");
            Assert.That(Texts.Price(state, 3, 4), Is.Null, "no such timeline");

            var poor = TestGame.PlayWith("2,1,1", "6,1,1", string.Join(",", TestGame.Ten));
            Assert.That(Texts.Price(poor, 0, 4), Is.EqualTo("cần 3, còn 2"));

            var won = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0");
            Assert.That(Texts.Price(won, 0, 4), Is.Null, "the game is over");
        }

        [Test]
        public void Hand_ShowsWhatIsLeft()
        {
            var state = TestGame.PlayWith("6,1,1", "5,0,1", "0 0 0 0, 0 1 1 1, 0 0 2 0 expand");
            Assert.That(Texts.Hand(state, Side.X), Is.EqualTo("X: năng lượng 5/6, mở rộng 0, xoay 1"));
            Assert.That(Texts.Hand(state, Side.O), Is.EqualTo("O: năng lượng 5/5, mở rộng 0, xoay 1"));
        }

        [Test]
        public void Choice_SaysWhyACardIsLocked()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 1 1");
            Assert.That(Texts.Choice(Card.Rotate90, MoveError.None, state, Move.Parse("0 2 2 2")), Is.EqualTo("Xoay 90°"));
            Assert.That(Texts.Choice(Card.Rotate90, MoveError.NoCardLeft, state, Move.Parse("0 2 2 2")), Is.EqualTo("Xoay 90°: Hết thẻ này."));
        }

        [Test]
        public void Status()
        {
            Assert.That(Texts.Status(Start), Is.EqualTo("X tới lượt"));
            Assert.That(Texts.Status(TestGame.Play("0 0 0 0")), Is.EqualTo("O tới lượt"));
            Assert.That(Texts.Status(TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0")), Is.EqualTo("X thắng"));
            Assert.That(Texts.Status(TestGame.Play(WinTests.FullBoardMoves())), Is.EqualTo("Hoà"));
        }

        [Test]
        public void Preview_OfADraw()
        {
            var moves = WinTests.FullBoardMoves();
            var lines = Preview(string.Join(",", moves.Take(moves.Length - 1)), moves[moves.Length - 1]);
            Assert.That(lines[lines.Length - 1], Is.EqualTo("Hoà"));
            Assert.That(lines, Has.None.StartsWith("Đi tiếp"));
        }

        [Test]
        public void Rules_HaveSixParts()
        {
            Assert.That(Texts.Rules.Split("\n\n"), Has.Length.EqualTo(6));
            Assert.That(Texts.Rules, Does.StartWith("Thắng khi có 5 quân liền một hàng trên một bàn."));
            Assert.That(Texts.Rules, Does.Not.Contain("\r"));
        }
    }
}
