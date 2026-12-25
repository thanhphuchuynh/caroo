using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What the screens of the points and of a run say.</summary>
    public class ScreenTextTests
    {
        [Test]
        public void TheLabelOfThePlayer_SaysTheScore() => Assert.That(Texts.ScoreOf(120), Is.EqualTo("Score 120"));

        /// <summary>A run that ended at this stage, by the steps of a run.</summary>
        static Run EndedAt(int stage)
        {
            var run = Run.Start(1, RunBook.New.Unlocked);
            for (var i = 0; i < stage; i++)
            {
                run = run.AfterGame(run.Player == Side.X ? GameResult.XWins : GameResult.OWins, 100);
                if (run.Phase == RunPhase.Shop) run = run.LeaveShop();
            }
            return run.Phase == RunPhase.Cleared ? run : run.GiveUp();
        }

        /// <summary>The book says what a run has to do for the next two items, so that there is always something to play for.</summary>
        [TestCase(0, 3, "Reach opponent 4 for two new items")]
        [TestCase(2, 3, "Reach opponent 4 for two new items")]
        [TestCase(3, 4, "Beat the boss at opponent 4 for two new items")]
        [TestCase(4, 7, "Reach opponent 8 for two new items")]
        [TestCase(7, 8, "Clear a run for the last two items")]
        public void TheBook_SaysWhatUnlocksTheNextItems(int stage, int next, string text)
        {
            var book = RunBook.New.After(EndedAt(stage), out _);
            Assert.That(book.NextMilestone, Is.EqualTo(next));
            Assert.That(Texts.NextItems(book.NextMilestone!.Value), Is.EqualTo(text));
        }

        [Test]
        public void TheSecondBoard_IsExplained() => Assert.That(Texts.SecondBoard,
            Is.EqualTo("Two boards from now on, play both every turn. A row can cross them: 3 stones on one, the next 2 on the other."));

        [Test]
        public void ABookWithEverything_HasNothingNext()
        {
            Assert.That(RunBook.New.NextMilestone, Is.EqualTo(3));
            Assert.That(RunBook.New.After(EndedAt(8), out _).NextMilestone, Is.Null);
        }

        [Test]
        public void OtherThingsOnTheScreens() => Assert.That(
            (Texts.CoinsAnd(240, 120), Texts.CoinsAnd(240, 0), Texts.Earned(380), Texts.BestRun(1640), Texts.DropSure, Texts.UseEraser, Texts.Looking),
            Is.EqualTo(("240 coins +120", "240 coins", "+380 coins", "Best run: 1,640 coins", "Drop for good?", "Take the last turn back", "Looking at the boards ...")));
    }

    /// <summary>The same in Vietnamese. Nothing else runs at the same time, because the language is the same for everybody.</summary>
    [NonParallelizable]
    public class VietnameseScreenTextTests
    {
        [OneTimeSetUp]
        public void SpeakVietnamese() => Texts.Language = Language.Vietnamese;

        [OneTimeTearDown]
        public void SpeakEnglishAgain() => Texts.Language = Language.English;

        [Test]
        public void TheLabelOfThePlayer_SaysTheScore() => Assert.That(Texts.ScoreOf(120), Is.EqualTo("Điểm 120"));

        [Test]
        public void TheSecondBoard_IsExplained() => Assert.That(Texts.SecondBoard,
            Is.EqualTo("Từ đây có hai bàn, mỗi lượt đánh cả hai. Một hàng có thể nối hai bàn: 3 quân bên này, 2 quân tiếp bên kia."));

        [TestCase(3, "Tới đối thủ 4 để mở hai món mới")]
        [TestCase(4, "Thắng trùm ở đối thủ 4 để mở hai món mới")]
        [TestCase(7, "Tới đối thủ 8 để mở hai món mới")]
        [TestCase(8, "Vượt hết tám đối thủ để mở hai món cuối")]
        public void WhatUnlocksTheNextItems(int stage, string text) => Assert.That(Texts.NextItems(stage), Is.EqualTo(text));

        [Test]
        public void OtherThingsOnTheScreens() => Assert.That(
            (Texts.CoinsAnd(240, 120), Texts.Earned(380), Texts.BestRun(1640), Texts.DropSure, Texts.UseEraser, Texts.Looking),
            Is.EqualTo(("240 xu +120", "+380 xu", "Lượt hay nhất: 1.640 xu", "Bỏ luôn?", "Xóa lượt vừa đi", "Đang xem các bàn ...")));
    }
}
