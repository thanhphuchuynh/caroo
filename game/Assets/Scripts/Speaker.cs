using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using UnityEngine;

namespace Caro5D.Game
{
    /// <summary>
    /// Plays the sounds in Resources/Sounds. No check may make noise on somebody's computer, so
    /// without a window the listener is turned all the way down. The sounds still go the whole way, or a mistake on it
    /// would only show when a person plays.
    /// </summary>
    public sealed class Speaker
    {
        /// <summary>No more sounds than this may start within the same moment, or they add up to noise.</summary>
        const int MostAtOnce = 4;
        const float Moment = .05f;
        const float Loudness = .7f;

        /// <summary>How much higher each step is: up a scale, for things that come one after the other.</summary>
        static readonly float[] pitches = { 1, 9 / 8f, 5 / 4f, 4 / 3f, 3 / 2f, 5 / 3f, 15 / 8f, 2 };

        /// <summary>One for each step, because the pitch belongs to the source and not to a sound.</summary>
        readonly AudioSource[] sources;
        /// <summary>What was recorded more than once is played in turns.</summary>
        readonly Dictionary<Sound, AudioClip[]> clips;
        readonly Dictionary<Sound, int> turns = new Dictionary<Sound, int>();
        readonly List<Sound> heard = new List<Sound>();
        readonly List<(float At, Sound Sound, int Step)> waiting = new List<(float, Sound, int)>();
        readonly List<float> starts = new List<float>();

        public bool IsOn { get; set; }

        public Music Music { get; }

        /// <summary>Every sound that was taken, in the order it was asked for.</summary>
        public IReadOnlyList<Sound> Heard => heard;

        /// <summary>How many of them were given to the source so far.</summary>
        public int Started { get; private set; }

        /// <summary>Told about every sound as it starts, with its step. A film writes them down.</summary>
        public System.Action<Sound, int>? OnStart { get; set; }

        /// <summary>True while the source plays something. A check asks, because it cannot listen.</summary>
        public bool IsPlaying => sources.Any(source => source.isPlaying);

        public Speaker(GameObject on, bool isOn, bool hasMusic)
        {
            IsOn = isOn;
            Music = new Music(on, hasMusic);
            if (Application.isBatchMode) AudioListener.volume = 0;
            sources = pitches.Select(pitch =>
            {
                var source = on.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.pitch = pitch;
                return source;
            }).ToArray();
            clips = Resources.LoadAll<AudioClip>("Sounds").OrderBy(clip => clip.name, System.StringComparer.Ordinal)
                .GroupBy(clip => (Sound)System.Enum.Parse(typeof(Sound), clip.name.Split('-')[0])).ToDictionary(group => group.Key, group => group.ToArray());
        }

        /// <summary>Asks for a sound, now or some seconds later. It is dropped when the sound is off, or when too many start together.</summary>
        /// <param name="step">How many steps of the scale higher than the sound is made.</param>
        public void Play(Sound sound, float delay = 0, int step = 0)
        {
            if (!IsOn) return;
            var at = Clock.Now + delay;
            starts.RemoveAll(start => start < Clock.Now - 1);
            if (starts.Count(start => Mathf.Abs(start - at) < Moment) >= MostAtOnce) return;
            starts.Add(at);
            heard.Add(sound);
            waiting.Add((at, sound, Mathf.Min(step, pitches.Length - 1)));
        }

        /// <summary>The sounds of one move, one after the other.</summary>
        /// <param name="journey">So many seconds the stone flies back in time first, and that is heard too.</param>
        public void Play(IReadOnlyList<Sound> sounds, float journey = 0)
        {
            var delay = journey;
            if (journey > 0) Play(Sound.Travel);
            foreach (var sound in sounds)
            {
                Play(sound, delay);
                delay += sound == Sound.Timeline ? .22f : sound == Sound.Card ? .13f : .2f;
            }
        }

        /// <summary>The journey is over before its time: what was to be heard at its end is heard now.</summary>
        public void Arrive()
        {
            // Travel is never played at another pitch. The coins wait for the points that they are for.
            sources[0].Stop();
            var early = waiting.Where(w => w.Sound != Sound.Coin).Select(w => w.At - Clock.Now).DefaultIfEmpty(0).Min();
            for (var i = 0; i < waiting.Count; i++)
                if (early > 0 && waiting[i].Sound != Sound.Coin) waiting[i] = (waiting[i].At - early, waiting[i].Sound, waiting[i].Step);
        }

        /// <summary>Every frame: starts what is due.</summary>
        public void Update()
        {
            for (var i = waiting.Count - 1; i >= 0; i--)
            {
                if (waiting[i].At > Clock.Now) continue;
                if (IsOn)
                {
                    var sound = waiting[i].Sound;
                    turns.TryGetValue(sound, out var turn);
                    turns[sound] = turn + 1;
                    var clip = clips[sound][turn % clips[sound].Length];
                    sources[waiting[i].Step].PlayOneShot(clip, Loudness);
                    if (sound == Sound.Travel || sound == Sound.Win || sound == Sound.Lose) Music.StepBack(clip.length);
                    Started++;
                    OnStart?.Invoke(waiting[i].Sound, waiting[i].Step);
                }
                waiting.RemoveAt(i);
            }
            Music.Update();
        }
    }
}
