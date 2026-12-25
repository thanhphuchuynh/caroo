using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>
    /// On a phone nothing speaks of keys or of a mouse. Nothing else runs at the same time, because the texts are the same
    /// for everybody.
    /// </summary>
    [NonParallelizable]
    public class TouchTextTests
    {
        [TearDown]
        public void BackToTheMouse() => (Texts.IsTouch, Texts.Language) = (false, Language.English);

        [Test]
        public void OnAPhone_NothingSpeaksOfKeysOrAMouse([Values] Language language)
        {
            (Texts.IsTouch, Texts.Language) = (true, language);
            foreach (var text in new[] { Texts.Rules, Texts.TurnByHand, Texts.TapAgain })
                Assert.That(new[] { "right button", "right-click", "scroll", "Z takes", "S opens", "chuột", "Phím", "phím", "cuộn", "bấm chuột" }.Where(text.Contains), Is.Empty, text);
            Assert.That(Texts.Rules.Split("\n\n"), Has.Length.EqualTo(11));
            Assert.That(Texts.Rules, Does.Contain(language == Language.English
                ? "Tap a cell to see your stone there, and tap it again to play it. Drag with one finger to move, with two to zoom."
                : "Chạm một ô để thấy quân của bạn ở đó, chạm lần nữa để đánh. Kéo một ngón để di chuyển, hai ngón để phóng to thu nhỏ."));
        }

        [Test]
        public void WithAMouse_TheRulesNameTheKeys() => Assert.That(Texts.Rules, Does.Contain("scroll to zoom, right-click to cancel"));
    }
}
