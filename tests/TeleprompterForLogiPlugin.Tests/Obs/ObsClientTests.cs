namespace Loupedeck.TeleprompterForLogiPlugin.Tests.Obs
{
    using System.Text.Json.Nodes;

    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    using Xunit;

    public class ObsClientTests
    {
        private const String ServerOn = """{"server_enabled":true,"server_port":4455,"server_password":"secret"}""";
        private static readonly TimeSpan Quick = TimeSpan.FromMilliseconds(20);
        private static readonly TimeSpan Never = TimeSpan.FromHours(1);

        private readonly FakeObs _obs = new();
        private String _settings = ServerOn;

        [Fact]
        public async Task ConnectsAndReadsTheTeleprompter()
        {
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);

                Assert.Equal([new Teleprompter("one", 50, false, true, 0)], client.State.Teleprompters);
            }
        }

        [Fact]
        public async Task LogsInWithoutSendingThePassword()
        {
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);

                var identify = this._obs.Identify();
                Assert.Equal(ObsLogin.Answer("secret", "s", "c"), identify.GetProperty("authentication").GetString());
                Assert.DoesNotContain("secret", identify.ToString());
            }
        }

        [Fact]
        public async Task SendsNoAnswerWhenObsAsksForNoLogin()
        {
            this._obs.AsksForLogin = false;
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);

                Assert.False(this._obs.Identify().TryGetProperty("authentication", out _));
            }
        }

        [Fact]
        public async Task SaysWhenTheServerIsOffWithoutConnecting()
        {
            this._settings = """{"server_enabled":false,"server_port":4455}""";
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.ServerOff);

                Assert.Equal(0, this._obs.Connections);
                this._settings = ServerOn;
                await Until(() => client.State.Status == ObsStatus.Ready);
            }
        }

        [Fact]
        public async Task WaitsForObsToStart()
        {
            this._obs.Running = false;
            using (var client = this.Start())
            {
                await Task.Delay(100, TestContext.Current.CancellationToken);
                Assert.Equal(ObsStatus.NotRunning, client.State.Status);

                this._obs.Running = true;
                await Until(() => client.State.Status == ObsStatus.Ready);
            }
        }

        [Fact]
        public async Task ReconnectsAfterObsRestarts()
        {
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);
                this._obs.Stop();
                await Until(() => client.State.Status == ObsStatus.NotRunning);
                Assert.Empty(client.State.Teleprompters);

                this._obs.Running = true;
                await Until(() => client.State.Status == ObsStatus.Ready);
            }
        }

        // Each failed login is written to OBS's log, so don't keep trying at full speed
        [Fact]
        public async Task SlowsDownAfterAFailedLogin()
        {
            this._obs.AcceptsLogin = false;
            using (var client = this.Start(loginRetry: Never))
            {
                await Until(() => client.State.Status == ObsStatus.LoginFailed);
                await Task.Delay(150, TestContext.Current.CancellationToken);

                Assert.Equal(1, this._obs.Connections);
            }
        }

        [Fact]
        public async Task GivesUpOnAServerThatSaysNothingThenTriesAgain()
        {
            this._obs.SaysHello = false;
            using (this.Start(loginTimeout: Quick))
            {
                await Until(() => this._obs.Connections >= 2);
            }
        }

        [Fact]
        public async Task TriesAgainWhileObsIsNotReady()
        {
            this._obs.NotReadyCount = 3;
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);

                Assert.Equal(1, this._obs.Connections);
            }
        }

        [Fact]
        public async Task SaysWhenThereIsNoTeleprompterThenFindsANewOne()
        {
            this._obs.Teleprompters.Clear();
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.NoTeleprompter);

                this._obs.Teleprompters["two"] = "{}";
                this._obs.Raise("InputCreated", """{"inputUuid":"two","inputKind":"furtiveloki_teleprompter"}""");
                await Until(() => client.State.Status == ObsStatus.Ready);
                Assert.Equal([new Teleprompter("two", 100, false, true, 0)], client.State.Teleprompters);
            }
        }

        [Fact]
        public async Task TreatsAMissingScriptAsNoTeleprompter()
        {
            this._obs.KnowsTheKind = false;
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.NoTeleprompter);
            }
        }

        [Fact]
        public async Task FollowsChangesMadeInObs()
        {
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);
                var changes = 0;
                client.StateChanged += (_, _) => Interlocked.Increment(ref changes);

                this._obs.Raise("InputSettingsChanged", """{"inputUuid":"one","inputSettings":{"speed":70,"paused":true}}""");
                await Until(() => client.State.Teleprompters[0] == new Teleprompter("one", 70, true, true, 0));
                await Until(() => Volatile.Read(ref changes) == 1);
            }
        }

        [Fact]
        public async Task IgnoresOtherSourcesAndOddMessages()
        {
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);
                var before = client.State;

                this._obs.Raise("InputSettingsChanged", """{"inputUuid":"camera","inputSettings":{"speed":70}}""");
                this._obs.Raise("InputSettingsChanged", "[]");
                this._obs.Raise("SomethingNew", "null");
                foreach (var odd in new[] { "not json", "[]", "null", "{}", """{"op":"5"}""", """{"op":5}""", """{"op":7,"d":{"requestId":"999"}}""", """{"op":99,"d":{}}""" })
                {
                    this._obs.Send(odd);
                }
                this._obs.Raise("InputSettingsChanged", """{"inputUuid":"one","inputSettings":{"speed":70}}""");

                await Until(() => client.State.Teleprompters[0].Speed > before.Teleprompters[0].Speed);
                Assert.Equal(before.Teleprompters[0] with { Speed = 70 }, Assert.Single(client.State.Teleprompters));
                Assert.Equal(1, this._obs.Connections);
            }
        }

        [Fact]
        public async Task ForgetsARemovedTeleprompter()
        {
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);

                this._obs.Raise("InputRemoved", """{"inputUuid":"one"}""");
                await Until(() => client.State.Status == ObsStatus.NoTeleprompter);
            }
        }

        // OBS warns that requests made during the change can crash it
        [Fact]
        public async Task SendsNothingWhileTheSceneCollectionChanges()
        {
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);
                this._obs.Raise("CurrentSceneCollectionChanging", """{"sceneCollectionName":"a"}""");
                await Until(() => client.State.Status == ObsStatus.NoTeleprompter);
                var requests = this._obs.RequestTypes().Length;

                this._obs.Raise("InputCreated", """{"inputUuid":"two","inputKind":"furtiveloki_teleprompter"}""");
                Assert.False(client.TrySend("TriggerHotkeyByName", []));
                await Task.Delay(100, TestContext.Current.CancellationToken);
                Assert.Equal(requests, this._obs.RequestTypes().Length);

                this._obs.Raise("CurrentSceneCollectionChanged", """{"sceneCollectionName":"b"}""");
                await Until(() => client.State.Status == ObsStatus.Ready);
            }
        }

        [Fact]
        public async Task SendsRequestsOnlyWhenReady()
        {
            this._obs.Running = false;
            using (var client = this.Start())
            {
                Assert.False(client.TrySend("TriggerHotkeyByName", new JsonObject { ["hotkeyName"] = "teleprompter_back" }));
                this._obs.Running = true;
                await Until(() => client.State.Status == ObsStatus.Ready);

                Assert.True(client.TrySend("TriggerHotkeyByName", new JsonObject { ["hotkeyName"] = "teleprompter_back" }));
                await Until(() => this._obs.RequestTypes().Contains("TriggerHotkeyByName"));
            }
        }

        [Fact]
        public async Task StopsWhenDisposed()
        {
            // The end of the using block disposes it again, which must be harmless
            using (var client = this.Start())
            {
                await Until(() => client.State.Status == ObsStatus.Ready);
                client.Dispose();
                var connections = this._obs.Connections;
                await Task.Delay(100, TestContext.Current.CancellationToken);

                Assert.Equal(connections, this._obs.Connections);
                Assert.False(client.TrySend("TriggerHotkeyByName", []));
            }
        }

        private ObsClient Start(TimeSpan? loginRetry = null, TimeSpan? loginTimeout = null)
        {
            var timings = new ObsClientTimings(Retry: Quick, LoginRetry: loginRetry ?? Quick, LoginTimeout: loginTimeout ?? TimeSpan.FromSeconds(5), NotReadyRetry: Quick);
            var client = new ObsClient(() => ObsServerSettings.Parse(this._settings), this._obs.CreateSocket, timings);
            client.Start();
            return client;
        }

        private static async Task Until(Func<Boolean> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < deadline, "Timed out waiting");
                await Task.Delay(5, TestContext.Current.CancellationToken);
            }
        }
    }
}
