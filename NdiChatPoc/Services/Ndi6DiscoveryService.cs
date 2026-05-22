namespace NdiChatPoc.Services;

/// <summary>
/// Manages NDI 6 Send/Recv Advertiser and Recv Listener (receiver connect commands).
/// </summary>
public sealed class Ndi6DiscoveryService : IDisposable
{
    private IntPtr _sendAdvertiser;
    private IntPtr _recvAdvertiser;
    private IntPtr _recvListener;
    private readonly Action<string> _log;

    public Ndi6DiscoveryService(Action<string> log)
    {
        _log = log;
    }

    public static bool IsSupported => NdiInterop.IsNdi6Available;

    public bool TryStartSendAdvertiser(IntPtr senderHandle, string? discoveryServerUrl, bool enabled)
    {
        StopSendAdvertiser(senderHandle);
        if (!enabled || !IsSupported || senderHandle == IntPtr.Zero)
        {
            return false;
        }

        _sendAdvertiser = NdiInterop.CreateSendAdvertiser(discoveryServerUrl);
        if (_sendAdvertiser == IntPtr.Zero)
        {
            _log("NDI 6: Send Advertiser failed (is NDI Discovery Server running?).");
            return false;
        }

        if (!NdiInterop.SendAdvertiserAddSender(_sendAdvertiser, senderHandle, allowMonitoring: true))
        {
            _log("NDI 6: Send Advertiser could not register sender.");
            StopSendAdvertiser(senderHandle);
            return false;
        }

        _log("NDI 6: Send Advertiser active (monitoring on Discovery Server).");
        return true;
    }

    public void StopSendAdvertiser(IntPtr senderHandle)
    {
        if (_sendAdvertiser != IntPtr.Zero && senderHandle != IntPtr.Zero)
        {
            NdiInterop.SendAdvertiserRemoveSender(_sendAdvertiser, senderHandle);
        }

        if (_sendAdvertiser != IntPtr.Zero)
        {
            NdiInterop.DestroySendAdvertiser(_sendAdvertiser);
            _sendAdvertiser = IntPtr.Zero;
        }
    }

    public bool TryStartRecvAdvertiser(
        IntPtr receiverHandle,
        string? discoveryServerUrl,
        bool enabled,
        string? inputGroupName,
        bool allowRemoteConnect)
    {
        StopRecvAdvertiser(receiverHandle);
        if (!enabled || !IsSupported || receiverHandle == IntPtr.Zero)
        {
            return false;
        }

        _recvAdvertiser = NdiInterop.CreateRecvAdvertiser(discoveryServerUrl);
        if (_recvAdvertiser == IntPtr.Zero)
        {
            _log("NDI 6: Recv Advertiser failed (Discovery Server required).");
            return false;
        }

        if (!NdiInterop.RecvAdvertiserAddReceiver(
                _recvAdvertiser,
                receiverHandle,
                allowControlling: allowRemoteConnect,
                allowMonitoring: true,
                inputGroupName))
        {
            _log("NDI 6: Recv Advertiser could not register receiver.");
            StopRecvAdvertiser(receiverHandle);
            return false;
        }

        _log(allowRemoteConnect
            ? "NDI 6: Recv Advertiser active (remote connect commands enabled)."
            : "NDI 6: Recv Advertiser active (monitoring only).");
        return true;
    }

    public void StopRecvAdvertiser(IntPtr receiverHandle)
    {
        if (_recvAdvertiser != IntPtr.Zero && receiverHandle != IntPtr.Zero)
        {
            NdiInterop.RecvAdvertiserRemoveReceiver(_recvAdvertiser, receiverHandle);
        }

        if (_recvAdvertiser != IntPtr.Zero)
        {
            NdiInterop.DestroyRecvAdvertiser(_recvAdvertiser);
            _recvAdvertiser = IntPtr.Zero;
        }
    }

    public bool TryStartRecvListener(string? discoveryServerUrl, bool enabled)
    {
        StopRecvListener();
        if (!enabled || !IsSupported)
        {
            return false;
        }

        _recvListener = NdiInterop.CreateRecvListener(discoveryServerUrl);
        if (_recvListener == IntPtr.Zero)
        {
            _log("NDI 6: Recv Listener failed (Discovery Server required).");
            return false;
        }

        _log(NdiInterop.RecvListenerIsConnected(_recvListener)
            ? "NDI 6: Recv Listener connected to Discovery Server."
            : "NDI 6: Recv Listener created (waiting for Discovery Server).");
        return true;
    }

    public void StopRecvListener()
    {
        if (_recvListener != IntPtr.Zero)
        {
            NdiInterop.DestroyRecvListener(_recvListener);
            _recvListener = IntPtr.Zero;
        }
    }

    public IReadOnlyList<NdiAdvertisedReceiver> RefreshRemoteReceivers(uint waitMs = 500)
    {
        if (_recvListener == IntPtr.Zero)
        {
            return Array.Empty<NdiAdvertisedReceiver>();
        }

        NdiInterop.RecvListenerWaitForReceivers(_recvListener, waitMs);
        return NdiInterop.RecvListenerGetReceivers(_recvListener);
    }

    public bool SendRemoteConnectCommand(string receiverUuid, string? ndiSourceName)
    {
        if (_recvListener == IntPtr.Zero)
        {
            return false;
        }

        var ok = NdiInterop.RecvListenerSendConnect(_recvListener, receiverUuid, ndiSourceName);
        if (ok)
        {
            _log($"NDI 6: Sent connect command to receiver {receiverUuid} -> \"{ndiSourceName ?? "(disconnect)"}\".");
        }
        else
        {
            _log($"NDI 6: Connect command failed for receiver {receiverUuid}.");
        }

        return ok;
    }

    public void Dispose()
    {
        StopRecvListener();
        if (_recvAdvertiser != IntPtr.Zero)
        {
            NdiInterop.DestroyRecvAdvertiser(_recvAdvertiser);
            _recvAdvertiser = IntPtr.Zero;
        }

        if (_sendAdvertiser != IntPtr.Zero)
        {
            NdiInterop.DestroySendAdvertiser(_sendAdvertiser);
            _sendAdvertiser = IntPtr.Zero;
        }
    }
}
