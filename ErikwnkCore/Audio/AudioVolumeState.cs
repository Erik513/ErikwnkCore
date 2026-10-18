using System;

namespace ErikwnkCore
{
    /// <summary>
    /// A ready-made <see cref="IAudioVolume"/>: it keeps the volume and the mute, limits the volume to 0 to 1, ignores a value that is not a
    /// number, and raises <see cref="VolumeChanged"/> only when something really changed (so that a volume control that sets the same value
    /// again starts no loop). A player has one of these and hands it out, or is derived from it and overrides <see cref="OnVolumeChanged"/>
    /// to pass <see cref="EffectiveVolume"/> on to its audio output.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class MyPlayer : AudioVolumeState
    /// {
    ///     protected override void OnVolumeChanged(EventArgs e)
    ///     {
    ///         _output.Volume = (float)EffectiveVolume;   // 0 while it is muted
    ///         base.OnVolumeChanged(e);
    ///     }
    /// }
    /// </code>
    /// </example>
    public class AudioVolumeState : IAudioVolume
    {
        private double _volume = 1.0;
        private bool _isMuted;

        public AudioVolumeState()
        {
        }

        /// <param name="volume">The start volume, from 0 to 1.</param>
        /// <param name="isMuted">Whether it starts muted.</param>
        public AudioVolumeState(double volume, bool isMuted = false)
        {
            if (!double.IsNaN(volume))
                _volume = Limit(volume);

            _isMuted = isMuted;
        }

        /// <inheritdoc/>
        public double Volume
        {
            get { return _volume; }
            set
            {
                if (double.IsNaN(value))
                    return;

                double limited = Limit(value);

                if (limited == _volume)
                    return;

                _volume = limited;
                OnVolumeChanged(EventArgs.Empty);
            }
        }

        /// <inheritdoc/>
        public bool IsMuted
        {
            get { return _isMuted; }
            set
            {
                if (value == _isMuted)
                    return;

                _isMuted = value;
                OnVolumeChanged(EventArgs.Empty);
            }
        }

        /// <summary>What the audio output is to get: 0 while it is muted, else the <see cref="Volume"/>.</summary>
        public double EffectiveVolume
        {
            get { return _isMuted ? 0.0 : _volume; }
        }

        /// <inheritdoc/>
        public event EventHandler? VolumeChanged;

        /// <summary>Called after the volume or the mute has changed (not when a value is set that it has already): passes it on to the audio output, and raises <see cref="VolumeChanged"/>.</summary>
        protected virtual void OnVolumeChanged(EventArgs e)
        {
            VolumeChanged?.Invoke(this, e);
        }

        private static double Limit(double value)
        {
            return Math.Max(0.0, Math.Min(1.0, value));
        }
    }
}
