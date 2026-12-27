using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using UnityEngine;

namespace Caro5D.Game
{
    /// <summary>
    /// Plays the sounds, which are made of numbers when the app starts. No check may make noise on somebody's computer, so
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
        readonly Dictionary<Sound, AudioClip> clips = new Dictionary<Sound, AudioClip>();
        readonly List<Sound> heard = new List<Sound>();
        readonly List<(float At, Sound Sound, int Step)> waiting = new List<(float, Sound, int)>();
        readonly List<float> starts = new List<float>();

        public bool IsOn { get; set; }

        /// <summary>Every sound that was taken, in the order it was asked for.</summary>
        public IReadOnlyList<Sound> Heard => heard;

        /// <summary>How many of them were given to the source so far.</summary>
        public int Started { get; private set; }

        /// <summary>Told about every sound as it starts, with its step. A film writes them down.</summary>
        public System.Action<Sound, int>? OnStart { get; set; }

        /// <summary>True while the source plays something. A check asks, because it cannot listen.</summary>
        public bool IsPlaying => sources.Any(source => source.isPlaying);

        public Speaker(GameObject on, bool isOn)
        {
            IsOn = isOn;
            if (Application.isBatchMode) AudioListener.volume = 0;
            sources = pitches.Select(pitch =>
            {
                var source = on.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.pitch = pitch;
                return source;
            }).ToArray();
            foreach (Sound sound in System.Enum.GetValues(typeof(Sound)))
            {
                var samples = Sounds.Samples(sound);
                var clip = AudioClip.Create(sound.ToString(), samples.Length, 1, Sounds.Rate, false);
                clip.SetData(samples, 0);
                clips[sound] = clip;
            }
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
        public void Play(IReadOnlyList<Sound> sounds)
        {
            var delay = 0f;
            foreach (var sound in sounds)
            {
                Play(sound, delay);
                delay += sound == Sound.Timeline ? .22f : sound == Sound.Card ? .13f : .2f;
            }
        }

        /// <summary>Every frame: starts what is due.</summary>
        public void Update()
        {
            for (var i = waiting.Count - 1; i >= 0; i--)
            {
                if (waiting[i].At > Clock.Now) continue;
                if (IsOn)
                {
                    sources[waiting[i].Step].PlayOneShot(clips[waiting[i].Sound], Loudness);
                    Started++;
                    OnStart?.Invoke(waiting[i].Sound, waiting[i].Step);
                }
                waiting.RemoveAt(i);
            }
        }
    }
}
