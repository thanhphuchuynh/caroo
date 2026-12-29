using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Caro5D.Play;

namespace Caro5D.Lab
{
    /// <summary>
    /// The sound of the trailer: a tune for vibraphone, marimba, piano and drums, played on the recordings that
    /// game/Sounds/make.py puts into game/out/instruments, and the sounds of the game where the film has them. Strings and wind
    /// are made of numbers. It is called from the folder game.
    /// It has 100 beats a minute and 27 bars, and follows the scenes of SelfCheck.Film: a quiet game, a stop when it is lost,
    /// the same music backwards, and then the whole band.
    /// </summary>
    static class Film
    {
        const int Rate = Sounds.Rate;
        const double Beat = .6;
        const int Bars = 27;

        /// <summary>As in Speaker: the scale that things climb which come one after the other.</summary>
        static readonly double[] steps = { 1, 9 / 8.0, 5 / 4.0, 4 / 3.0, 3 / 2.0, 5 / 3.0, 15 / 8.0, 2 };

        /// <summary>Two channels that things are added to.</summary>
        sealed class Track
        {
            public readonly float[] Left, Right;

            public Track(int length) => (Left, Right) = (new float[length], new float[length]);

            /// <param name="pan">From -1, left, to 1, right.</param>
            public void Add(int at, double sample, double pan)
            {
                if (at < 0 || at >= Left.Length) return;
                Left[at] += (float)(sample * Math.Sqrt((1 - pan) / 2));
                Right[at] += (float)(sample * Math.Sqrt((1 + pan) / 2));
            }

            public void Mix(Track other, double gain)
            {
                for (var i = 0; i < Left.Length; i++) (Left[i], Right[i]) = ((float)(Left[i] + gain * other.Left[i]), (float)(Right[i] + gain * other.Right[i]));
            }
        }

        static readonly int length = (int)((Bars * 4 * Beat + 1.5) * Rate);
        static readonly Random dice = new Random(5);

        // Drums stay as they are, the band makes room for the kick, and the room answers to what is sent to it.
        static readonly Track drums = new Track(length), band = new Track(length), room = new Track(length);
        static readonly List<double> kicks = new List<double>();

        static readonly Dictionary<string, float[]> recordings = Directory.Exists("out/instruments")
            ? Directory.GetFiles("out/instruments", "*.wav").ToDictionary(f => Path.GetFileNameWithoutExtension(f)!, Sounds.Read) : new Dictionary<string, float[]>();

        /// <summary>Plays a recording, so much faster and higher.</summary>
        /// <param name="late">Seconds from the beat to its first sample. Less than nothing to begin before it.</param>
        static void Play(Track to, string name, double beat, double seconds, double gain, double pan, double wet, double speed = 1, double late = 0)
        {
            var samples = recordings[name];
            var from = (int)((beat * Beat + late) * Rate);
            var count = Math.Min((int)(seconds * Rate), (int)((samples.Length - 1) / speed));
            for (var i = 0; i < count; i++)
            {
                var (whole, part) = ((int)(i * speed), (float)(i * speed % 1));
                var sample = gain * (samples[whole] * (1 - part) + samples[whole + 1] * part) * Math.Min(1, (count - i) / (.04 * Rate));
                to.Add(from + i, sample, pan);
                if (wet > 0) room.Add(from + i, sample * wet, pan * .6);
            }
        }

        /// <summary>Plays a note on the recording that is nearest to it: vibes-72 sounds the note 72.</summary>
        static void Note(string instrument, double beat, int note, double seconds, double gain, double pan, double wet)
        {
            var near = recordings.Keys.Where(k => k.StartsWith(instrument + "-", StringComparison.Ordinal)).Select(k => int.Parse(k.Substring(instrument.Length + 1), CultureInfo.InvariantCulture)).OrderBy(k => Math.Abs(k - note)).First();
            Play(band, $"{instrument}-{near}", beat, seconds, gain, pan, wet, Math.Pow(2, (note - near) / 12.0));
        }

