using System;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SDVGLauncher.Services;

public sealed class DiscordRpcService : IDisposable
{
    private const string ApplicationId = "1586340130480984167";
    private readonly object _sync = new();
    private NamedPipeClientStream? _pipe;
    private CancellationTokenSource? _readerCancellation;
    private int _nextNonce;
    private bool _disposed;

    public event Action? Disconnected;

    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed) return false;

        for (var index = 0; index < 10; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidate = new NamedPipeClientStream(".", $"discord-ipc-{index}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await candidate.ConnectAsync(250, cancellationToken);
                lock (_sync)
                {
                    if (_disposed)
                    {
                        candidate.Dispose();
                        return false;
                    }

                    _pipe?.Dispose();
                    _readerCancellation?.Cancel();
                    _pipe = candidate;
                    _readerCancellation = new CancellationTokenSource();
                    _ = ReadResponsesAsync(candidate, _readerCancellation.Token);
                }

                await SendFrameAsync(candidate, 0, new
                {
                    v = 1,
                    client_id = ApplicationId
                }, cancellationToken);
                return true;
            }
            catch (Exception ex) when (ex is IOException or SocketException or TimeoutException)
            {
                candidate.Dispose();
                if (cancellationToken.IsCancellationRequested) cancellationToken.ThrowIfCancellationRequested();
            }
        }

        return false;
    }

    public async Task SetActivityAsync(string details, string state, DateTime startedAt, CancellationToken cancellationToken = default)
    {
        NamedPipeClientStream? pipe;
        lock (_sync) pipe = _pipe;
        if (pipe is null || !pipe.IsConnected) return;

        var nonce = Interlocked.Increment(ref _nextNonce).ToString();
        try
        {
            await SendFrameAsync(pipe, 1, new
            {
                cmd = "SET_ACTIVITY",
                args = new
                {
                    pid = Environment.ProcessId,
                    activity = new
                    {
                        details,
                        state,
                        timestamps = new { start = new DateTimeOffset(startedAt).ToUnixTimeSeconds() },
                        assets = new { large_image = "sdvg_launcher", large_text = "SDVG Launcher" },
                        instance = false
                    }
                },
                nonce
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            Disconnect(pipe);
        }
    }

    public async Task ClearActivityAsync(CancellationToken cancellationToken = default)
    {
        NamedPipeClientStream? pipe;
        lock (_sync) pipe = _pipe;
        if (pipe is null || !pipe.IsConnected) return;

        try
        {
            await SendFrameAsync(pipe, 1, new
            {
                cmd = "SET_ACTIVITY",
                args = new { pid = Environment.ProcessId, activity = (object?)null },
                nonce = Interlocked.Increment(ref _nextNonce).ToString()
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            Disconnect(pipe);
        }
    }

    private async Task ReadResponsesAsync(NamedPipeClientStream pipe, CancellationToken cancellationToken)
    {
        var header = new byte[8];
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await pipe.ReadExactlyAsync(header, cancellationToken);
                var length = BitConverter.ToInt32(header, 4);
                if (length < 0 || length > 1024 * 1024) throw new IOException("Invalid Discord IPC frame length.");
                var payload = new byte[length];
                await pipe.ReadExactlyAsync(payload, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
        {
            if (!cancellationToken.IsCancellationRequested) Disconnect(pipe);
        }
    }

    private static async Task SendFrameAsync(Stream stream, int opcode, object payload, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(payload);
        var header = new byte[8];
        BitConverter.GetBytes(opcode).CopyTo(header, 0);
        BitConverter.GetBytes(json.Length).CopyTo(header, 4);
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(json, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private void Disconnect(NamedPipeClientStream pipe)
    {
        var disconnected = false;
        lock (_sync)
        {
            if (ReferenceEquals(_pipe, pipe))
            {
                _pipe = null;
                _readerCancellation?.Cancel();
                _readerCancellation?.Dispose();
                _readerCancellation = null;
                pipe.Dispose();
                disconnected = true;
            }
        }

        if (disconnected) Disconnected?.Invoke();
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _readerCancellation?.Cancel();
            _readerCancellation?.Dispose();
            _readerCancellation = null;
            _pipe?.Dispose();
            _pipe = null;
        }
    }
}
