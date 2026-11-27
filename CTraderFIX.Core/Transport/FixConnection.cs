
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using CTraderFIX.Core.Protocol;

namespace CTraderFIX.Core.Transport;

public sealed class FixConnection : IAsyncDisposable
{
    private readonly FixConnectionOptions _options;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private TcpClient? _client;
    private SslStream? _stream;
    private CancellationTokenSource? _cts;
    private Task? _readerTask;
    private int _sequenceNumber;

    public bool IsConnected =>
        _client?.Connected == true && _stream != null;

    public bool IsLoggedOn { get; private set; }

    public event Action<FixMessage>? MessageReceived;
    public event Action<string>? StatusChanged;
    public event Action<Exception>? ErrorOccurred;

    public FixConnection(FixConnectionOptions options)
    {
        _options = options;
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (IsConnected)
            throw new InvalidOperationException("Already connected.");

        _client = new TcpClient();

        await _client.ConnectAsync(
            _options.Host,
            _options.Port,
            cancellationToken);

        _stream = new SslStream(_client.GetStream(), false);

        await _stream.AuthenticateAsClientAsync(
        new SslClientAuthenticationOptions
        {
        TargetHost = _options.Host,
        EnabledSslProtocols = System.Security.Authentication.SslProtocols.None
        },
        cancellationToken);

        _cts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);

        _sequenceNumber = 0;
        IsLoggedOn = false;

        StatusChanged?.Invoke("TLS connection established.");

        _readerTask = ReadLoopAsync(_cts.Token);

        await SendLogonAsync();
    }

    private async Task SendLogonAsync()
    {
        var fields = new List<KeyValuePair<int, string>>
        {
            new(98, "0"),
            new(108, _options.HeartbeatSeconds.ToString()),
            new(141, "Y"),
            new(553, _options.Username),
            new(554, _options.Password)
        };

        await SendAsync("A", fields);
    }

    public async Task SendAsync(
        string messageType,
        IEnumerable<KeyValuePair<int, string>> fields)
    {
        if (_stream == null)
            throw new InvalidOperationException("Not connected.");

        await _sendLock.WaitAsync();

        try
        {
            var nextSequence = ++_sequenceNumber;

            var raw = FixMessage.Build(
                messageType,
                _options.SenderCompId,
                _options.TargetCompId,
                _options.TargetSubId,
                _options.SenderSubId,
                nextSequence,
                fields);

            var bytes = Encoding.ASCII.GetBytes(raw);

            await _stream.WriteAsync(bytes);
            await _stream.FlushAsync();
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        var pending = new List<byte>();

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var count = await _stream!.ReadAsync(
                    buffer,
                    cancellationToken);

                if (count == 0)
                    throw new IOException("Server closed the connection.");

                for (var i = 0; i < count; i++)
                    pending.Add(buffer[i]);

                while (TryExtractMessage(pending, out var raw))
                {
                    var message = FixMessage.Parse(raw);
                    await HandleMessageAsync(message);
                    MessageReceived?.Invoke(message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(ex);
            StatusChanged?.Invoke("Connection error: " + ex.Message);
            IsLoggedOn = false;
        }
    }

    private static bool TryExtractMessage(
        List<byte> pending,
        out string message)
    {
        message = string.Empty;

        var data = Encoding.ASCII.GetString(pending.ToArray());

        var start = data.IndexOf("8=FIX.4.4\x01", StringComparison.Ordinal);

        if (start < 0)
        {
            pending.Clear();
            return false;
        }

        if (start > 0)
            pending.RemoveRange(0, start);

        data = Encoding.ASCII.GetString(pending.ToArray());

        var checksumStart = data.IndexOf("\x0110=", StringComparison.Ordinal);

        if (checksumStart < 0)
            return false;

        var end = data.IndexOf('\x01', checksumStart + 1);

        if (end < 0)
            return false;

        var length = end + 1;

        message = data[..length];
        pending.RemoveRange(0, length);

        return true;
    }

    private async Task HandleMessageAsync(FixMessage message)
    {
        var type = message.Get(35);

        switch (type)
        {
            case "A":
                IsLoggedOn = true;
                StatusChanged?.Invoke("FIX session logged on.");
                break;

            case "5":
                IsLoggedOn = false;
                StatusChanged?.Invoke(
                    "Server Logout: " + message.Get(58));
                break;

            case "0":
                // Heartbeat received.
                break;

            case "1":
                var testRequestId = message.Get(112);

                await SendAsync("0",
                    testRequestId == null
                        ? Array.Empty<KeyValuePair<int, string>>()
                        : new[] { new KeyValuePair<int, string>(112, testRequestId) });
                break;

            case "3":
                StatusChanged?.Invoke(
                    "FIX Reject: " + message.Get(58));
                break;

            case "Y":
                StatusChanged?.Invoke(
                    "Market data request rejected: " + message.Get(58));
                break;
        }
    }

    public async Task DisconnectAsync()
    {
        if (_stream != null && IsLoggedOn)
        {
            try
            {
                await SendAsync(
                    "5",
                    Array.Empty<KeyValuePair<int, string>>());
            }
            catch
            {
                // Continue closing the connection.
            }
        }

        IsLoggedOn = false;

        if (_cts != null)
        {
            await _cts.CancelAsync();
        }

        _client?.Close();

        if (_readerTask != null)
        {
            try { await _readerTask; }
            catch (OperationCanceledException) { }
        }

        _stream?.Dispose();
        _client?.Dispose();
        _cts?.Dispose();

        _stream = null;
        _client = null;
        _cts = null;

        StatusChanged?.Invoke("Disconnected.");
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _sendLock.Dispose();
    }
}
