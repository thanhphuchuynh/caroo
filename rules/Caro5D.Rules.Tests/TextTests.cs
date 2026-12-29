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
        public void English_IsTheDefault() => Assert.That((Texts.Language, Texts.Play, Texts.Status(GameState.Start(TestGame.OneTimeline))), Is.EqualTo((Language.English, "Play", "X to move")));

        [Test]
        public void EveryErrorAndCard_HasAnEnglishText()
        {
            var state = TestGame.PlayWith("2,1,1", "6,1,1", string.Join(",", TestGame.Ten));
            foreach (var error in Enum.GetValues(typeof(MoveError)).Cast<MoveError>().Where(e => e != MoveError.None))
                IsEnglish(Texts.Of(error, state, Move.Parse("0 4 3 0")));
            Assert.That(Texts.Of(MoveError.NoJumpLeft, state, Move.Parse("0 4 3 0")), Is.EqualTo("You can go back in time 2 times in a game."));
            var puzzle = Play.Puzzles.All[0].Start;
            Assert.That(Texts.Of(MoveError.NoJumpLeft, puzzle, Move.Parse("0 0 3 0")), Is.EqualTo("You cannot go back in time here."));
            Assert.That(Texts.Of(MoveError.BoardAtMax, state, Move.Parse("0 4 3 0")), Is.EqualTo("The board cannot grow any more."));
            Assert.That(Enum.GetValues(typeof(Card)).Cast<Card>().Select(Texts.Of), Is.EqualTo(new[]
                { "No card", "Expand", "Rotate 90°", "Rotate 180°", "Rotate 270°", "Flip left-right", "Flip up-down", "Flip over \\", "Flip over /" }));
        }

        [Test]
        public void EveryFixedText_IsEnglish()
        {
            var texts = typeof(Texts).GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == typeof(string)).ToList();
            Assert.That(texts, Has.Count.GreaterThan(25));
            foreach (var text in texts) IsEnglish((string)text.GetValue(null)!);
            Assert.That(Texts.Rules.Split("\n\n"), Has.Length.EqualTo(6));
        }

        /// <summary>Somebody new reads this before the first game, or does not. So it is short, and says why two boards are played at once.</summary>
        [Test]
        public void TheRules_AreShort_AndSayWhatPlayersAsk()
        {
            Assert.That(Texts.Rules, Has.Length.LessThan(1700));
            foreach (var part in new[]
            {
                "Win\n5 of your stones in a row on one board.",
                "The others are too old, or not yours.",
                "When several boards are due you play them all, or everybody would walk away from the board they are losing.",
                "Go back as often as you like, but only to boards that came after your last jump.",
                "Pass up a win, and from then on only the win pays.",
                "Lose once, and the run is over.",
            }) Assert.That(Texts.Rules, Does.Contain(part));
        }

        /// <summary>Each part has a name and at least two short lines, so that somebody finds what they look for.</summary>
        [Test]
        public void TheRules_AreInParts()
        {
            Assert.That(Texts.RuleParts.Select(p => p.Title), Is.EqualTo(new[] { "Win", "Your turn", "Back in time", "Cards", "Controls", "Points and runs" }));
            foreach (var (title, lines) in Texts.RuleParts)
            {
                Assert.That(lines, Has.Count.InRange(2, 5), title);
                foreach (var line in lines) Assert.That(line, Has.Length.LessThan(200), title);
            }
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
            Assert.That(Preview(string.Join(", ", TestGame.Ten), "0 4 0 2 rot90"), Is.EqualTo(new[]
                { "New board: timeline +1, board 5, next to timeline 0", "Back in time: 5 left", "Next to move: O", "Near wins: X 0, O 0" }));
            Assert.That(Preview(TestGame.Missed, "0 8 3 0 rot90"), Is.EqualTo(new[] { "X wins at once.", "The rotation card is not used up." }));
        }

        [Test]
        public void OtherSentences_InEnglish()
        {
            var state = TestGame.Play(TestGame.Ten);
            Assert.That(Texts.WentBack, Is.EqualTo("back in time"));
            Assert.That(Texts.Todo(TestGame.Play("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 2 0, 1 4 -1 0, 0 4 2 0".Split(", "))), Is.EqualTo("2 boards to play"));

            var session = new Session(TestGame.PlayWith("6,0,0", "6,1,1", "0 0 0 0, 0 1 1 1"));
            session.Click(new Spot(0, 0, new Cell(2, 0)));
            Assert.That(Texts.Locked(session.State, session.Pending!), Is.EqualTo(new[] { "Expand, rotate, flip: No card left." }));
        }

        [Test]
        public void Tip_SaysWhatABoardIsFor()
        {
            var state = TestGame.Play("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0".Split(", "));
            Assert.That(Texts.Tip(state, 1, 3), Is.Null, "to play now");
            Assert.That(Texts.Tip(state, 0, 4), Is.EqualTo("waiting for NOW"));
            Assert.That(Texts.Tip(state, 0, 1), Is.EqualTo("go back in time to here"));
            Assert.That(Texts.Tip(state, 0, 2), Is.EqualTo("only X can go back here"));
        }

        [Test]
        public void Danger_NamesTheThreatOfTheOpponent()
        {
            var state = TestGame.PlayWith("6,1,1", "6,1,1", "0 0 0 0, 0 1 -3 3, 0 2 1 0, 0 3 -2 3, 0 4 3 -3, 0 5 -1 3, 0 6 2 -3");
            Assert.That(Texts.Danger(state), Is.Empty);
            state = state.TryApply(Move.Parse("0 7 0 3")).State;
            Assert.That(Texts.Danger(state), Is.EqualTo("O can win next turn on timeline 0"));
            var away = TestGame.PlayWith("6,1,1", "6,1,1", "0 0 0 0, 0 1 -3 3, 0 2 1 0, 0 3 -2 3, 0 4 3 -3, 0 5 -1 3, 0 6 2 -3, 0 7 0 3, 0 0 3 3, 1 1 2 2");
            Assert.That(away.ToMove, Is.EqualTo(Side.X));
            Assert.That(Texts.Danger(away), Is.EqualTo("Timeline 0: O needs 1 more stone on board 8, which is waiting"));
        }

        /// <summary>The win that the lesson teaches needs one stone on each board, so it has to be announced like any other.</summary>
        [Test]
        public void DangerAndChance_KnowTheWinWithOneStoneOnEachBoard()
        {
            var state = TestGame.Play("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0".Split(", "));
            Assert.That(Texts.Danger(state), Is.EqualTo("X can win next turn over timelines 0 and +1, a stone on each"));
            Assert.That(Texts.Chance(state), Is.Empty);
            state = state.TryApply(Move.Parse("1 3 3 3")).State;
            Assert.That(Texts.Danger(state), Is.Empty);
            Assert.That(Texts.Chance(state), Is.EqualTo("X can win now over timelines 0 and +1, a stone on each"));
            Assert.That(Texts.Chance(state.TryApply(Move.Parse("0 4 2 0")).State), Is.EqualTo("X can win now over timelines 0 and +1"));
        }

        [Test]
        public void DangerAndChance_NameEveryPlace_OneAfterTheOther()
        {
            // X has a four on timeline 0, and a row over the other two that needs a stone on each.
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), NearWinTests.TwoPlaces.Split(','));
            Assert.That(NearWins.Closest(state, Side.X).Count, Is.EqualTo(2));
            Assert.That(Texts.Danger(state), Is.EqualTo("X can win next turn on timeline 0 (1/2)"));
            Assert.That(Texts.Danger(state, 1), Is.EqualTo("X can win next turn over timelines +1 and +2, a stone on each (2/2)"));
            Assert.That(Texts.Danger(state, 2), Is.EqualTo(Texts.Danger(state)), "and again from the first one on");
        }

        [Test]
        public void Chance_SaysWhenItIsAJump()
        {
            var state = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed);
            Assert.That(Texts.Chance(state), Is.EqualTo("X can win now, back on board 8 of timeline 0"));
        }

        /// <summary>Whatever the marks on the boards show, the strip says it, and nothing else.</summary>
        [Test]
        public void DangerAndChance_AgreeWithTheMarks()
        {
            foreach (var state in NearWinTests.Positions.Value)
            {
                var side = state.ToMove!.Value;
                Assert.That(Texts.Chance(state) != "", Is.EqualTo(NearWins.Of(state, side).Count + NearWins.Waiting(state, side).Count > 0), GameRecord.Write(state));
                Assert.That(Texts.Danger(state) != "", Is.EqualTo(NearWins.Of(state, side.Opponent()).Count + NearWins.Waiting(state, side.Opponent()).Count > 0), GameRecord.Write(state));
                Assert.That(Texts.Chance(state).Contains("now"), Is.EqualTo(NearWins.Of(state, side).Count > 0), GameRecord.Write(state));
            }
        }

        [Test]
        public void How_SaysWhereTheRowIs()
        {
            Assert.That(Texts.How(TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0")), Is.EqualTo("5 in a row on timeline +1"));
            Assert.That(Texts.How(TestGame.Play("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 3 3, 0 4 2 0, 1 4 -1 0".Split(", "))), Is.EqualTo("3 on timeline 0 + 2 on timeline +1"));
            Assert.That(Texts.How(GameState.Start(TestGame.OneTimeline)), Is.Empty);
        }

        [Test]
        public void Preview_CountsWhatWaits()
        {
            var lines = Preview("0 0 0 0, 0 1 -3 3, 0 2 1 0, 0 3 -2 3, 0 4 3 -3, 0 5 -1 3, 0 6 2 -3, 0 7 0 3", "0 0 3 3");
            Assert.That(lines[lines.Length - 1], Is.EqualTo("On waiting boards: X 0, O 1"));
        }

        [TestCase(NotALineTests.BlockedBelow, "The row over timelines 0 and +1 does not win: O blocks it on timeline 0.")]
        [TestCase(NotALineTests.WithInheritedStone, "The row over timelines 0 and +1 does not win: there is an inherited stone on timeline +1.")]
        [TestCase(NotALineTests.FourAndOne, "The row over timelines 0 and +1 does not win: it must be 3 stones side by side joined to 2.")]
        public void RowsThatDoNotCount_InEnglish(string moves, string text) =>
            Assert.That(Texts.Of(NotALineTests.AtLastStone(NotALineTests.Play(moves))!), Is.EqualTo(text));

        [Test]
        public void AfterAGame() =>
            Assert.That(new[] { Texts.PlayAgain, Texts.PlayFirstGame, Texts.Practice, Texts.Try(Level.Normal), Texts.Of(Level.Normal, new Tally(12, 7, 3, 5)) }, Is.EqualTo(new[]
            {
                "Play again", "Play the first game", "Practice game, not counted", "Try Normal", "Normal · won 12, lost 7 · streak 3",
            }));

        [Test]
        public void AfterALostGame() =>
            Assert.That(new[] { Texts.BackTo(14), Texts.Slipped(14), Texts.Hint }, Is.EqualTo(new[]
            {
                "Back to board 14", "From board 14 on the computer could force the win. Try something else.", "Hint",
            }));

        [Test]
        public void Puzzles() =>
            Assert.That(new[]
            {
                Texts.Puzzles, Texts.Puzzle(4, 2), Texts.Puzzle(1, 1), Texts.Solved, Texts.Refuted, Texts.NoTurnLeft, Texts.Retry, Texts.NextPuzzle, Texts.SolvedCount(3, 12),
            }, Is.EqualTo(new[]
            {
                "Puzzles", "Puzzle 4: win in 2 turns", "Puzzle 1: win in this turn", "Solved!", "O gets out of it. Two threats at once are needed.",
                "No turn left. The row has to be finished in this turn.", "Try again", "Next puzzle", "3 of 12 solved",
            }));

        [Test]
        public void TheHintOfAPuzzle_NamesTheCard_AndOsWinIsSaid() =>
            Assert.That(new[] { Texts.HintWith(Card.Expand), Texts.HintWith(Card.FlipAntiDiagonal), Texts.OWinsFirst }, Is.EqualTo(new[]
            {
                "Play it with the card Expand.", $"Play it with the card {Texts.Of(Card.FlipAntiDiagonal)}.", "O finishes a row first.",
            }));

        [Test]
        public void EveryGroupOfPuzzles_HasANameAndALine()
        {
            var groups = Enum.GetValues(typeof(PuzzleGroup)).Cast<PuzzleGroup>().ToList();
            Assert.That(groups.Select(Texts.NameOf), Is.EqualTo(new[] { "Join two boards", "Force the win", "Go back in time", "Play a card" }));
            Assert.That(groups.Select(Texts.About), Is.EqualTo(new[] { "win in 1 turn", "win in 2 turns", "only going back wins in time", "expand or rotate" }));
        }

        [Test]
        public void EveryLevel_HasAName() =>
            Assert.That(Enum.GetValues(typeof(Level)).Cast<Level>().Select(Texts.NameOf), Is.EqualTo(new[] { "Easy", "Normal", "Hard" }));
    }
}
