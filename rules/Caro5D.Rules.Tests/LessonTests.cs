using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    [NonParallelizable]
    public class LessonTests
    {
        /// <summary>Plays the lesson as somebody does who clicks on the marked cells, the last or the first one of them.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheLesson_EndsWithARowOverTwoTimelines(bool takesLast)
        {
            var lesson = new Lesson();
            var texts = 0;
            var last = "";
            while (lesson.Session.State.Result == GameResult.InProgress)
            {
                if (lesson.Reply is Move reply)
                {
                    Assert.That(lesson.Targets, Is.Empty);
                    lesson.PlayReply();
                    Assert.That(lesson.Session.State.History.Last().ToString(), Is.EqualTo(reply.ToString()));
                    continue;
                }
                var target = takesLast ? lesson.Targets.Last() : lesson.Targets.First();
                Assert.That(lesson.Allows(target));
                Assert.That(lesson.Allows(new Spot(target.Timeline, target.Board, new Cell(target.Cell.X, target.Cell.Y - 2))), Is.False);
                if (lesson.Text != last) texts++;
                last = lesson.Text;
                lesson.Session.Click(target);
                if (lesson.Session.Pending == null) continue;
                Assert.That(lesson.Text, Is.Not.EqualTo(last), "a preview is explained");
                lesson.Session.Confirm();
            }
            Assert.That(texts, Is.GreaterThanOrEqualTo(7));
            Assert.That(lesson.Session.State.WinningLine!.IsCross);
            // It goes back twice, so the first timeline of the learner drifts away before the row is made.
            Assert.That(lesson.Session.State.Timelines.Select(t => t.Id), Is.EqualTo(new[] { 0, 2 }));
            Assert.That(lesson.Session.State.DriftedAway, Is.EqualTo(1));
            Assert.That((lesson.Targets.Count, lesson.Reply), Is.EqualTo((0, (Move?)null)));
            Assert.That(lesson.Text, Is.Not.EqualTo(last));
        }

        /// <summary>The second time there are boards that are too old, and the lesson says how to tell them apart.</summary>
        [TestCase(Language.English, "Those without a white frame are older than your last jump", "+1 drifts away")]
        [TestCase(Language.Vietnamese, "Bàn không có khung trắng là bàn cũ hơn lần nhảy trước", "+1 trôi đi")]
        public void TheSecondJump_TeachesTheTimeMachine(Language language, string dark, string drifts)
        {
            Texts.Language = language;
            var lesson = new Lesson();
            for (var jumps = 0; ;)
            {
                var state = lesson.Session.State;
                if (lesson.Reply != null)
                {
                    lesson.PlayReply();
                    continue;
                }
                var target = lesson.Targets[0];
                var isJump = state.IsOld(target.Timeline, target.Board);
                if (isJump && ++jumps == 2)
                {
                    Assert.That(state.IsOpen(Side.X, target.Timeline, target.Board));
                    Assert.That(state.Timelines.SelectMany(t => t.Boards.Where(b => state.IsOld(t.Id, b.Number) && !state.Reaches(Side.X, b))), Is.Not.Empty);
                    Assert.That(lesson.Text, Does.Contain(dark));
                    lesson.Session.Click(target);
                    Assert.That(lesson.Text, Does.Contain(drifts));
                    return;
                }
                lesson.Session.Click(target);
                if (isJump) lesson.Session.Confirm();
            }
        }

        [TearDown]
        public void BackToEnglish() => Texts.Language = Language.English;
    }
}
