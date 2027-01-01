namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;

    /// <summary>
    /// One connection, from login until OBS closes it. Every message is handled in turn by one
    /// loop, so replies and events can't overwrite each other out of order.
    /// </summary>
    internal sealed class ObsSession
    {
        private const Int32 Hello = 0;
        private const Int32 Identify = 1;
        private const Int32 Identified = 2;
        private const Int32 Event = 5;
        private const Int32 Request = 6;
        private const Int32 RequestResponse = 7;

        private const Int32 RpcVersion = 1;
        private const Int32 ConfigEvents = 1 << 1;
        private const Int32 InputEvents = 1 << 3;
        private const Int32 NotReady = 207;
        private const Int32 AuthenticationFailed = 4009;
        private const Int32 MaxQueued = 256;

        private static readonly Teleprompter ScriptDefaults = new("", 100, false, true, 0);

        private readonly IObsSocket _socket;
        private readonly ObsClientTimings _timings;
        private readonly Action<ObsState> _publish;
        private readonly Channel<String> _outgoing = Channel.CreateBounded<String>(MaxQueued);

        // Only the message loop uses these
        private readonly Dictionary<String, Action<Int32, JsonElement>> _waiting = [];
        private readonly SortedDictionary<String, Teleprompter> _teleprompters = new(StringComparer.Ordinal);
        private Teleprompter _defaults = ScriptDefaults;
        private Int32 _load;
        private Boolean _retryLoad;

        private Int32 _lastRequest;
        private Boolean _collectionChanging;

        public ObsSession(IObsSocket socket, ObsClientTimings timings, Action<ObsState> publish)
        {
            this._socket = socket;
            this._timings = timings;
            this._publish = publish;
        }

        /// <summary>Can be called from any thread. Failures are only logged, because nothing waits for the reply.</summary>
        public Boolean TrySend(String requestType, JsonObject requestData) =>
            !Volatile.Read(ref this._collectionChanging) && this.Queue(this.NextId(), requestType, requestData);

        public async Task<ObsStatus> RunAsync(ObsServerSettings settings, CancellationToken stop)
        {
            if (!await this.LogInAsync(settings, stop).ConfigureAwait(false))
            {
                return this._socket.CloseCode == AuthenticationFailed ? ObsStatus.LoginFailed : ObsStatus.NotRunning;
            }
            using (var ended = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                var sending = this.SendQueuedAsync(ended.Token);
                try
                {
                    this.Load();
                    await this.HandleMessagesAsync(sending, ended.Token).ConfigureAwait(false);
                }
                finally
                {
                    await ended.CancelAsync().ConfigureAwait(false);
                    await sending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                }
            }
            return ObsStatus.NotRunning;
        }

        private async Task<Boolean> LogInAsync(ObsServerSettings settings, CancellationToken stop)
        {
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                limit.CancelAfter(this._timings.LoginTimeout);
                await this._socket.ConnectAsync(settings.Port, limit.Token).ConfigureAwait(false);
                if (await this.WaitForAsync(Hello, limit.Token).ConfigureAwait(false) is not JsonElement hello)
                {
                    return false;
                }
                var identify = new JsonObject { ["rpcVersion"] = RpcVersion, ["eventSubscriptions"] = ConfigEvents | InputEvents };
                if (hello.TryGet("authentication", out var login))
                {
                    identify["authentication"] = ObsLogin.Answer(settings.Password, login.GetText("salt"), login.GetText("challenge"));
                }
                await this._socket.SendAsync(Message(Identify, identify), limit.Token).ConfigureAwait(false);
                return await this.WaitForAsync(Identified, limit.Token).ConfigureAwait(false) != null;
            }
        }

        private async Task<JsonElement?> WaitForAsync(Int32 op, CancellationToken limit)
        {
            while (await this._socket.ReceiveAsync(limit).ConfigureAwait(false) is String message)
            {
                if (Parse(message) is var (received, data) && received == op)
                {
                    return data;
                }
            }
            return null;
        }

        private async Task SendQueuedAsync(CancellationToken ended)
        {
            await foreach (var message in this._outgoing.Reader.ReadAllAsync(ended).ConfigureAwait(false))
            {
                await this._socket.SendAsync(message, ended).ConfigureAwait(false);
            }
        }

        private async Task HandleMessagesAsync(Task sending, CancellationToken ended)
        {
            Task<String> receiving = null;
            Task retry = null;
            while (true)
            {
                receiving ??= this._socket.ReceiveAsync(ended);
                if (this._retryLoad)
                {
                    this._retryLoad = false;
                    retry = Task.Delay(this._timings.NotReadyRetry, ended);
                }
                var done = await Task.WhenAny(retry == null ? [receiving, sending] : [receiving, sending, retry]).ConfigureAwait(false);
                await done.ConfigureAwait(false); // passes on a failure to send or receive
                if (done == retry)
                {
                    retry = null;
                    this.Load();
                }
                else if (done == receiving)
                {
                    if (await receiving.ConfigureAwait(false) is not String message)
                    {
                        return;
                    }
                    receiving = null;
                    this.Handle(message);
                }
            }
        }

        private void Handle(String message)
        {
            if (Parse(message) is not var (op, data))
            {
                return;
            }
            if (op == Event && data.TryGet("eventData", out var eventData))
            {
                this.HandleEvent(data.GetText("eventType"), eventData);
            }
            else if (op == RequestResponse && data.TryGet("requestStatus", out var status))
            {
                this.HandleResponse(data, (Int32)(status.GetNumber("code") ?? 0), status.GetBoolean("result") == true);
            }
        }

        private void HandleEvent(String type, JsonElement data)
        {
            var id = data.GetText("inputUuid");
            switch (type)
            {
                case "InputSettingsChanged" when id != null && this._teleprompters.ContainsKey(id) && data.TryGet("inputSettings", out var settings):
                    this._teleprompters[id] = Teleprompter.FromSettings(id, settings, this._defaults);
                    this.Publish();
                    break;
                case "InputCreated" when data.GetText("inputKind") == Teleprompter.Kind:
                    this.Load();
                    break;
                case "InputRemoved" when id != null && this._teleprompters.Remove(id):
                    this.Publish();
                    break;
                case "CurrentSceneCollectionChanging":
                    Volatile.Write(ref this._collectionChanging, true);
                    this._load++; // ignore replies that are still on their way
                    this._teleprompters.Clear();
                    this.Publish();
                    break;
                case "CurrentSceneCollectionChanged":
                    Volatile.Write(ref this._collectionChanging, false);
                    this.Load();
                    break;
                default:
                    break;
            }
        }

        private void HandleResponse(JsonElement data, Int32 code, Boolean succeeded)
        {
            data.TryGet("responseData", out var response);
            if (data.GetText("requestId") is String id && this._waiting.Remove(id, out var handle))
            {
                handle(succeeded ? 0 : code, response);
            }
            else if (!succeeded)
            {
                PluginLog.Warning($"OBS refused a request, code {code}");
            }
        }

        // Finds the teleprompters: the default settings, then the list, then each one's settings
        private void Load()
        {
            if (this._collectionChanging)
            {
                return;
            }
            var load = ++this._load;
            this.Ask(load, "GetInputDefaultSettings", new JsonObject { ["inputKind"] = Teleprompter.Kind }, (error, defaults) =>
            {
                if (error != 0)
                {
                    // The script isn't loaded. OBS may still list teleprompters, but they do nothing.
                    this._teleprompters.Clear();
                    this.Publish();
                    return;
                }
                this._defaults = defaults.TryGet("defaultInputSettings", out var settings)
                    ? Teleprompter.FromSettings("", settings, ScriptDefaults)
                    : ScriptDefaults;
                this.Ask(load, "GetInputList", new JsonObject { ["inputKind"] = Teleprompter.Kind }, (_, list) => this.LoadEach(load, list));
            });
        }

        private void LoadEach(Int32 load, JsonElement list)
        {
            String[] ids = list.TryGet("inputs", out var inputs) && inputs.ValueKind == JsonValueKind.Array
                ? [.. inputs.EnumerateArray().Select(input => input.GetText("inputUuid")).Where(id => id != null)]
                : [];
            this._teleprompters.Clear();
            var left = ids.Length;
            if (left == 0)
            {
                this.Publish();
            }
            foreach (var id in ids)
            {
                this.Ask(load, "GetInputSettings", new JsonObject { ["inputUuid"] = id }, (error, response) =>
                {
                    if (error == 0 && response.TryGet("inputSettings", out var settings))
                    {
                        this._teleprompters[id] = Teleprompter.FromSettings(id, settings, this._defaults);
                    }
                    if (--left == 0)
                    {
                        this.Publish();
                    }
                });
            }
        }

        private void Ask(Int32 load, String requestType, JsonObject requestData, Action<Int32, JsonElement> handle)
        {
            var id = this.NextId();
            this._waiting[id] = (error, response) =>
            {
                if (load != this._load)
                {
                    return; // a newer load has started
                }
                if (error == NotReady)
                {
                    this._load++;
                    this._retryLoad = true;
                    return;
                }
                handle(error, response);
            };
            this.Queue(id, requestType, requestData);
        }

        private void Publish() => this._publish(new ObsState(
            this._teleprompters.Count == 0 ? ObsStatus.NoTeleprompter : ObsStatus.Ready, [.. this._teleprompters.Values]));

        private Boolean Queue(String id, String requestType, JsonObject requestData) => this._outgoing.Writer.TryWrite(
            Message(Request, new JsonObject { ["requestType"] = requestType, ["requestId"] = id, ["requestData"] = requestData }));

        private String NextId() => Interlocked.Increment(ref this._lastRequest).ToString(CultureInfo.InvariantCulture);

        private static String Message(Int32 op, JsonObject data) => new JsonObject { ["op"] = op, ["d"] = data }.ToJsonString();

        private static (Int32 Op, JsonElement Data)? Parse(String message)
        {
            try
            {
                using (var document = JsonDocument.Parse(message))
                {
                    var root = document.RootElement;
                    return root.GetNumber("op") is Double op && root.TryGet("d", out var data) ? ((Int32)op, data.Clone()) : null;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
