namespace Loupedeck.TeleprompterForLogiPlugin.Tests.Obs
{
    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    using Xunit;

    public class ObsLoginTests
    {
        // The expected answer was worked out separately, with openssl and the steps in protocol.md
        [Fact]
        public void AnswersTheChallengeAsTheProtocolDescribes() =>
            Assert.Equal("8jAr5mtKg/7rADqpWqgQHhqEKJJRcycwVxB3q2WuMWY=", ObsLogin.Answer("a password", "a salt", "a challenge"));
    }
}