        static double Pitch(int note) => 440 * Math.Pow(2, (note - 69) / 12.0);
        static double Noise() => 2 * dice.NextDouble() - 1;

        /// <summary>Adds a voice: what it sounds like at each moment since it began.</summary>
        static void Voice(Track to, double beat, double seconds, double gain, double pan, double wet, Func<double, double> sound)
        {
            var (from, count) = ((int)(beat * Beat * Rate), (int)(seconds * Rate));
            for (var i = 0; i < count; i++)
            {
                var t = (double)i / Rate;
                // Nothing begins or ends with a click.
                var sample = gain * sound(t) * Math.Min(1, Math.Min(t / .002, (seconds - t) / .02));
                to.Add(from + i, sample, pan);
                if (wet > 0) room.Add(from + i, sample * wet, pan * .6);
            }
        }

        static double Sine(double turns) => Math.Sin(2 * Math.PI * turns);

        static void Marimba(double beat, int note, double gain = .2, double pan = 0, double wet = .25) => Note("marimba", beat, note, .8, .7 * gain, pan, wet);

        /// <summary>A vibraphone. It carries the tune.</summary>
        static void Bell(double beat, int note, double gain = .13, double pan = .12, double wet = .5) => Note("vibes", beat, note, 1.5, .85 * gain, pan, .7 * wet);

        static void Bass(double beat, int note, double beats, double gain = .3)
        {
            Note("piano", beat, note, beats * Beat + .05, .8 * gain, 0, .05);
            // The strings of a small piano are thin so far down.
            var f = Pitch(note);
            Voice(band, beat, beats * Beat, .7 * gain, 0, 0, t => Sine(f * t) * Math.Exp(-t / .7));
        }

        /// <summary>Strings far away: every note three times, a little out of tune, and slowly coming and going.</summary>
        static void Pad(double beat, double beats, double gain, params int[] notes)
        {
            foreach (var note in notes)
                foreach (var (cents, pan) in new[] { (-7, -.7), (0, 0.0), (8, .7) })
                {
                    var f = Pitch(note) * Math.Pow(2, cents / 1200.0);
                    var seconds = beats * Beat + .5;
                    var start = dice.NextDouble();
                    Voice(band, beat, seconds, gain / 3, pan, .5, t =>
                    {
                        var shape = Math.Min(1, t / .35) * Math.Min(1, (seconds - t) / .6);
                        double sum = 0;
                        for (var k = 1; k <= 6; k++) sum += Sine(k * f * t + k * start) / (k * k * .8 + .2);
                        return shape * sum * (1 + .15 * Sine(.35 * t + start));
                    });
                }
        }

        static void Kick(double beat, double gain = .75)
        {
            kicks.Add(beat);
            Play(drums, "kick", beat, .34, 1.1 * gain, 0, .03);
            var turn = 0.0;
            Voice(drums, beat, .34, .95 * gain, 0, 0, t =>
            {
                turn += (47 + 120 * Math.Exp(-t / .028)) / Rate;
                return Sine(turn) * Math.Exp(-t / .13);
            });
        }

        static void Snare(double beat, double gain = .3) => Play(drums, "snare", beat, .3, 2.2 * gain, .05, .22);

        /// <param name="seconds">A long one is a cymbal, a short one a shaker.</param>
        static void Hat(double beat, double gain = .1, double seconds = .03, double pan = .25) => Play(drums, seconds > .03 ? "hat" : "shaker", beat, .15, 1.6 * gain, pan, .06);

        /// <summary>A clock: tick, tock, on a block of wood.</summary>
        static void Tick(double beat, bool isTock, double gain = .16) => Play(drums, "tick", beat, .2, 1.8 * gain, isTock ? .3 : -.3, .5, isTock ? .8 : 1.06);

