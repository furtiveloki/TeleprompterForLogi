namespace Loupedeck.TeleprompterForLogiPlugin.Tests.Obs
{
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading.Channels;

    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    /// <summary>A stand-in for OBS's websocket server. Message shapes are from obs-websocket's protocol.md.</summary>
    internal sealed class FakeObs
    {
        private readonly Lock _gate = new();
        private Socket _current;

        public Dictionary<String, String> Teleprompters { get; } = new() { ["one"] = """{"speed":50}""" };

        public List<JsonElement> Received { get; } = [];

        public Int32 Connections { get; private set; }

        public Boolean Running { get; set; } = true;

        public Boolean AsksForLogin { get; set; } = true;

        public Boolean AcceptsLogin { get; set; } = true;

        public Boolean SaysHello { get; set; } = true;

        /// <summary>How many requests to refuse with "not ready", as OBS does while starting.</summary>
        public Int32 NotReadyCount { get; set; }

        public Boolean KnowsTheKind { get; set; } = true;

        public IObsSocket CreateSocket() => new Socket(this);

        public void Send(String json) => this._current.ToClient.Writer.TryWrite(json);

        public void Raise(String type, String data) => this.Send($$$"""{"op":5,"d":{"eventType":"{{{type}}}","eventIntent":8,"eventData":{{{data}}}}}""");

        public void Stop()
        {
            this.Running = false;
            this._current.ToClient.Writer.TryComplete();
        }

        public String[] RequestTypes()
        {
            lock (this._gate)
            {
                return [.. this.Received.Where(m => m.GetProperty("op").GetInt32() == 6).Select(m => m.GetProperty("d").GetProperty("requestType").GetString())];
            }
        }

        public JsonElement Identify()
        {
            lock (this._gate)
            {
                return this.Received.First(m => m.GetProperty("op").GetInt32() == 1).GetProperty("d");
            }
        }

        private void Connect(Socket socket)
        {
            if (!this.Running)
            {
                throw new System.Net.WebSockets.WebSocketException("refused");
            }
            this.Connections++;
            this._current = socket;
            if (this.SaysHello)
            {
                this.Send(this.AsksForLogin
                    ? """{"op":0,"d":{"rpcVersion":1,"authentication":{"challenge":"c","salt":"s"}}}"""
                    : """{"op":0,"d":{"rpcVersion":1}}""");
            }
        }

        private void Receive(Socket socket, String json)
        {
            var message = JsonDocument.Parse(json).RootElement;
            lock (this._gate)
            {
                this.Received.Add(message);
            }
            var data = message.GetProperty("d");
            if (message.GetProperty("op").GetInt32() == 1)
            {
                if (this.AcceptsLogin)
                {
                    this.Send("""{"op":2,"d":{"negotiatedRpcVersion":1}}""");
                }
                else
                {
                    socket.CloseCode = 4009;
                    socket.ToClient.Writer.TryComplete();
                }
                return;
            }
            var (code, response) = this.Answer(data);
            this.Send(new JsonObject
            {
                ["op"] = 7,
                ["d"] = new JsonObject
                {
                    ["requestType"] = data.GetProperty("requestType").GetString(),
                    ["requestId"] = data.GetProperty("requestId").GetString(),
                    ["requestStatus"] = new JsonObject { ["result"] = code == 100, ["code"] = code },
                    ["responseData"] = response,
                },
            }.ToJsonString());
        }

        private (Int32 Code, JsonObject Response) Answer(JsonElement request)
        {
            if (this.NotReadyCount > 0)
            {
                this.NotReadyCount--;
                return (207, null);
            }
            switch (request.GetProperty("requestType").GetString())
            {
                case "GetInputDefaultSettings":
                    return this.KnowsTheKind
                        ? (100, new JsonObject { ["defaultInputSettings"] = JsonNode.Parse("""{"speed":100.0,"show_speed":true}""") })
                        : (605, null);
                case "GetInputList":
                    var inputs = this.Teleprompters.Keys.Select(id => (JsonNode)new JsonObject { ["inputUuid"] = id, ["inputName"] = id }).ToArray();
                    return (100, new JsonObject { ["inputs"] = new JsonArray(inputs) });
                case "GetInputSettings":
                    var found = this.Teleprompters.TryGetValue(request.GetProperty("requestData").GetProperty("inputUuid").GetString(), out var settings);
                    return found ? (100, new JsonObject { ["inputSettings"] = JsonNode.Parse(settings) }) : (600, null);
                default:
                    return (100, null);
            }
        }

        private sealed class Socket(FakeObs obs) : IObsSocket
        {
            public Channel<String> ToClient { get; } = Channel.CreateUnbounded<String>();

            public Int32? CloseCode { get; set; }

            public Task ConnectAsync(Int32 port, CancellationToken cancellationToken)
            {
                obs.Connect(this);
                return Task.CompletedTask;
            }

            public Task SendAsync(String message, CancellationToken cancellationToken)
            {
                obs.Receive(this, message);
                return Task.CompletedTask;
            }

            public async Task<String> ReceiveAsync(CancellationToken cancellationToken)
            {
                try
                {
                    return await this.ToClient.Reader.ReadAsync(cancellationToken);
                }
                catch (ChannelClosedException)
                {
                    return null;
                }
            }

            public void Dispose() => this.ToClient.Writer.TryComplete();
        }
    }
}
