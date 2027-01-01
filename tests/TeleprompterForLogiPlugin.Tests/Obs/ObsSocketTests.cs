namespace Loupedeck.TeleprompterForLogiPlugin.Tests.Obs
{
    using System.Net;
    using System.Net.Sockets;
    using System.Net.WebSockets;
    using System.Text;

    using Loupedeck.TeleprompterForLogiPlugin.Obs;

    using Xunit;

    // The real socket, against a websocket server on this computer
    public class ObsSocketTests
    {
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        [Fact]
        public async Task ExchangesMessagesAndReportsWhyItClosed()
        {
            await WithServerAsync(
                async server =>
                {
                    var buffer = new Byte[100];
                    var received = await server.ReceiveAsync(buffer, Ct);
                    await SendAsync(server, $"got {Encoding.UTF8.GetString(buffer, 0, received.Count)}");
                    await server.CloseOutputAsync((WebSocketCloseStatus)4009, "", Ct);
                },
                async client =>
                {
                    await client.SendAsync("héllo", Ct);
                    Assert.Equal("got héllo", await client.ReceiveAsync(Ct));
                    Assert.Null(await client.ReceiveAsync(Ct));
                    Assert.Equal(4009, client.CloseCode);
                });
        }

        [Fact]
        public async Task SkipsMessagesThatAreTooLong()
        {
            var longest = new String('a', ObsSocket.MaxMessageBytes);
            await WithServerAsync(
                async server =>
                {
                    await SendAsync(server, longest + "a");
                    await SendAsync(server, longest);
                    await SendAsync(server, "next");
                },
                async client =>
                {
                    Assert.Equal(longest.Length, (await client.ReceiveAsync(Ct)).Length);
                    Assert.Equal("next", await client.ReceiveAsync(Ct));
                });
        }

        private static Task SendAsync(WebSocket server, String text) =>
            server.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, Ct);

        private static async Task WithServerAsync(Func<WebSocket, Task> serve, Func<ObsSocket, Task> use)
        {
            var port = FreePort();
            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                listener.Start();
                var serving = Task.Run(async () => await serve((await (await listener.GetContextAsync()).AcceptWebSocketAsync("obswebsocket.json")).WebSocket), Ct);
                using (var client = new ObsSocket())
                {
                    await client.ConnectAsync(port, Ct);
                    await use(client).WaitAsync(TimeSpan.FromSeconds(10), Ct);
                    await serving.WaitAsync(TimeSpan.FromSeconds(10), Ct);
                }
            }
        }

        private static Int32 FreePort()
        {
            using (var probe = new TcpListener(IPAddress.Loopback, 0))
            {
                probe.Start();
                return ((IPEndPoint)probe.LocalEndpoint).Port;
            }
        }
    }
}