        /// <summary>Something large falls onto the desk.</summary>
        static void Boom(double beat, double gain = .8)
        {
            var turn = 0.0;
            var low = 0.0;
            Play(drums, "boom", beat, 2.4, .8 * gain, 0, .4);
            Voice(drums, beat, 1.8, .8 * gain, 0, .4, t =>
            {
                turn += (34 + 50 * Math.Exp(-t / .09)) / Rate;
                low += .12 * (Noise() - low);
                return Sine(turn) * Math.Exp(-t / .5) + 1.4 * low * Math.Exp(-t / .16);
            });
        }

        /// <summary>Wind that gets higher and louder until the next scene, and a cymbal for the last two seconds.</summary>
        static void Rise(double beat, double beats, double gain = .3)
        {
            double low = 0, lower = 0;
            var seconds = beats * Beat;
            Play(drums, "rise", beat + beats, LoudestAfter("rise") + .05, 1.4 * gain, 0, .3, 1, -LoudestAfter("rise"));
            Voice(drums, beat, seconds, .6 * gain, 0, .3, t =>
            {
                var along = t / seconds;
                low += (.03 + .5 * along * along) * (Noise() - low);
                lower += (.01 + .16 * along * along) * (low - lower);
                return 2.2 * (low - lower) * along * along * (1 + .3 * Sine((4 + 12 * along) * t));
            });
        }

        /// <summary>How many seconds a recording takes to its loudest moment.</summary>
        static double LoudestAfter(string name)
        {
            var samples = recordings[name];
            return (double)Array.FindIndex(samples, s => Math.Abs(s) > .95) / Rate;
        }

        // ---- The piece.

        /// <summary>The bass note and the chord of each bar.</summary>
        static readonly (int Bass, int[] Chord)[] harmony =
        {
            Am, F, E, Am, Am, Am, F, C, Dm, F, C, G, Am, C, F, G, Am, F, Am, F, C, G, Am, F, C, F, C,
        };

        static (int, int[]) Am => (33, new[] { 57, 60, 64 });
        static (int, int[]) F => (29, new[] { 57, 60, 65 });
        static (int, int[]) E => (28, new[] { 56, 59, 64 });
        static (int, int[]) C => (36, new[] { 55, 60, 64 });
        static (int, int[]) Dm => (38, new[] { 57, 62, 65 });
        static (int, int[]) G => (31, new[] { 55, 59, 62 });

        /// <summary>The tune over four bars of Am, F, C and G: beat, note.</summary>
        static readonly (double At, int Note)[] tune =
        {
            (0, 76), (1, 79), (1.5, 81), (2, 76), (3, 74), (4, 72), (5, 74), (5.5, 76), (6, 72), (7, 69),
            (8, 67), (9, 72), (9.5, 74), (10, 76), (11, 79), (12, 74), (13.5, 76), (14, 74), (15, 71),
        };

        static void Tune(double beat, int from, int to, double gain, int higher = 0)
        {
            foreach (var (at, note) in tune.Where(n => n.At >= from && n.At < to)) Bell(beat + at - from, note + higher, gain);
        }

        /// <summary>A bar with drums, bass and wood.</summary>
        /// <param name="wild">0 for a walk, 1 for a run.</param>
        static void Groove(int bar, int wild, double gain = 1)
        {
            var at = 4.0 * bar;
            var (bass, chord) = harmony[bar];
            foreach (var beat in new[] { 0, 1, 2, 3 }) Kick(at + beat, .62 * gain);
            foreach (var beat in new[] { 1, 3 }) Snare(at + beat, .3 * gain);
            for (var half = 0; half < 4; half++) Hat(at + half + .5, .15 * gain, .045);
            if (wild > 0) for (var quarter = 0; quarter < 16; quarter++) Hat(at + quarter / 4.0, (quarter % 4 == 0 ? .05 : .075) * gain, .018, -.3);
            foreach (var (beat, up, beats) in new[] { (0, 0, .7), (.75, 0, .4), (1.5, 12, .4), (2, 0, .7), (2.75, 7, .4), (3.5, 12, .4) }) Bass(at + beat, bass + 12 * (bass < 31 ? 1 : 0) + up, beats, .3 * gain);
            // The wood runs up and down the chord.
            var high = new[] { chord[0], chord[1], chord[2], chord[0] + 12, chord[1] + 12, chord[0] + 12, chord[2], chord[1] };
            for (var step = 0; step < 16; step++)
                if (wild > 0 || step % 2 == 0 || step % 8 == 3) Marimba(at + step / 4.0, high[(wild > 0 ? step : step / 2) % 8] + (wild > 1 ? 12 : 0), (step % 4 == 0 ? .16 : .11) * gain, step % 2 == 0 ? -.35 : .35, .2);
        }

