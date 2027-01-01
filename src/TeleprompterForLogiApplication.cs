namespace Loupedeck.TeleprompterForLogiPlugin
{
    using System;

    // The SDK template pairs every plugin with one of these. This plugin works whichever
    // application is in front, so it isn't linked to one (see HasNoApplication).
    public class TeleprompterForLogiApplication : ClientApplication
    {
        protected override String GetProcessName() => "";

        protected override String GetBundleName() => "";

        public override ClientApplicationStatus GetApplicationStatus() => ClientApplicationStatus.Unknown;
    }
}
