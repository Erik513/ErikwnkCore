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

        /// <summary>Full volume, not muted.</summary>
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

        /// <summary>
        /// What the audio output is to get when the loudness is to be heard as even steps (see <see cref="ToGain"/>): the
        /// <see cref="EffectiveVolume"/> raised to <paramref name="power"/>.
        /// </summary>
        public double Gain(double power = 2.0)
        {
            return ToGain(EffectiveVolume, power);
        }

        /// <summary>
        /// A volume from 0 to 1 as the gain for an audio output: the volume raised to <paramref name="power"/> (2 by default). People do not
        /// hear loudness linearly - with a plain linear gain a slider at 50 % already sounds almost as loud as at 100 % - so players give the
        /// output a curve of the slider, usually a square or a cube. 0 stays 0 and 1 stays 1.
        /// </summary>
        /// <param name="volume">The volume, from 0 to 1 (a value outside is limited).</param>
        /// <param name="power">The exponent of the curve, more than 0: 1 is linear, 2 a square, 3 a cube.</param>
        public static double ToGain(double volume, double power = 2.0)
        {
            if (power <= 0 || double.IsNaN(power) || double.IsInfinity(power))
                throw new ArgumentOutOfRangeException(nameof(power), power, "The power must be more than 0.");

            if (double.IsNaN(volume))
                return 0.0;

            return Math.Pow(Limit(volume), power);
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
