using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What the player reads about points. English is what everybody gets who has not chosen a language.</summary>
    public class PointsTextTests
    {
        [Test]
        public void EveryKindOfPoints_HasAName() =>
            Assert.That(Enum.GetValues(typeof(PointKind)).Cast<PointKind>().Select(Texts.Of), Is.EqualTo(new[]
                { "Block", "Threat", "Double threat", "Back in time", "Card", "Win", "Row across boards", "Fast win", "No card played" }));

        [Test]
        public void APayment_PopsUpWithItsPointsAndItsName() =>
            Assert.That(new[] { Texts.Pop(new Payment(PointKind.Threat, 10, 3)), Texts.Pop(new Payment(PointKind.WinAcross, 500, 9)) },
                Is.EqualTo(new[] { "+10 Threat", "+500 Row across boards" }));

        [Test]
        public void TheScore_IsSaidWithTheBestOne() => Assert.That(Texts.Score(340, 520), Is.EqualTo("Score 340 · best 520"));
    }

    /// <summary>The same in Vietnamese. Nothing else runs at the same time, because the language is the same for everybody.</summary>
    [NonParallelizable]
    public class VietnamesePointsTextTests
    {
        [OneTimeSetUp]
        public void SpeakVietnamese() => Texts.Language = Language.Vietnamese;

        [OneTimeTearDown]
        public void SpeakEnglishAgain() => Texts.Language = Language.English;

        [Test]
        public void EveryKindOfPoints_HasAName() =>
            Assert.That(Enum.GetValues(typeof(PointKind)).Cast<PointKind>().Select(Texts.Of), Is.EqualTo(new[]
                { "Chặn", "Dọa thắng", "Dọa đôi", "Về quá khứ", "Thẻ", "Thắng", "Hàng xuyên bàn", "Thắng nhanh", "Không dùng thẻ" }));

        [Test]
        public void APayment_PopsUpWithItsPointsAndItsName() =>
            Assert.That(new[] { Texts.Pop(new Payment(PointKind.Threat, 10, 3)), Texts.Pop(new Payment(PointKind.WinAcross, 500, 9)) },
                Is.EqualTo(new[] { "+10 Dọa thắng", "+500 Hàng xuyên bàn" }));

        [Test]
        public void TheScore_IsSaidWithTheBestOne() => Assert.That(Texts.Score(340, 520), Is.EqualTo("Điểm 340 · cao nhất 520"));
    }
}
