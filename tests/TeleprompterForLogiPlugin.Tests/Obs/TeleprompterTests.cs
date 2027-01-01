namespace Loupedeck.TeleprompterForLogiPlugin.Tests.Obs
{
    using System.Text.Json;

    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    using Xunit;

    public class TeleprompterTests
    {
        private static readonly Teleprompter Defaults = new("", 100, false, true, 0);

        [Fact]
        public void ReadsTheSettings() =>
            Assert.Equal(
                new Teleprompter("id", 50, true, false, -2.5),
                Read("""{"speed":50,"paused":true,"show_speed":false,"scroll_by":-2.5,"file":"words.txt"}"""));

        // OBS leaves out any setting that still has its default value
        [Fact]
        public void UsesTheDefaultsForMissingSettings() => Assert.Equal(Defaults with { Id = "id" }, Read("{}"));

        [Theory]
        [InlineData("-5", 0)]
        [InlineData("5000", 1000)]
        [InlineData("1e400", 100)]
        [InlineData("\"fast\"", 100)]
        [InlineData("null", 100)]
        public void KeepsTheSpeedInRange(String speed, Double expected) => Assert.Equal(expected, Read($$"""{"speed":{{speed}}}""").Speed);

        [Theory]
        [InlineData("[]")]
        [InlineData("null")]
        [InlineData("""{"paused":1,"show_speed":"no","scroll_by":"3"}""")]
        public void IgnoresValuesOfTheWrongType(String json) => Assert.Equal(Defaults with { Id = "id" }, Read(json));

        private static Teleprompter Read(String json)
        {
            using (var document = JsonDocument.Parse(json))
            {
                return Teleprompter.FromSettings("id", document.RootElement, Defaults);
            }
        }
    }
}
