using System;
using System.Linq;
using System.Text;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>The sounds are made of numbers, so numbers can say whether they are sound: short, not silent, not clipped.</summary>
    public class SoundTests
    {
        static readonly Sound[] Notes = { Sound.Note1, Sound.Note2, Sound.Note3, Sound.Note4, Sound.Note5 };

        /// <summary>How often the wave changes its sign in the first tenth of a second: more for a higher note.</summary>
        static int Crossings(float[] samples) =>
            Enumerable.Range(1, Sounds.Rate / 10 - 1).Count(i => samples[i - 1] < 0 != samples[i] < 0);

        [Test]
        public void EverySound_IsShort_NotSilent_AndDoesNotClip([Values] Sound sound)
        {
            var samples = Sounds.Samples(sound);
            Assert.That(samples.Length, Is.InRange(Sounds.Rate / 100, Sounds.Rate));
            Assert.That(samples.Max(Math.Abs), Is.InRange(.15f, .65f));
            Assert.That(Math.Abs(samples[0]), Is.LessThan(.01f), "it begins without a click");
            Assert.That(Math.Abs(samples[samples.Length - 1]), Is.LessThan(.01f), "it ends without a click");
        }

        [Test]
        public void EverySound_IsTheSameEveryTime([Values] Sound sound)
        {
            // Made twice: what Samples gives is kept, and would be the same as itself whatever it is.
            Assert.That(Sounds.Make(sound), Is.EqualTo(Sounds.Make(sound)));
            Assert.That(Sounds.Samples(sound), Is.EqualTo(Sounds.Make(sound)));
        }

        [Test]
        public void NoTwoSounds_AreTheSame()
        {
            var all = Enum.GetValues(typeof(Sound)).Cast<Sound>().Select(s => string.Join(",", Sounds.Samples(s).Take(4000))).ToList();
            Assert.That(all.Distinct().Count(), Is.EqualTo(all.Count));
        }

        [Test]
        public void TheNotes_GoUp() => Assert.That(Notes.Select(n => Crossings(Sounds.Samples(n))), Is.Ordered.Ascending);

        [Test]
        public void TheKnocks_AreLowerThanTheNotes() =>
            Assert.That(Crossings(Sounds.Samples(Sound.Alert)), Is.LessThan(Crossings(Sounds.Samples(Sound.Note1))));

        [Test]
        public void AStone_SoundsLikeItsSide()
        {
            var start = GameState.Start(TestGame.OneTimeline);
            var afterX = TestGame.Play(start, "0 0 0 0");
            Assert.That(Sounds.Of(start, afterX), Is.EqualTo(new[] { Sound.StoneX }));
            Assert.That(Sounds.Of(afterX, TestGame.Play(afterX, "0 1 0 1")), Is.EqualTo(new[] { Sound.StoneO }));
        }

        [Test]
        public void GoingBackWithACard_SoundsLikeAllThree()
        {
            var before = TestGame.Play(TestGame.Ten);
            Assert.That(Sounds.Of(before, TestGame.Play(before, "0 8 2 0 expand")), Is.EqualTo(new[] { Sound.Timeline, Sound.Card, Sound.StoneX }));
        }

        [Test]
        public void AThreatForTheOtherSide_IsHeard()
        {
            var moves = TestGame.FourToBlock.Split(',');
            var before = TestGame.PlayWith("6,1,1", "6,1,1", string.Join(",", moves.Take(moves.Length - 1)));
            Assert.That(Sounds.Of(before, TestGame.Play(before, moves[moves.Length - 1])), Is.EqualTo(new[] { Sound.StoneX, Sound.Alert }));
        }

        [Test]
        public void TheStoneThatWins_IsOnlyAStone()
        {
            var before = TestGame.PlayWith("0,0,0", "0,0,0", string.Join(",", TestGame.Missed.Split(',').Take(8)));
            var won = TestGame.Play(before, "0 8 3 0");
            Assert.That(won.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(Sounds.Of(before, won), Is.EqualTo(new[] { Sound.StoneX }), "what follows a win is not this move's to say");
        }

        [Test]
        public void Wav_HasTheRightHeader()
        {
            var samples = Sounds.Samples(Sound.Press);
            var wav = Sounds.Wav(samples);
            Assert.That(wav.Length, Is.EqualTo(44 + 2 * samples.Length));
            Assert.That(Encoding.ASCII.GetString(wav, 0, 4) + Encoding.ASCII.GetString(wav, 8, 8), Is.EqualTo("RIFFWAVEfmt "));
            Assert.That((BitConverter.ToInt16(wav, 20), BitConverter.ToInt16(wav, 22), BitConverter.ToInt32(wav, 24), BitConverter.ToInt16(wav, 34)),
                Is.EqualTo(((short)1, (short)1, Sounds.Rate, (short)16)), "PCM, one channel, the rate, 16 bits");
            Assert.That(BitConverter.ToInt32(wav, 40), Is.EqualTo(2 * samples.Length));
        }
    }
}
