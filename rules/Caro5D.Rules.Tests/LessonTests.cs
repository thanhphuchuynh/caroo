using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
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
            Assert.That(texts, Is.GreaterThanOrEqualTo(4));
            Assert.That(lesson.Session.State.WinningLine!.IsCross);
            Assert.That((lesson.Targets.Count, lesson.Reply), Is.EqualTo((0, (Move?)null)));
            Assert.That(lesson.Text, Is.Not.EqualTo(last));
        }
    }
}
