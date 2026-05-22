using System;
using System.Threading;
using System.Threading.Tasks;
using NdiChat.Core;
using NdiChat.Core.Models;

namespace NdiChatPoc.Services;

public sealed class NdiChatSenderHub : IDisposable
{
    private readonly ChatMetadataSerializer _serializer;
    private readonly Action<string> _log;
    private readonly Ndi6DiscoveryService? _ndi6;
    private readonly Ndi6Options? _ndi6Options;
    private NdiSendHandle? _sendHandle;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoop;

    public event Action<ChatSessionMetadata>? SessionReceived;

    public NdiChatSenderHub(ChatMetadataSerializer serializer, Action<string> log)
        : this(serializer, log, null, null)
    {
    }

    public NdiChatSenderHub(
        ChatMetadataSerializer serializer,
        Action<string> log,
        Ndi6DiscoveryService? ndi6,
        Ndi6Options? ndi6Options)
    {
        _serializer = serializer;
        _log = log;
        _ndi6 = ndi6;
        _ndi6Options = ndi6Options;
    }

    public bool Start(string ndiName)
    {
        if (_sendHandle is not null)
        {
            return true;
        }

        if (!NdiInterop.Initialize())
        {
            _log("NDI initialization failed.");
            return false;
        }

        _sendHandle = NdiInterop.CreateSender(ndiName);
        if (_sendHandle is null)
        {
            _log("Unable to create NDI sender.");
            return false;
        }

        _log($"NDI Sender started as \"{ndiName}\"");
        if (_ndi6 is not null && _ndi6Options is not null)
        {
            _ndi6.TryStartSendAdvertiser(
                _sendHandle.Value.Handle,
                _ndi6Options.DiscoveryServerUrl,
                _ndi6Options.EnableSendAdvertiser);
            _ndi6.TryStartRecvListener(
                _ndi6Options.DiscoveryServerUrl,
                _ndi6Options.EnableRecvListener);
        }

        _cts = new CancellationTokenSource();
        _receiveLoop = Task.Run(() => ReceiveLoopAsync(_cts.Token));
        return true;
    }

    public void Stop()
    {
        try
        {
            _cts?.Cancel();
            _receiveLoop?.Wait(2000);
        }
        catch
        {
            // best effort
        }

        if (_sendHandle is not null)
        {
            _ndi6?.StopSendAdvertiser(_sendHandle.Value.Handle);
            _ndi6?.StopRecvListener();
            NdiInterop.DestroySender(_sendHandle.Value);
            _sendHandle = null;
            _log("NDI Sender stopped.");
        }
    }

    public bool Send(ChatSessionMetadata session)
    {
        if (_sendHandle is null)
        {
            return false;
        }

        var xml = _serializer.Serialize(session);
        _log($"Sender -> downstream XML ({xml.Length} chars): {xml}");
        NdiInterop.SendMetadata(_sendHandle.Value, xml);
        _log($"Sent metadata with {session.Messages.Count} message(s).");
        return true;
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        if (_sendHandle is null)
        {
            return;
        }

        while (!token.IsCancellationRequested)
        {
            try
            {
                var xml = NdiInterop.CaptureSenderMetadata(_sendHandle.Value, TimeSpan.FromMilliseconds(200));
                if (xml is null)
                {
                    await Task.Delay(50, token);
                    continue;
                }

                _log($"Sender <- upstream XML ({xml.Length} chars): {xml}");
                var session = _serializer.Deserialize(xml);
                if (session is null)
                {
                    _log("Received non-chat metadata at sender.");
                    continue;
                }

                _log($"Sender: deserialized session {session.SessionId} with {session.Messages.Count} message(s).");
                SessionReceived?.Invoke(session);
                NdiInterop.SendMetadata(_sendHandle.Value, xml); // rebroadcast
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log($"Sender receive loop error: {ex.Message}");
                await Task.Delay(250, token);
            }
        }
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}
