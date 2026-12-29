using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>The sounds are files, and numbers can say whether they are sound: there, short, not silent, not clipped.</summary>
    public class SoundTests
    {
        static readonly Sound[] Notes = { Sound.Note1, Sound.Note2, Sound.Note3, Sound.Note4, Sound.Note5 };

        static string Here([CallerFilePath] string file = "") => file;
        static readonly string Folder = Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "game", "Assets", "Resources", "Sounds");

        static float[] Samples(Sound sound) => Sounds.Read(Sounds.Files(Folder, sound)[0]);

        [Test]
        public void EverySound_IsShort_NotSilent_AndDoesNotClip([Values] Sound sound)
        {
            var files = Sounds.Files(Folder, sound);
            Assert.That(files, Is.Not.Empty);
            foreach (var samples in files.Select(Sounds.Read))
            {
                Assert.That(samples.Length, Is.InRange(Sounds.Rate / 20, 2 * Sounds.Rate));
                Assert.That(samples.Max(Math.Abs), Is.InRange(.15f, .65f));
                Assert.That(Math.Abs(samples[0]), Is.LessThan(.01f), "it begins without a click");
                Assert.That(Math.Abs(samples[samples.Length - 1]), Is.LessThan(.01f), "it ends without a click");
                // What answers a click is heard at once: no silence before it.
                if (sound != Sound.Travel) Assert.That(samples.Take(Sounds.Rate / 25).Max(Math.Abs), Is.GreaterThan(.1f * samples.Max(Math.Abs)), "it begins at once");
            }
        }

        [Test]
        public void AStone_WasRecordedThreeTimes([Values(Sound.StoneX, Sound.StoneO)] Sound sound) =>
            Assert.That(Sounds.Files(Folder, sound), Has.Count.EqualTo(3));

        [Test]
        public void NoFile_IsLeftOver()
        {
            var known = Enum.GetValues(typeof(Sound)).Cast<Sound>().SelectMany(s => Sounds.Files(Folder, s)).ToList();
            Assert.That(known, Is.EquivalentTo(Directory.GetFiles(Folder, "*.wav")));
            Assert.That(known.Select(f => Convert.ToBase64String(File.ReadAllBytes(f))).Distinct().Count(), Is.EqualTo(known.Count), "two sounds are the same");
        }

        /// <summary>The pitch between two moments, in seconds: where the sound is most like itself a little later.</summary>
        static double Pitch(float[] samples, double from, double to, double low, double high)
        {
            var (first, count) = ((int)(from * Sounds.Rate), (int)((to - from) * Sounds.Rate));
            double Likeness(int lag) => Enumerable.Range(first, count).Sum(i => (double)samples[i] * samples[i + lag]);
            var (shortest, longest) = ((int)(Sounds.Rate / high), (int)(Sounds.Rate / low));
            return (double)Sounds.Rate / Enumerable.Range(shortest, longest - shortest + 1).OrderByDescending(Likeness).First();
        }

        [Test]
        public void TheNotes_AreInTuneWithEachOther()
        {
            var expected = new[] { 523.25, 587.33, 659.25, 783.99, 880 };
            for (var i = 0; i < Notes.Length; i++) Assert.That(Pitch(Samples(Notes[i]), .1, .2, 450, 1000), Is.EqualTo(expected[i]).Within(2).Percent, Notes[i].ToString());
        }

        /// <summary>It is heard while the stone flies through the tunnel, and has to be loudest where that ends.</summary>
        [Test]
        public void TheTravel_GrowsUntilItArrives()
        {
            var samples = Samples(Sound.Travel);
            double Loud(double from) => Math.Sqrt(samples.Skip((int)(from * Sounds.Rate)).Take(Sounds.Rate / 5).Average(s => (double)s * s));
            Assert.That((double)samples.Length / Sounds.Rate, Is.EqualTo(1.75).Within(.1));
            Assert.That(new[] { Loud(0), Loud(.4), Loud(1.45) }, Is.Ordered.Ascending);
        }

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
    }
}
