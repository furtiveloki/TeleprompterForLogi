namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>One websocket connection to OBS. Tests use a fake.</summary>
    internal interface IObsSocket : IDisposable
    {
        /// <summary>Why OBS closed the connection, if it said.</summary>
        Int32? CloseCode { get; }

        Task ConnectAsync(Int32 port, CancellationToken cancellationToken);

        Task SendAsync(String message, CancellationToken cancellationToken);

        /// <summary>The next message, or null once OBS has closed the connection.</summary>
        Task<String> ReceiveAsync(CancellationToken cancellationToken);
    }
}
