namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;

    /// <summary>What to tell the user about each problem, and how to fix it.</summary>
    internal static class ObsStatusText
    {
        public static String For(ObsStatus status) => status switch
        {
            ObsStatus.Ready => null,
            ObsStatus.NoTeleprompter => "There's no teleprompter in OBS. Add teleprompter.lua in Tools > Scripts, then add a Teleprompter source to your scene.",
            ObsStatus.ServerOff => "OBS's websocket server is off. In OBS, open Tools > WebSocket Server Settings and tick Enable WebSocket server.",
            ObsStatus.LoginFailed => "OBS didn't accept the websocket password. In OBS, open Tools > WebSocket Server Settings and click OK to save it again.",
            _ => "Can't reach OBS on this computer. Start OBS, and check that its websocket server is on in Tools > WebSocket Server Settings.",
        };
    }
}
