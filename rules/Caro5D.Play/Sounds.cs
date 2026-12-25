using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Caro5D.Rules;

namespace Caro5D.Play
{
    public enum Sound { StoneX, StoneO, Timeline, Card, Erase, Alert, Press, Win, Lose, Note1, Note2, Note3, Note4, Note5, Coin, Purchase }

    /// <summary>
    /// The sounds of the game, made of numbers: a pencil on paper, tape, a rubber, knocks on the desk and a few notes. There
    /// are no recordings, so nothing has to be licensed, and every sound is the same on every computer.
    /// </summary>
    public static class Sounds
    {
        /// <summary>Samples in a second. One channel.</summary>
        public const int Rate = 44100;

        const double C4 = 261.63, E4 = 329.63, C5 = 523.25, D5 = 587.33, E5 = 659.25, G5 = 783.99, A5 = 880.00, C6 = 1046.50, E6 = 1318.51, G6 = 1567.98;

        static readonly ConcurrentDictionary<Sound, float[]> made = new ConcurrentDictionary<Sound, float[]>();

        /// <summary>The same array every time. Nobody may change it.</summary>
        public static float[] Samples(Sound sound) => made.GetOrAdd(sound, Make);

        /// <summary>
        /// What a move sounds like, in the order to play it: tape for a new timeline, paper for a card, the pencil of the
        /// side, and two knocks when the other side now has something to stop. What comes after a win is not said here.
        /// </summary>
        public static IReadOnlyList<Sound> Of(GameState before, GameState after)
        {
            var step = new Step(before, after);
            var sounds = new List<Sound>();
            if (step.IsJump) sounds.Add(Sound.Timeline);
            if (step.Turn != Card.None || after.ExpandCards(step.Side) < before.ExpandCards(step.Side)) sounds.Add(Sound.Card);
            sounds.Add(step.Side == Side.X ? Sound.StoneX : Sound.StoneO);
            if (after.ToMove == step.Side.Opponent() && NearWins.Of(after, step.Side).Count > 0) sounds.Add(Sound.Alert);
            return sounds;
        }

        /// <summary>A file to listen to: 16 bit PCM.</summary>
        public static byte[] Wav(float[] samples)
        {
            var bytes = new MemoryStream();
            var file = new BinaryWriter(bytes);
            void Name(string name) => file.Write(Encoding.ASCII.GetBytes(name));

            Name("RIFF");
            file.Write(36 + 2 * samples.Length);
            Name("WAVEfmt ");
            file.Write(16);
            file.Write((short)1);
            file.Write((short)1);
            file.Write(Rate);
            file.Write(2 * Rate);
            file.Write((short)2);
            file.Write((short)16);
            Name("data");
            file.Write(2 * samples.Length);
            foreach (var sample in samples) file.Write((short)Math.Round(32767 * Math.Max(-1, Math.Min(1, sample))));
            return bytes.ToArray();
        }

        internal static float[] Make(Sound sound)
        {
            switch (sound)
            {
                // Two quick strokes that cross, and one round one.
                case Sound.StoneX: return Finish(.45f, (0, Stroke(.07, 11)), (.105, Stroke(.07, 23)));
                case Sound.StoneO: return Finish(.4f, (0, Wobble(Stroke(.17, 37), 11, .35)));

                // Tape pulled off the roll: it rattles, faster and faster.
                case Sound.Timeline: return Finish(.5f, (0, Ratchet(BandPass(Noise(.26, 41), 900, 5000), 30, 90)));

                // A sheet turned over, and put down.
                case Sound.Card: return Finish(.4f, (0, Swell(LowPass(Noise(.12, 53), 4000, 700), .02, .06)), (.1, Knock(520, .04, .010)));

                // A rubber, three times.
                case Sound.Erase: return Finish(.3f, (0, Rub(61)), (.105, Rub(67)), (.21, Rub(71)));

                case Sound.Alert: return Finish(.5f, (0, LowKnock()), (.15, LowKnock()));
                case Sound.Press: return Finish(.2f, (0, Knock(900, .02, .004)));

                case Sound.Note1: return Finish(.45f, (0, Note(C5, .26, .09)));
                case Sound.Note2: return Finish(.45f, (0, Note(D5, .26, .09)));
                case Sound.Note3: return Finish(.45f, (0, Note(E5, .26, .09)));
                case Sound.Note4: return Finish(.45f, (0, Note(G5, .26, .09)));
                case Sound.Note5: return Finish(.45f, (0, Note(A5, .26, .09)));
                case Sound.Win: return Finish(.5f, (0, Note(C5, .5, .22)), (.03, Note(E5, .5, .22)), (.06, Note(G5, .5, .22)), (.09, Note(C6, .5, .22)));

                // A coin for points: one ping, higher than the notes of a win and gone at once, because several come in a row.
                // Something bought is two of them, going up.
                case Sound.Coin: return Finish(.3f, (0, Note(E6, .09, .03)));
                case Sound.Purchase: return Finish(.35f, (0, Note(C6, .12, .04)), (.1, Note(G6, .12, .05)));
                default: return Finish(.3f, (0, Note(E4, .22, .12)), (.2, Note(C4, .24, .14)));
            }
        }

