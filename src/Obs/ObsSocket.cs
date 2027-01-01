namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.IO;
    using System.Net.WebSockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>The real connection. It only ever goes to this computer, because it carries a login.</summary>
    internal sealed class ObsSocket : IObsSocket
    {
        // Other sources' settings also arrive here and can be long, so longer messages are skipped
        // rather than ending the connection.
        internal const Int32 MaxMessageBytes = 1024 * 1024;

        private readonly ClientWebSocket _socket = new();
        private readonly Byte[] _buffer = new Byte[16 * 1024];

        public ObsSocket()
        {
            this._socket.Options.Proxy = null;
            this._socket.Options.AddSubProtocol("obswebsocket.json");
        }

        public Int32? CloseCode => (Int32?)this._socket.CloseStatus;

        public Task ConnectAsync(Int32 port, CancellationToken cancellationToken) =>
            this._socket.ConnectAsync(new UriBuilder("ws", "127.0.0.1", port).Uri, cancellationToken);

        public Task SendAsync(String message, CancellationToken cancellationToken) =>
            this._socket.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, cancellationToken);

        public async Task<String> ReceiveAsync(CancellationToken cancellationToken)
        {
            using (var message = new MemoryStream())
            {
                var tooLong = false;
                while (true)
                {
                    var part = await this._socket.ReceiveAsync(this._buffer, cancellationToken).ConfigureAwait(false);
                    if (part.MessageType == WebSocketMessageType.Close)
                    {
                        return null;
                    }
                    tooLong = tooLong || message.Length + part.Count > MaxMessageBytes;
                    if (!tooLong)
                    {
                        message.Write(this._buffer, 0, part.Count);
                    }
                    if (!part.EndOfMessage)
                    {
                        continue;
                    }
                    if (!tooLong)
                    {
                        return Encoding.UTF8.GetString(message.GetBuffer(), 0, (Int32)message.Length);
                    }
                    message.SetLength(0);
                    tooLong = false;
                }
            }
        }

        public void Dispose() => this._socket.Dispose();
    }
}
