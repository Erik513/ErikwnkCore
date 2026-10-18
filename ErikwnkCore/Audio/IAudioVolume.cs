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
    /// </remarks>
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
