namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System.Collections.Generic;

    internal enum ObsStatus
    {
        NotRunning,
        ServerOff,
        LoginFailed,
        NoTeleprompter,
        Ready,
    }

    /// <summary>A snapshot that never changes, so it can be read from any thread.</summary>
    internal sealed record ObsState(ObsStatus Status, IReadOnlyList<Teleprompter> Teleprompters);
}
