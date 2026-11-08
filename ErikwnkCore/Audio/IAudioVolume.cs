using System;

namespace ErikwnkCore
{
    /// <summary>
    /// What a volume control needs to know of an audio player (or of anything else that makes sound): its volume and whether it is
    /// muted. A player that implements it is coupled to a volume control with one line (in ErikwnkWFUI:
    /// <c>volumeControl.Target = player;</c>), in both directions - the control sets the player, and shows it when the
    /// player changes by itself - and the player knows nothing of the control.
    /// </summary>
    /// <remarks>
    /// The volume and the mute are two things, as on the video sites: while it is muted the player keeps its <see cref="Volume"/>, and
    /// the sound that is heard is 0. A player that has no mute of its own can implement <see cref="IsMuted"/> by remembering a flag and
    /// playing at 0 while it is set. <see cref="VolumeChanged"/> is for what the player does by itself (a key, another place of the
    /// program); raise it only when <see cref="Volume"/> or <see cref="IsMuted"/> really changed, so that a control that sets the
    /// same value again starts no loop. <see cref="AudioVolumeState"/> is a ready-made implementation that does all of this.
    /// <para>
    /// Rules for an own implementation: raise <see cref="VolumeChanged"/> for every real change, also one made from code (a control that
    /// shows the player follows only this event); keep <see cref="Volume"/> while muted (muting must not forget the level); limit
    /// <see cref="Volume"/> to 0 to 1 and ignore NaN. A player that mirrors the volume mixer of Windows, which has only one scalar,
    /// mutes through the scalar 0 and keeps the level in a field of its own. To keep the two values between runs of the program, see
    /// <see cref="AudioVolumeSnapshot"/>.
    /// </para>
    /// </remarks>
    /// <example>
    /// An own implementation next to <see cref="AudioVolumeState"/> (here for a player with its own output):
    /// <code>
    /// public sealed class MixerPlayer : IAudioVolume
    /// {
    ///     private double _volume = 1.0;
    ///     private bool _muted;
    ///
    ///     public event EventHandler? VolumeChanged;
    ///
    ///     public double Volume
    ///     {
    ///         get { return _volume; }
    ///         set
    ///         {
    ///             if (double.IsNaN(value)) return;
    ///             value = Math.Max(0, Math.Min(1, value));
    ///             if (value == _volume) return;
    ///             _volume = value;
    ///             Apply();
    ///         }
    ///     }
    ///
    ///     public bool IsMuted
    ///     {
    ///         get { return _muted; }
    ///         set { if (value == _muted) return; _muted = value; Apply(); }
    ///     }
    ///
    ///     private void Apply()
    ///     {
    ///         SetMixerScalar(_muted ? 0f : (float)_volume);   // mute = scalar 0, the level is kept in _volume
    ///         VolumeChanged?.Invoke(this, EventArgs.Empty);
    ///     }
    /// }
    /// </code>
    /// </example>
    public interface IAudioVolume
    {
        /// <summary>The level of the sound when it is on, from 0 (silence) to 1 (full). A value outside is limited to the range.</summary>
        double Volume { get; set; }

        /// <summary>Whether the sound is off. The <see cref="Volume"/> is kept while it is.</summary>
        bool IsMuted { get; set; }

        /// <summary>Raised when <see cref="Volume"/> or <see cref="IsMuted"/> has changed (by whoever changed it).</summary>
        event EventHandler? VolumeChanged;
    }
}
