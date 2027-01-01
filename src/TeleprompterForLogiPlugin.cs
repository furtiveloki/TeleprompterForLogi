namespace Loupedeck.TeleprompterForLogiPlugin
{
    using System;

    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    public class TeleprompterForLogiPlugin : Plugin
    {
        // OBS is controlled through its websocket server, not with simulated key presses.
        public override Boolean UsesApplicationApiOnly => true;

        // The reader is usually looking at another window, so the controls must work in any profile.
        public override Boolean HasNoApplication => true;

        internal ObsClient Obs { get; } = new();

        public TeleprompterForLogiPlugin() => PluginLog.Init(this.Log);

        public override void Load()
        {
            this.Obs.StateChanged += this.OnObsStateChanged;
            this.ShowStatus();
            this.Obs.Start();
        }

        public override void Unload()
        {
            this.Obs.StateChanged -= this.OnObsStateChanged;
            this.Obs.Dispose();
        }

        private void OnObsStateChanged(Object sender, EventArgs e) => this.ShowStatus();

        // The enum needs its full name: inside Plugin, PluginStatus is an inherited property
        private void ShowStatus()
        {
            var problem = ObsStatusText.For(this.Obs.State.Status);
            this.OnPluginStatusChanged(problem == null ? Loupedeck.PluginStatus.Normal : Loupedeck.PluginStatus.Warning, problem);
        }
    }
}
