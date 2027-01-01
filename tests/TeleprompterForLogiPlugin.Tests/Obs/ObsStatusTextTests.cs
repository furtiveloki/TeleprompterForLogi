namespace Loupedeck.TeleprompterForLogiPlugin.Tests.Obs
{
    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    using Xunit;

    public class ObsStatusTextTests
    {
        [Fact]
        public void OnlyReadyHasNothingToSay()
        {
            var silent = Enum.GetValues<ObsStatus>().Where(status => ObsStatusText.For(status) == null);

            Assert.Equal([ObsStatus.Ready], silent);
        }
    }
}
