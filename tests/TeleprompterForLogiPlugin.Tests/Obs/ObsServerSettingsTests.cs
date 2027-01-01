namespace Loupedeck.TeleprompterForLogiPlugin.Tests.Obs
{
    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    using Xunit;

    public class ObsServerSettingsTests
    {
        [Fact]
        public void ReadsThePortAndPassword()
        {
            var settings = ObsServerSettings.Parse("""{"server_enabled":true,"server_port":4456,"server_password":"secret","auth_required":true}""");

            Assert.True(settings.Enabled);
            Assert.Equal(4456, settings.Port);
            Assert.Equal("secret", settings.Password);
        }

        [Fact]
        public void NoticesTheServerIsOff() => Assert.False(ObsServerSettings.Parse("""{"server_enabled":false,"server_port":4455}""").Enabled);

        [Fact]
        public void CopesWithNoPassword() => Assert.Equal("", ObsServerSettings.Parse("""{"server_enabled":true,"server_port":4455}""").Password);

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{}")]
        [InlineData("""{"server_enabled":true}""")]
        [InlineData("""{"server_enabled":"yes","server_port":4455}""")]
        [InlineData("""{"server_enabled":true,"server_port":"4455"}""")]
        [InlineData("""{"server_enabled":true,"server_port":0}""")]
        [InlineData("""{"server_enabled":true,"server_port":65536}""")]
        [InlineData("""{"server_enabled":true,"server_port":4455.5}""")]
        [InlineData("""{"server_enabled":true,"server_port":4455,"server_password":7}""")]
        public void RejectsSettingsItCannotUse(String json) => Assert.Null(ObsServerSettings.Parse(json));

        [Fact]
        public void MissingFileMeansNoSettings() => Assert.Null(ObsServerSettings.Read(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));

        [Fact]
        public void NeverShowsThePasswordAsText() =>
            Assert.Equal("port 4455, server on", ObsServerSettings.Parse("""{"server_enabled":true,"server_port":4455,"server_password":"secret"}""").ToString());
    }
}
