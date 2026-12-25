using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What the screens of the points and of a run say.</summary>
    public class ScreenTextTests
    {
        [Test]
        public void TheLabelOfThePlayer_SaysTheScore() => Assert.That(Texts.ScoreOf(120), Is.EqualTo("Score 120"));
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
    }
}