        static void Compose()
        {
            // Bars 0 to 2: a clock, and somebody thinks.
            for (var beat = 0; beat < 12; beat++) Tick(beat, beat % 2 == 1, beat < 2 ? .08 : .15);
            for (var bar = 0; bar < 3; bar++)
            {
                var (bass, chord) = harmony[bar];
                foreach (var (at, note) in new[] { (0, chord[0] - 12), (1, chord[2] - 12), (2, chord[1] - 12), (2.5, chord[2] - 12), (3, chord[0]), (3.5, chord[2] - 12) })
                    Marimba(4 * bar + at, note, bar == 0 ? .16 : .2, at % 1 == 0 ? -.2 : .2, .4);
                if (bar > 0) Bass(4 * bar, bass + 12, 3.5, .16);
                Pad(4 * bar, 4, .03 + .015 * bar, chord);
            }

            // Bar 3: lost. Everything stops, and a heart beats.
            Boom(12, .8);
            foreach (var beat in new[] { 12.9, 13.25, 14.4, 14.75 }) Kick(beat, .34);
            Pad(12, 4, .05, 45, 52, 53);

            // Bar 4: the same music backwards and twice as fast. That comes at the end, when there is something to turn around.
            Rise(16, 4, .34);

            // Bars 5 to 7: back in time. The band comes in, and the game is won on C.
            Boom(20, .7);
            for (var bar = 5; bar < 8; bar++) Groove(bar, 0);
            Tune(20, 0, 12, .13);
            Pad(20, 4, .045, harmony[5].Chord);
            Pad(24, 4, .045, harmony[6].Chord);
            Pad(28, 4, .055, harmony[7].Chord);

            // Bars 8 and 9: two boards. Only wood and strings, and it gets fuller.
            Boom(32, .45);
            for (var bar = 8; bar < 10; bar++)
            {
                var (bass, chord) = harmony[bar];
                Pad(4 * bar, 4, .075, chord);
                Bass(4 * bar, bass + (bass < 31 ? 12 : 0), 3.8, .24);
                for (var half = 0; half < 8; half++) Marimba(4 * bar + half / 2.0, chord[half % 3] + (half % 4 == 3 ? 12 : 0), .11 + .008 * half, half % 2 == 0 ? -.4 : .4, .5);
                foreach (var beat in new[] { 0, 2 }) Kick(4 * bar + beat, .4);
            }
            for (var quarter = 0; quarter < 8; quarter++) Hat(38 + quarter / 4.0, .04 + .012 * quarter, .02);

            // Bars 10 and 11: one row, on the light table. Air.
            Boom(40, .5);
            Pad(40, 4, .085, 48, 55, 60, 64, 67);
            Pad(44, 4, .08, 43, 55, 59, 62, 67);
            foreach (var (at, note) in new[] { (40.0, 84), (40.75, 79), (41.5, 76), (43, 79), (44, 83), (44.75, 79), (45.5, 74), (47, 79) }) Bell(at, note, .075, at % 2 < 1 ? -.4 : .4, .8);
            for (var beat = 40; beat < 48; beat++) Tick(beat, beat % 2 == 1, .07);
            Rise(45, 3, .26);

            // Bars 12 to 17: one thing after the other, a hit for each.
            for (var bar = 12; bar < 18; bar++)
            {
                Groove(bar, 1);
                Boom(4 * bar, .42);
                foreach (var note in harmony[bar].Chord) Marimba(4 * bar, note + 12, .13, 0, .5);
                Pad(4 * bar, 4, .035, harmony[bar].Chord);
            }
            Tune(48, 0, 4, .12);
            Tune(52, 8, 12, .12);
            Tune(56, 4, 8, .12);
            Tune(60, 12, 16, .12);
            Tune(64, 0, 8, .13);
            for (var quarter = 0; quarter < 8; quarter++) Snare(70 + quarter / 4.0, .08 + .03 * quarter);

            // Bars 18 to 22: the great game, faster and fuller.
            Boom(72, .7);
            for (var bar = 18; bar < 23; bar++)
            {
                Groove(bar, bar < 20 ? 1 : 2);
                Pad(4 * bar, 4, .05 + .006 * (bar - 18), harmony[bar].Chord.Concat(new[] { harmony[bar].Chord[0] + 12 }).ToArray());
            }
            Tune(72, 0, 16, .14);
            Tune(80, 8, 16, .07, 12);
            Tune(88, 0, 4, .15);
            Tune(88, 0, 4, .08, 12);
            for (var quarter = 0; quarter < 16; quarter++) Snare(88 + quarter / 4.0, .05 + .014 * quarter);
            Rise(86, 6, .3);

            // Bar 23: the last stone. The band holds its breath.
            Boom(92, .65);
            Pad(92, 4, .07, 53, 57, 60, 65);
            for (var beat = 92; beat < 96; beat++) Tick(beat, beat % 2 == 1, .12);
            Rise(93, 3, .36);

            // Bars 24 to 26: the name.
            Boom(96, .95);
            Kick(96, .7);
            Pad(96, 6, .1, 48, 55, 60, 64, 67, 72);
            Pad(102, 5, .07, 48, 53, 57, 60, 65);
            Bass(96, 36, 4, .34);
            Bass(102, 41, 4, .2);
            foreach (var note in new[] { 60, 64, 67, 72, 76 }) Marimba(96, note, .16, (note - 68) / 14.0, .6);
            foreach (var (at, note) in new[] { (101.0, 84), (102, 81), (102.5, 79), (103, 76), (104, 79), (105, 72) }) Bell(at, note, .1, .1, .9);
            for (var beat = 100; beat < 107; beat++) Tick(beat, beat % 2 == 1, .11 - .012 * (beat - 100));
        }