        static int Count(double seconds) => (int)(seconds * Rate);

        /// <summary>The same noise for the same seed, between -1 and 1.</summary>
        static float[] Noise(double seconds, uint seed)
        {
            var samples = new float[Count(seconds)];
            for (var i = 0; i < samples.Length; i++)
            {
                seed = seed * 1664525 + 1013904223;
                samples[i] = (seed >> 8) / 8388608f - 1;
            }
            return samples;
        }

        /// <summary>Takes the highs away, above a pitch that may glide from one value to another.</summary>
        static float[] LowPass(float[] samples, double from, double to = 0)
        {
            var result = new float[samples.Length];
            var last = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var pitch = to == 0 ? from : from + (to - from) * i / samples.Length;
                last += (float)(1 - Math.Exp(-2 * Math.PI * pitch / Rate)) * (samples[i] - last);
                result[i] = last;
            }
            return result;
        }

        /// <summary>Keeps what lies between two pitches. The highs are taken away twice, or the hiss would be harsh.</summary>
        static float[] BandPass(float[] samples, double low, double high)
        {
            var kept = LowPass(LowPass(samples, high), high);
            var lows = LowPass(kept, low);
            for (var i = 0; i < kept.Length; i++) kept[i] -= lows[i];
            return kept;
        }

        /// <summary>Louder over the first seconds, softer over the last.</summary>
        static float[] Swell(float[] samples, double rise, double fall)
        {
            var (up, down) = (Math.Max(1, Count(rise)), Math.Max(1, Count(fall)));
            for (var i = 0; i < samples.Length; i++)
                samples[i] *= Math.Min(1f, Math.Min((float)i / up, (float)(samples.Length - 1 - i) / down));
            return samples;
        }

        /// <summary>A pencil on paper: a hiss that the grain of the paper makes uneven.</summary>
        static float[] Stroke(double seconds, uint seed)
        {
            var hiss = BandPass(Noise(seconds, seed), 1200, 3800);
            var grain = LowPass(Noise(seconds, seed + 1), 140);
            for (var i = 0; i < hiss.Length; i++) hiss[i] *= .5f + 6 * Math.Abs(grain[i]);
            return Swell(hiss, .008, .02);
        }

        static float[] Wobble(float[] samples, double perSecond, double depth)
        {
            for (var i = 0; i < samples.Length; i++) samples[i] *= (float)(1 + depth * Math.Sin(2 * Math.PI * perSecond * i / Rate));
            return samples;
        }

        /// <summary>Chops the sound into clicks that come faster and faster, and get louder.</summary>
        static float[] Ratchet(float[] samples, double from, double to)
        {
            var turn = 0.0;
            for (var i = 0; i < samples.Length; i++)
            {
                var along = (double)i / samples.Length;
                turn += (from + (to - from) * along) / Rate;
                samples[i] *= (float)((turn % 1 < .45 ? 1 : .12) * (.6 + .4 * along));
            }
            return Swell(samples, .004, .03);
        }

        static float[] Rub(uint seed) => Swell(LowPass(Noise(.08, seed), 1400), .03, .04);

        /// <summary>A sine that dies away: something hard on wood.</summary>
        static float[] Knock(double pitch, double seconds, double dies)
        {
            var samples = new float[Count(seconds)];
            for (var i = 0; i < samples.Length; i++)
            {
                var time = (double)i / Rate;
                samples[i] = (float)(Math.Sin(2 * Math.PI * pitch * time) * Math.Exp(-time / dies));
            }
            return samples;
        }

        static float[] LowKnock()
        {
            var (low, high) = (Knock(170, .06, .018), Knock(340, .06, .012));
            for (var i = 0; i < low.Length; i++) low[i] += .4f * high[i];
            return low;
        }

        /// <summary>A bar of a toy xylophone: the note, and a bright overtone that is gone at once.</summary>
        static float[] Note(double pitch, double seconds, double dies)
        {
            var (note, bright) = (Knock(pitch, seconds, dies), Knock(4 * pitch, seconds, .02));
            for (var i = 0; i < note.Length; i++) note[i] += .3f * bright[i];
            return note;
        }

        /// <summary>Lays the parts over each other, each at its time in seconds, fades both ends, and makes it this loud at its loudest.</summary>
        static float[] Finish(float peak, params (double At, float[] Samples)[] parts)
        {
            var length = 0;
            foreach (var (at, samples) in parts) length = Math.Max(length, Count(at) + samples.Length);
            var all = new float[length];
            foreach (var (at, samples) in parts)
                for (var i = 0; i < samples.Length; i++) all[Count(at) + i] += samples[i];

            var fade = Count(.003);
            var loudest = 0f;
            for (var i = 0; i < all.Length; i++)
            {
                all[i] *= Math.Min(1f, Math.Min((float)i / fade, (float)(all.Length - 1 - i) / fade));
                loudest = Math.Max(loudest, Math.Abs(all[i]));
            }
            for (var i = 0; i < all.Length; i++) all[i] *= peak / loudest;
            return all;
        }
    }
}
