using UnityEngine;

namespace Caro5D.Game
{
    /// <summary>
    /// The one piece that is played as long as the app is open, again and again without a seam. It is softer than the chalk, and
    /// steps back when something is to be heard: a journey, or the end of a game.
    /// </summary>
    public sealed class Music
    {
        public const float Loudness = .6f, Behind = .2f;
        /// <summary>Seconds from silence to full. Nothing about it is sudden.</summary>
        const float Rise = 1.5f;

        readonly AudioSource source;
        float behindUntil;

        public bool IsOn { get; set; }
        public bool IsPlaying => source.isPlaying;
        public float Volume => source.volume;

        public Music(GameObject on, bool isOn)
        {
            IsOn = isOn;
            source = on.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0;
            source.clip = Resources.Load<AudioClip>("Music/Contemplation");
        }

        /// <summary>For so many seconds something else counts more.</summary>
        public void StepBack(float seconds) => behindUntil = Mathf.Max(behindUntil, Clock.Now + seconds);

        /// <summary>Every frame. Behind another window it falls silent, and a check never has a window in front.</summary>
        public void Update()
        {
            var isHeard = IsOn && (Application.isFocused || Application.isBatchMode);
            var volume = !isHeard ? 0 : Clock.Now < behindUntil ? Behind : Loudness;
            source.volume = Mathf.MoveTowards(source.volume, volume, Clock.Delta * Loudness / Rise);
            if (isHeard && !source.isPlaying) source.Play();
            else if (!isHeard && source.isPlaying && source.volume == 0) source.Pause();
        }
    }
}
