using System;

namespace ErikwnkCore
{
    /// <summary>
    /// The two values of an <see cref="IAudioVolume"/> that a program keeps between runs - the volume and whether it is muted - as a plain
    /// object that a serializer can write (for example into the settings file). <see cref="Apply"/> puts both back in the right order.
    /// </summary>
    /// <example>
    /// <code>
    /// settings.Volume = AudioVolumeSnapshot.Capture(player);   // when the program saves
    /// settings.Volume.Apply(player);                          // at the start
    /// </code>
    /// </example>
    public sealed class AudioVolumeSnapshot
    {
        /// <summary>The level of the sound when it is on, from 0 to 1.</summary>
        public double Volume { get; set; } = 1.0;

        /// <summary>Whether the sound was off.</summary>
        public bool IsMuted { get; set; }

        /// <summary>Takes the volume and the mute of <paramref name="source"/>.</summary>
        public static AudioVolumeSnapshot Capture(IAudioVolume source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            return new AudioVolumeSnapshot { Volume = source.Volume, IsMuted = source.IsMuted };
        }

        /// <summary>
        /// Puts the volume and then the mute on <paramref name="target"/> (in this order, so that a volume of 0 does not leave the sound
        /// muted by accident and the level is not lost). A value that is not a number is ignored.
        /// </summary>
        public void Apply(IAudioVolume target)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));

            if (!double.IsNaN(Volume))
                target.Volume = Volume;

            target.IsMuted = IsMuted;
        }
    }
}
