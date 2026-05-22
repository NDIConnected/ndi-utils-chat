using System;
using System.Threading;
using System.Threading.Tasks;
using NdiChat.Core;
using NdiChat.Core.Models;

namespace NdiChatPoc.Services;

public sealed class NdiChatReceiverClient : IDisposable
{
    private readonly ChatMetadataSerializer _serializer;
    private readonly Action<string> _log;
    private NdiRecvHandle? _recvHandle;
    private NdiSource? _connectedSource;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoop;
    private Task? _watchLoop;

    public event Action<ChatSessionMetadata>? SessionReceived;
    public event Action? ConnectionLost;

    public NdiChatReceiverClient(ChatMetadataSerializer serializer, Action<string> log)
    {
        _serializer = serializer;
        _log = log;
    }

    public bool Connect(NdiSource source)
    {
        if (_recvHandle is not null)
        {
            return true;
        }

        if (!NdiInterop.Initialize())
        {
            _log("NDI initialization failed.");
            return false;
        }

        _recvHandle = NdiInterop.CreateReceiver(source);
        if (_recvHandle is null)
        {
            _log("Unable to create NDI receiver.");
            return false;
        }

        _connectedSource = source;
        _log($"Connected to source {source.Name}");
        _cts = new CancellationTokenSource();
        _receiveLoop = Task.Run(() => ReceiveLoopAsync(_cts.Token));
        _watchLoop = Task.Run(() => WatchSourceAsync(_cts.Token));
        return true;
    }

    public void Disconnect()
    {
        try
        {
            _cts?.Cancel();
            _receiveLoop?.Wait(2000);
            _watchLoop?.Wait(2000);
        }
        catch
        {
            // ignore
        }

        if (_recvHandle is not null)
        {
            NdiInterop.DestroyReceiver(_recvHandle.Value);
            _recvHandle = null;
            _log("Receiver disconnected.");
        }

        _connectedSource = null;
    }

    public bool SendUpstream(ChatSessionMetadata session)
    {
        if (_recvHandle is null)
        {
            return false;
        }

        try
        {
            var xml = _serializer.Serialize(session);
            _log($"Receiver -> upstream XML ({xml.Length} chars): {xml}");
            NdiInterop.SendMetadataFromReceiver(_recvHandle.Value, xml);
            _log($"Sent upstream metadata with {session.Messages.Count} message(s).");
            return true;
        }
        catch (Exception ex)
        {
            _log($"Receiver send upstream error: {ex.Message}");
            return false;
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        if (_recvHandle is null)
        {
            return;
        }

        while (!token.IsCancellationRequested)
        {
            try
            {
                var frameType = NdiInterop.CaptureReceiverFrame(_recvHandle.Value, TimeSpan.FromMilliseconds(250), out var xml);
                if (frameType == NdiInteropFrameType.Error)
                {
                    _log("Receiver: NDI frame error.");
                    ConnectionLost?.Invoke();
                    break;
                }

                if (frameType != NdiInteropFrameType.Metadata || xml is null)
                {
                    await Task.Delay(50, token);
                    continue;
                }

                _log($"Receiver <- downstream XML ({xml.Length} chars): {xml}");
                var session = _serializer.Deserialize(xml);
                if (session is null)
                {
                    _log("Receiver: deserialization returned null (non-chat or invalid).");
                    continue;
                }

                _log($"Receiver: deserialized session {session.SessionId} with {session.Messages.Count} message(s).");
                SessionReceived?.Invoke(session);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log($"Receiver loop error: {ex.Message}");
                await Task.Delay(250, token);
            }
        }
    }

    private async Task WatchSourceAsync(CancellationToken token)
    {
        if (_connectedSource is null)
        {
            return;
        }

        var source = _connectedSource.Value;
        while (!token.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), token);
            if (!NdiInterop.IsSourceAvailable(source))
            {
                _log($"NDI source \"{source.Name}\" is no longer on the network.");
                ConnectionLost?.Invoke();
                break;
            }
        }
    }

    public void Dispose()
    {
        Disconnect();
        _cts?.Dispose();
    }
}
