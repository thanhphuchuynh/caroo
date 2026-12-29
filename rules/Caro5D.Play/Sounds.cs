using System;
using System.Collections.Generic;
using System.IO;
using Caro5D.Rules;

namespace Caro5D.Play
{
    public enum Sound { StoneX, StoneO, Timeline, Card, Erase, Alert, Press, Win, Lose, Note1, Note2, Note3, Note4, Note5, Coin, Purchase, Travel }

    /// <summary>
    /// What is heard when. The sounds themselves are recordings in game/Assets/Resources/Sounds: chalk and knuckles on a
    /// blackboard, and bells. game/Sounds/make.py makes them, and SOURCES.md there says where they are from.
    /// </summary>
    public static class Sounds
    {
        /// <summary>Samples in a second. One channel.</summary>
        public const int Rate = 44100;

        /// <summary>
        /// What a move sounds like, in the order to play it: a gust and bells for a new timeline, paper for a card, the chalk of the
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

        /// <summary>The samples of a file with 16 bit PCM, one channel and this rate, which is all that make.py writes.</summary>
        public static float[] Read(string file)
        {
            var bytes = File.ReadAllBytes(file);
            if (bytes.Length < 44 || BitConverter.ToInt16(bytes, 20) != 1 || BitConverter.ToInt16(bytes, 22) != 1 || BitConverter.ToInt32(bytes, 24) != Rate || BitConverter.ToInt16(bytes, 34) != 16)
                throw new InvalidDataException($"{file} is not 16 bit PCM with one channel and {Rate} samples in a second");
            var samples = new float[(bytes.Length - 44) / 2];
            for (var i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(bytes, 44 + 2 * i) / 32768f;
            return samples;
        }

        /// <summary>
        /// The files of a sound in a folder: StoneX.wav, StoneX-2.wav and so on. What is heard all the time was recorded more than
        /// once, or it would sound like a machine.
        /// </summary>
        public static IReadOnlyList<string> Files(string folder, Sound sound)
        {
            var files = new List<string>();
            for (var file = Path.Combine(folder, sound + ".wav"); File.Exists(file); file = Path.Combine(folder, $"{sound}-{files.Count + 1}.wav")) files.Add(file);
            return files;
        }
    }
}
