using System;
using System.Linq;
using System.Reflection;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>English is what everybody gets who has not chosen a language.</summary>
    public class TextTests
    {
        [Test]
        public void English_IsTheDefault() => Assert.That((Texts.Language, Texts.Play, Texts.Status(GameState.Start(GameSetup.Default))), Is.EqualTo((Language.English, "Play", "X to move")));

        [Test]
        public void EveryErrorAndCard_HasAnEnglishText()
        {
            var state = TestGame.PlayWith("2,1,1", "6,1,1", string.Join(",", TestGame.Ten));
            foreach (var error in Enum.GetValues(typeof(MoveError)).Cast<MoveError>().Where(e => e != MoveError.None))
                IsEnglish(Texts.Of(error, state, Move.Parse("0 4 3 0")));
            Assert.That(Texts.Of(MoveError.NotEnoughEnergy, state, Move.Parse("0 4 3 0")), Is.EqualTo("Costs 3 energy, you have 2."));
            Assert.That(Enum.GetValues(typeof(Card)).Cast<Card>().Select(Texts.Of), Is.EqualTo(new[]
                { "No card", "Expand", "Rotate 90°", "Rotate 180°", "Rotate 270°", "Flip left-right", "Flip up-down", "Flip over \\", "Flip over /" }));
        }

        [Test]
        public void EveryFixedText_IsEnglish()
        {
            var texts = typeof(Texts).GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == typeof(string)).ToList();
            Assert.That(texts, Has.Count.GreaterThan(25));
            foreach (var text in texts) IsEnglish((string)text.GetValue(null)!);
            Assert.That(Texts.Rules.Split("\n\n"), Has.Length.EqualTo(9));
        }

        static void IsEnglish(string text)
        {
            Assert.That(text, Is.Not.Empty);
            Assert.That(text.All(c => c < 128 || c == '°'), text);
        }

        static string[] Preview(string start, string move)
        {
            var parsed = Move.Parse(move);
            var session = new Session(TestGame.PlayWith("6,1,1", "6,1,1", start));
            session.Want(Card.Expand);
            session.Click(new Spot(parsed.Timeline, parsed.Board, parsed.Cell));
            session.ChooseCard(parsed.Card);
            return Texts.Preview(session.State, session.Pending!).ToArray();
        }

        [Test]
        public void Preview_InEnglish()
        {
            Assert.That(Preview(TestGame.Trick + "1 3 -1 0, 0 4 -1 1, 1 4 1 1, 0 5 2 2, 1 5 2 0", "0 4 0 2 rot90"), Is.EqualTo(new[]
                { "New board: timeline +2, board 5, next to timeline +1", "Energy of X: 5, then 4", "Next to move: O", "Near wins: X 0, O 0" }));
            Assert.That(Preview(TestGame.Missed, "0 8 3 0 rot90"), Is.EqualTo(new[] { "X wins at once.", "The rotation card is not used up." }));
        }

        [Test]
        public void OtherSentences_InEnglish()
        {
            var state = TestGame.Play(TestGame.Ten);
            Assert.That(Texts.Price(state, 0, 4), Is.EqualTo("3 energy"));
            Assert.That(Texts.Price(TestGame.PlayWith("2,1,1", "6,1,1", string.Join(",", TestGame.Ten)), 0, 4), Is.EqualTo("costs 3, you have 2"));
            Assert.That(Texts.Spent(3), Is.EqualTo("back, 3 energy"));
            Assert.That(Texts.Todo(TestGame.Play("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 2 0, 1 4 -1 0, 0 4 2 0".Split(", "))), Is.EqualTo("2 boards to play"));

            var session = new Session(TestGame.PlayWith("6,0,0", "6,1,1", "0 0 0 0, 0 1 1 1"));
            session.Click(new Spot(0, 0, new Cell(2, 0)));
            Assert.That(Texts.Locked(session.State, session.Pending!), Is.EqualTo(new[] { "Expand, rotate, flip: No card left." }));
        }

        [TestCase(NotALineTests.BlockedBelow, "This row does not count yet: O blocks it on timeline 0.")]
        [TestCase(NotALineTests.WithInheritedStone, "This row does not count yet: there is an inherited stone on timeline +1.")]
        [TestCase(NotALineTests.FourAndOne, "This row does not count yet: it must be 3 stones joined to 2.")]
        public void RowsThatDoNotCount_InEnglish(string moves, string text) =>
            Assert.That(Texts.Of(NotALineTests.AtLastStone(NotALineTests.Play(moves))!), Is.EqualTo(text));
    }
}
