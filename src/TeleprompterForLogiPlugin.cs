namespace Loupedeck.TeleprompterForLogiPlugin
{
    using System;

    public class TeleprompterForLogiPlugin : Plugin
    {
        // OBS is controlled through its websocket server, not with simulated key presses.
        public override Boolean UsesApplicationApiOnly => true;

        // The reader is usually looking at another window, so the controls must work in any profile.
        public override Boolean HasNoApplication => true;

        public TeleprompterForLogiPlugin() => PluginLog.Init(this.Log);
    }
}
