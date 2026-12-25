using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>The Vietnamese texts. Nothing else runs at the same time, because the language is the same for everybody.</summary>
    [NonParallelizable]
    public class VietnameseTextTests
    {
        [OneTimeSetUp]
        public void SpeakVietnamese() => Texts.Language = Language.Vietnamese;

        [OneTimeTearDown]
        public void SpeakEnglishAgain() => Texts.Language = Language.English;

        static readonly GameState Start = GameState.Start(TestGame.OneTimeline);

        [TestCase(MoveError.GameOver, "Ván đã kết thúc.")]
        [TestCase(MoveError.NoSuchTimeline, "Không có bàn này.")]
        [TestCase(MoveError.NoSuchBoard, "Không có bàn này.")]
        [TestCase(MoveError.OpponentsBoard, "Bàn này là lượt của O. X chỉ về lại được bàn có viền đỏ.")]
        [TestCase(MoveError.BoardWaiting, "Bàn này đang chờ. Đánh ở bàn có viền màu trước.")]
        [TestCase(MoveError.CellOutside, "Ô nằm ngoài bàn.")]
        [TestCase(MoveError.CellOccupied, "Ô này đã có quân.")]
        [TestCase(MoveError.CellAlreadyPlayed, "Từ bàn này đã đánh ô này rồi. Chọn ô khác.")]
        [TestCase(MoveError.NoCardLeft, "Hết thẻ này.")]
        [TestCase(MoveError.BoardAtMax, "Bàn không to thêm được nữa.")]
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

        [TestCase(NotALineTests.BlockedBelow, "Hàng qua timeline 0 và +1 chưa thắng: O chặn ở timeline 0.")]
        [TestCase(NotALineTests.WithInheritedStone, "Hàng qua timeline 0 và +1 chưa thắng: có quân thừa kế ở timeline +1.")]
        [TestCase(NotALineTests.FourAndOne, "Hàng qua timeline 0 và +1 chưa thắng: phải là 3 quân liền nhau nối 2 quân.")]
        public void RowsThatDoNotCount(string moves, string text) =>
            Assert.That(Texts.Of(NotALineTests.AtLastStone(NotALineTests.Play(moves))!), Is.EqualTo(text));

        [Test]
        public void DangerAndChance_SayWhere()
        {
            var five = TestGame.Play(GameState.Start(TestGame.TwoTimelines), NearWinTests.FiveTimelines.Split(','));
            Assert.That(Texts.Danger(five, 1), Is.EqualTo("X có thể thắng lượt tới ở timeline +4 (2/2)"));
            var trick = TestGame.Play(TestGame.Trick.TrimEnd(',', ' ').Split(','));
            Assert.That(Texts.Danger(trick), Is.EqualTo("X có thể thắng lượt tới qua timeline 0 và +1, mỗi bên một quân"));
            var missed = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed);
            Assert.That(Texts.Chance(missed), Is.EqualTo("X thắng được ngay, về lại bàn 8 của timeline 0"));
            var away = TestGame.PlayWith("6,1,1", "6,1,1", "0 0 0 0, 0 1 -3 3, 0 2 1 0, 0 3 -2 3, 0 4 3 -3, 0 5 -1 3, 0 6 2 -3, 0 7 0 3, 0 0 3 3, 1 1 2 2");
            Assert.That(Texts.Danger(away), Is.EqualTo("Timeline 0: O thiếu 1 quân ở bàn 8, bàn này đang chờ"));
        }

        [TestCase(1, "+1")]
        [TestCase(0, "0")]
        [TestCase(-2, "-2")]
        public void Timelines(int id, string text) => Assert.That(Texts.Timeline(id), Is.EqualTo(text));

        static string[] Preview(string start, string move)
        {
            var parsed = Move.Parse(move);
            var session = new Session(TestGame.PlayWith("6,1,1", "6,1,1", start));
            session.Want(Card.Expand);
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
        public void LockedCards_AreGroupedByReason()
        {
            static string[] Locked(string x, string moves, string click)
            {
                var session = new Session(TestGame.PlayWith(x, "6,1,1", moves));
                var parsed = Move.Parse(click);
                session.Want(parsed.Card);
                session.Click(new Spot(parsed.Timeline, parsed.Board, parsed.Cell));
                return Texts.Locked(session.State, session.Pending!).ToArray();
            }

            Assert.That(Locked("6,1,1", "0 0 0 0, 0 1 1 1", "0 0 2 0"), Is.Empty);
            Assert.That(Locked("6,0,0", "0 0 0 0, 0 1 1 1", "0 0 2 0"), Is.EqualTo(new[] { "Mở rộng, xoay, lật: Hết thẻ này." }));
            Assert.That(Locked("6,1,0", "0 0 0 0, 0 1 1 1", "0 0 2 0"), Is.EqualTo(new[] { "Xoay, lật: Hết thẻ này." }));
            Assert.That(Locked("6,1,1", "0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 2 0, 1 4 -1 0, 0 4 2 0", "0 5 2 2 expand"),
                Is.EqualTo(new[] { "Xoay, lật: Còn bàn khác phải đánh." }));
        }

        [Test]
        public void LockedCards_NameTheRotationsWhenOnlySomeAreLocked()
        {
            var texts = Enumerable.Range(0, 200).SelectMany(seed =>
            {
                var random = new Random(seed);
                var found = new List<(Session Session, string[] Lines)>();
                var state = GameState.Start(TestGame.OneTimeline);
                while (state.Result == GameResult.InProgress && found.Count == 0)
                {
                    var move = RandomPlayTests.Pick(state, random);
                    var session = new Session(state);
                    session.Want(state.ExpandCards(GameState.MoverOf(move.Board)) > 0 ? Card.Expand : Card.None);
                    session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                    if (session.Pending?.Choices.Count(c => c.Error == MoveError.RotationMakesLine) is int n && n > 0 && n < 7)
                        found.Add((session, Texts.Locked(state, session.Pending).ToArray()));
                    state = state.TryApply(move).State;
                }
                return found;
            }).Take(5).ToList();

            Assert.That(texts, Has.Count.EqualTo(5));
            foreach (var (session, lines) in texts)
            {
                var names = session.Pending!.Choices.Where(c => c.Error == MoveError.RotationMakesLine).Select(c => Texts.Of(c.Card));
                Assert.That(lines, Has.One.EqualTo(string.Join(", ", names) + ": Xoay xong có ngay hàng 5."));
            }
        }

        [Test]
        public void Flips_HaveShortNames() => Assert.That(new[] { Card.FlipHorizontal, Card.FlipVertical, Card.FlipMainDiagonal, Card.FlipAntiDiagonal }
            .Select(Texts.Short), Is.EqualTo(new[] { "ngang", "dọc", "chéo \\", "chéo /" }));

        [Test]
        public void Jumps_SayWhatTheyCost() => Assert.That(Texts.Spent(3), Is.EqualTo("về lại, tốn 3"));

        [Test]
        public void Todo_CountsTheBoardsLeft()
        {
            Assert.That(Texts.Todo(Start), Is.Empty);
            Assert.That(Texts.Todo(TestGame.Play("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 2 0, 1 4 -1 0, 0 4 2 0".Split(", "))), Is.EqualTo("Còn 2 bàn phải đánh"));
            Assert.That(Texts.Todo(TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0")), Is.Empty);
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
        public void AgainstTheComputer()
        {
            Assert.That((Texts.Status(Start, Side.O), Texts.Status(Start, Side.X)), Is.EqualTo(("Tới lượt bạn", "Máy đang nghĩ")));
            var before = TestGame.Play("0 0 0 0, 0 1 1 1, 0 2 1 0, 0 3 -1 -1".Split(", "));
            Assert.That(Texts.OfComputer(before, before.TryApply(Move.Parse("0 0 2 2 expand")).State),
                Is.EqualTo("Máy về lại bàn 0 của timeline 0, tốn 2 năng lượng. Máy dùng thẻ Mở rộng."));

            var lesson = TestGame.Play("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1".Split(", "));
            Assert.That(Texts.OfComputer(lesson, lesson.TryApply(Move.Parse("0 2 -2 0")).State),
                Is.EqualTo("Máy về lại bàn 2 của timeline 0, tốn 1 năng lượng, để dọa thắng ở timeline +1."));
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
        public void Rules_HaveTheirParts()
        {
            Assert.That(Texts.Rules.Split("\n\n"), Has.Length.EqualTo(11));
            Assert.That(Texts.Rules, Does.Contain("Điểm: khi đấu với máy, lượt đi hay thì được điểm. Chặn một hàng +5, tạo hàng chỉ thiếu một quân +10, " +
                "hai hàng như vậy mà đối thủ không chặn được cả hai +50, nhảy về quá khứ +30, dùng thẻ +20. Thắng được 100, thắng bằng hàng nối hai timeline được 250, thắng nhanh được thêm. " +
                "Bỏ lỡ nước thắng thì từ đó chỉ còn nước thắng là được điểm."));
            Assert.That(Texts.Rules, Does.Contain("Vượt ải: tám đối thủ, người sau mạnh hơn người trước. Thắng thì điểm thành xu để tiêu trong cửa hàng, " +
                "nơi những món trong hộp bút làm các ván sau khác đi. Thua một ván là dừng."));
            Assert.That(Texts.Rules, Does.StartWith("Thắng khi có 5 quân liền một hàng trên một bàn."));
            Assert.That(Texts.Rules, Does.Not.Contain("\r"));
            Assert.That(Texts.Rules, Does.Contain("Ván đấu mở đầu bằng một bàn. Khi có người nhảy về quá khứ thì có thêm timeline, " +
                "và nhiều bàn cùng tới lượt thì phải đánh hết trong lượt đó. Nếu không, ai cũng sẽ bỏ mặc bàn mình đang thua."));
        }

        [Test]
        public void AfterAGame() =>
            Assert.That(new[] { Texts.PlayAgain, Texts.PlayFirstGame, Texts.Practice, Texts.Try(Level.Hard), Texts.Of(Level.Normal, new Tally(12, 7, 3, 5)) }, Is.EqualTo(new[]
            {
                "Chơi lại", "Chơi ván đầu", "Ván tập, không tính", "Thử mức Khó", "Thường · thắng 12, thua 7 · chuỗi thắng 3",
            }));

        [Test]
        public void AfterALostGame() =>
            Assert.That(new[] { Texts.BackTo(14), Texts.Slipped(14), Texts.Hint }, Is.EqualTo(new[]
            {
                "Về lại bàn 14", "Từ bàn 14 máy ép thắng được. Thử nước khác.", "Gợi ý",
            }));

        [Test]
        public void Puzzles() =>
            Assert.That(new[]
            {
                Texts.Puzzles, Texts.Puzzle(4, 2), Texts.Puzzle(1, 1), Texts.Solved, Texts.Refuted, Texts.NoTurnLeft, Texts.Retry, Texts.NextPuzzle, Texts.SolvedCount(3, 12),
            }, Is.EqualTo(new[]
            {
                "Câu đố", "Câu 4: thắng trong 2 lượt", "Câu 1: thắng ngay lượt này", "Giải xong!", "O thoát được. Cần hai chỗ dọa thắng cùng lúc.",
                "Hết lượt. Phải xong hàng ngay trong lượt này.", "Thử lại", "Câu tiếp theo", "3/12 đã giải",
            }));

        [Test]
        public void TheHintOfAPuzzle_NamesTheCard_AndOsWinIsSaid() =>
            Assert.That(new[] { Texts.HintWith(Card.Expand), Texts.OWinsFirst }, Is.EqualTo(new[] { "Đánh kèm thẻ Mở rộng.", "O xong hàng trước." }));

        [Test]
        public void EveryGroupOfPuzzles_HasANameAndALine()
        {
            var groups = Enum.GetValues(typeof(PuzzleGroup)).Cast<PuzzleGroup>().ToList();
            Assert.That(groups.Select(Texts.NameOf), Is.EqualTo(new[] { "Nối hai bàn", "Ép thắng", "Về quá khứ", "Dùng thẻ" }));
            Assert.That(groups.Select(Texts.About), Is.EqualTo(new[] { "thắng trong 1 lượt", "thắng trong 2 lượt", "phải về quá khứ mới thắng kịp", "mở rộng hoặc xoay" }));
        }

        [Test]
        public void EveryLevel_HasAName() =>
            Assert.That(Enum.GetValues(typeof(Level)).Cast<Level>().Select(Texts.NameOf), Is.EqualTo(new[] { "Dễ", "Thường", "Khó" }));
    }
}