        /// <summary>The first game once more, from its end to its beginning, at twice the speed.</summary>
        static void Backwards()
        {
            var (from, until, at) = ((int)(4 * Beat * Rate), (int)(11.8 * Beat * Rate), (int)(16 * Beat * Rate));
            foreach (var track in new[] { drums, band })
                for (var i = 0; from + 2 * i < until; i++)
                {
                    var source = until - 2 * i;
                    var fade = Math.Min(1, i / 2000.0);
                    track.Left[at + i] += (float)(1.25 * fade * track.Left[source]);
                    track.Right[at + i] += (float)(1.25 * fade * track.Right[source]);
                }
        }

        /// <summary>A small hall: echoes that never meet, and two filters that blur them.</summary>
        static Track Hall(Track dry)
        {
            var wet = new Track(length);
            foreach (var (input, output, shift) in new[] { (dry.Left, wet.Left, 0), (dry.Right, wet.Right, 23) })
            {
                foreach (var size in new[] { 1557, 1617, 1491, 1422, 1277, 1356 })
                {
                    var (line, at, dull) = (new float[size + shift], 0, 0f);
                    for (var i = 0; i < length; i++)
                    {
                        var echo = line[at];
                        dull += .55f * (echo - dull);
                        line[at] = input[i] + .84f * dull;
                        output[i] += echo / 6;
                        at = (at + 1) % line.Length;
                    }
                }
                foreach (var size in new[] { 225, 556, 441 })
                {
                    var (line, at) = (new float[size + shift], 0);
                    for (var i = 0; i < length; i++)
                    {
                        var echo = line[at];
                        line[at] = output[i] + .5f * echo;
                        output[i] = echo - .5f * output[i];
                        at = (at + 1) % line.Length;
                    }
                }
            }
            return wet;
        }

