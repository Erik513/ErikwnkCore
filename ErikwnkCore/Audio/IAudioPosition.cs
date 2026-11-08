using System;

namespace ErikwnkCore
{
    /// <summary>
    /// What a seek control needs to know of an audio player: where it is in the track and how long the track is. A player that implements it is
    /// coupled to a seek control with one line (in ErikwnkWFUI: <c>seekBar.Target = player;</c>), in both directions - the control moves the
    /// player when the user seeks, and shows it when the player moves by itself - and the player knows nothing of the control.
    /// </summary>
    /// <remarks>
    /// <see cref="PositionChanged"/> is for what the player does by itself (it plays on, the track changes, the length becomes known); raise
    /// it when <see cref="Position"/> or <see cref="Duration"/> changed - a few times per second while playing is enough. A
    /// <see cref="Duration"/> of zero (or less) means that the length is not known yet. <see cref="AudioPositionState"/> is a ready-made implementation.
    /// </remarks>
    public interface IAudioPosition
    {
        /// <summary>Where the player is in the track; setting it seeks. Never negative, never longer than <see cref="Duration"/> (when that is known).</summary>
        TimeSpan Position { get; set; }

        /// <summary>The length of the track; zero while it is not known.</summary>
        TimeSpan Duration { get; }

        /// <summary>Raised when <see cref="Position"/> or <see cref="Duration"/> has changed (by whoever changed it).</summary>
        event EventHandler? PositionChanged;
    }
}
