namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.IO;
    using System.Net.WebSockets;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    internal sealed record ObsClientTimings(TimeSpan Retry, TimeSpan LoginRetry, TimeSpan LoginTimeout, TimeSpan NotReadyRetry)
    {
        // OBS logs every failed login, so those are retried less often
        public static readonly ObsClientTimings Default = new(
            TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(500));
    }

    /// <summary>
    /// Stays connected to OBS on this computer, and keeps track of its teleprompters. Reads OBS's
    /// settings file before each attempt, so a changed port or password is picked up.
    /// </summary>
    internal sealed class ObsClient : IDisposable
    {
        private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(1);

        private readonly Func<ObsServerSettings> _readSettings;
        private readonly Func<IObsSocket> _createSocket;
        private readonly ObsClientTimings _timings;
        private readonly CancellationTokenSource _stop = new();
        private ObsState _state = new(ObsStatus.NotRunning, []);
        private ObsSession _session;
        private Task _running;

        public ObsClient()
            : this(() => ObsServerSettings.Read(ObsServerSettings.DefaultPath), () => new ObsSocket(), ObsClientTimings.Default)
        {
        }

        internal ObsClient(Func<ObsServerSettings> readSettings, Func<IObsSocket> createSocket, ObsClientTimings timings)
        {
            this._readSettings = readSettings;
            this._createSocket = createSocket;
            this._timings = timings;
        }

        /// <summary>Raised on a background thread.</summary>
        public event EventHandler StateChanged;

        public ObsState State => Volatile.Read(ref this._state);

        public void Start() => this._running ??= Task.Run(() => this.RunAsync(this._stop.Token));

        /// <summary>Queues a request without waiting. Returns false if there's no teleprompter to control.</summary>
        public Boolean TrySend(String requestType, JsonObject requestData) =>
            this.State.Status == ObsStatus.Ready && Volatile.Read(ref this._session)?.TrySend(requestType, requestData) == true;

        // _stop isn't disposed, because a session that's still ending may read its token
        public void Dispose()
        {
            this._stop.Cancel();
            try
            {
                this._running?.Wait(ShutdownTimeout);
            }
            catch (AggregateException)
            {
                // Cancelled, as asked
            }
            Volatile.Write(ref this._session, null);
        }

        private async Task RunAsync(CancellationToken stop)
        {
            while (true)
            {
                var status = await this.TryOnceAsync(stop).ConfigureAwait(false);
                this.SetState(new ObsState(status, []));
                await Task.Delay(status == ObsStatus.LoginFailed ? this._timings.LoginRetry : this._timings.Retry, stop).ConfigureAwait(false);
            }
        }

        // Returns why there's no connection, once there isn't one
        private async Task<ObsStatus> TryOnceAsync(CancellationToken stop)
        {
            var settings = this._readSettings();
            if (settings?.Enabled != true)
            {
                return settings == null ? ObsStatus.NotRunning : ObsStatus.ServerOff;
            }
            using (var socket = this._createSocket())
            {
                try
                {
                    var session = new ObsSession(socket, this._timings, this.SetState);
                    Volatile.Write(ref this._session, session);
                    return await session.RunAsync(settings, stop).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is WebSocketException or IOException || (ex is OperationCanceledException && !stop.IsCancellationRequested))
                {
                    return ObsStatus.NotRunning; // closed, crashed or not answering
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Keep trying, or a single unexpected message would stop the plugin until it's reloaded.
                    // Only the type is logged, as the message could quote what OBS sent.
                    PluginLog.Error($"The OBS connection failed: {ex.GetType().Name}");
                    return ObsStatus.NotRunning;
                }
                finally
                {
                    Volatile.Write(ref this._session, null);
                }
            }
        }

        private void SetState(ObsState state)
        {
            var old = this.State;
            Volatile.Write(ref this._state, state);
            if (old.Status != state.Status)
            {
                PluginLog.Info($"OBS: {state.Status}");
            }
            if (old.Status != state.Status || old.Teleprompters.Count + state.Teleprompters.Count > 0)
            {
                this.StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