        /// <summary>The sounds of the game, from the list that the film wrote.</summary>
        static Track Game(IEnumerable<string> cues)
        {
            var track = new Track(length);
            var files = Enum.GetValues<Sound>().ToDictionary(s => s, s => Sounds.Files("Assets/Resources/Sounds", s).Select(Sounds.Read).ToList());
            var turns = new Dictionary<Sound, int>();
            foreach (var cue in cues.Select(c => c.Split(' ')))
            {
                var (at, sound, step) = (double.Parse(cue[0], CultureInfo.InvariantCulture), Enum.Parse<Sound>(cue[1]), int.Parse(cue[2]));
                // In turns, as in Speaker.
                turns.TryGetValue(sound, out var turn);
                turns[sound] = turn + 1;
                var samples = files[sound][turn % files[sound].Count];
                var speed = steps[Math.Min(step, steps.Length - 1)];
                var pan = sound == Sound.StoneX ? -.25 : sound == Sound.StoneO ? .25 : 0;
                // The chalk has to be heard over the band.
                var gain = sound == Sound.StoneX || sound == Sound.StoneO ? 1.5 : sound == Sound.Timeline || sound == Sound.Card ? 1.3 : sound == Sound.Alert ? .55 : 1;
                for (var i = 0; i * speed < samples.Length - 1; i++)
                {
                    var (whole, part) = ((int)(i * speed), (float)(i * speed % 1));
                    track.Add((int)(at * Rate) + i, gain * (samples[whole] * (1 - part) + samples[whole + 1] * part), pan);
                }
            }
            return track;
        }

        /// <summary>Writes the music with the sounds of the game over it.</summary>
        /// <param name="only">For a film without music: how many seconds it takes. Null for the trailer.</param>
        internal static void Write(string cues, string file, double? only = null)
        {
            if (only == null)
            {
                Compose();
                Backwards();
            }
            var hall = Hall(room);

            // Whenever the kick comes the band steps back for a moment.
            foreach (var beat in kicks)
            {
                var from = (int)(beat * Beat * Rate);
                for (var i = 0; i < Rate / 4 && from + i < length; i++)
                {
                    var down = (float)(1 - .38 * Math.Exp(-i / (.075 * Rate)));
                    (band.Left[from + i], band.Right[from + i]) = (band.Left[from + i] * down, band.Right[from + i] * down);
                }
            }
            var sum = new Track(length);
            sum.Mix(drums, .8);
            sum.Mix(band, 1);
            sum.Mix(hall, .9);
            sum.Mix(Game(File.ReadAllLines(cues).Where(l => l != "")), .8);

            // The very low is only pressure, and loud moments are bent and not cut.
            foreach (var channel in new[] { sum.Left, sum.Right })
            {
                double slow = 0;
                for (var i = 0; i < length; i++)
                {
                    slow += .0035 * (channel[i] - slow);
                    channel[i] = (float)Math.Tanh(1.25 * (channel[i] - slow));
                }
            }
            var end = Math.Min(length, (int)((only ?? Bars * 4 * Beat) * Rate));
            var peak = sum.Left.Concat(sum.Right).Max(Math.Abs);
            using var wav = new BinaryWriter(File.Create(file));
            void Name(string name) => wav.Write(Encoding.ASCII.GetBytes(name));
            Name("RIFF");
            wav.Write(36 + 4 * end);
            Name("WAVEfmt ");
            wav.Write(16);
            wav.Write((short)1);
            wav.Write((short)2);
            wav.Write(Rate);
            wav.Write(4 * Rate);
            wav.Write((short)4);
            wav.Write((short)16);
            Name("data");
            wav.Write(4 * end);
            for (var i = 0; i < end; i++)
            {
                var fade = Math.Min(1, (end - i) / (1.6 * Rate)) * .89 / peak;
                wav.Write((short)(32767 * fade * sum.Left[i]));
                wav.Write((short)(32767 * fade * sum.Right[i]));
            }
        }
    }
}
