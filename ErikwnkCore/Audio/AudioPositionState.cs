using System;

namespace ErikwnkCore
{
    /// <summary>
    /// A ready-made <see cref="IAudioPosition"/>: it keeps the position and the length, limits the position to 0 and the length, and raises
    /// <see cref="PositionChanged"/> only when something really changed. A player has one of these and hands it out, or is derived from it and
    /// overrides <see cref="OnPositionChanged"/>; to seek its audio output it reacts to a change of <see cref="Position"/> that does not come from itself.
    /// </summary>
    public class AudioPositionState : IAudioPosition
    {
        private TimeSpan _position;
        private TimeSpan _duration;

        /// <inheritdoc/>
        public TimeSpan Position
        {
            get { return _position; }
            set
            {
                TimeSpan limited = Limit(value);

                if (limited == _position)
                    return;

                _position = limited;
                OnPositionChanged(EventArgs.Empty);
            }
        }

        /// <summary>The length of the track; setting it limits the position, too. A negative value is zero (not known).</summary>
        public TimeSpan Duration
        {
            get { return _duration; }
            set
            {
                TimeSpan duration = value < TimeSpan.Zero ? TimeSpan.Zero : value;

                if (duration == _duration)
                    return;

                _duration = duration;

                if (_duration > TimeSpan.Zero && _position > _duration)
                    _position = _duration;

                OnPositionChanged(EventArgs.Empty);
            }
        }

        /// <inheritdoc/>
        public event EventHandler? PositionChanged;

        /// <summary>Raises <see cref="PositionChanged"/>.</summary>
        protected virtual void OnPositionChanged(EventArgs e)
        {
            PositionChanged?.Invoke(this, e);
        }

        private TimeSpan Limit(TimeSpan value)
        {
            if (value < TimeSpan.Zero)
                return TimeSpan.Zero;

            return _duration > TimeSpan.Zero && value > _duration ? _duration : value;
        }
    }
}
