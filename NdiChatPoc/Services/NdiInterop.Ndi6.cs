using System.Runtime.InteropServices;

namespace NdiChatPoc.Services;

/// <summary>
/// NDI 6.x APIs: Send/Recv Advertiser, Recv Listener (receiver commands). Requires Processing.NDI.Lib x64 6.x.
/// </summary>
internal static partial class NdiInterop
{
    internal enum NDIlib_receiver_type_e
    {
        NDIlib_receiver_type_none = 0,
        NDIlib_receiver_type_metadata = 1,
        NDIlib_receiver_type_video = 2,
        NDIlib_receiver_type_audio = 3
    }

    internal enum NDIlib_receiver_command_e
    {
        NDIlib_receiver_command_none = 0,
        NDIlib_receiver_command_connect = 1
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct NDIlib_send_advertiser_create_t
    {
        public string? p_url_address;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct NDIlib_recv_advertiser_create_t
    {
        public string? p_url_address;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct NDIlib_recv_listener_create_t
    {
        public string? p_url_address;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NDIlib_receiver_t
    {
        public IntPtr p_uuid;
        public IntPtr p_name;
        public IntPtr p_input_uuid;
        public IntPtr p_input_name;
        public IntPtr p_address;
        public IntPtr p_streams;
        public uint num_streams;
        public IntPtr p_commands;
        public uint num_commands;

        [MarshalAs(UnmanagedType.U1)]
        public bool events_subscribed;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NDIlib_listener_event
    {
        public IntPtr p_uuid;
        public IntPtr p_name;
        public IntPtr p_value;
    }

    private static bool? _ndi6Available;
    private static string? _sdkVersion;

    public static bool IsNdi6Available
    {
        get
        {
            if (_ndi6Available.HasValue)
            {
                return _ndi6Available.Value;
            }

            _ndi6Available = ProbeNdi6();
            return _ndi6Available.Value;
        }
    }

    public static string? SdkVersion
    {
        get
        {
            if (_sdkVersion != null)
            {
                return _sdkVersion;
            }

            if (!Initialize())
            {
                _sdkVersion = "unavailable";
                return _sdkVersion;
            }

            try
            {
                _sdkVersion = NDIlib_version();
            }
            catch
            {
                _sdkVersion = "unknown";
            }

            return _sdkVersion;
        }
    }

    private static bool ProbeNdi6()
    {
        if (!Initialize())
        {
            return false;
        }

        try
        {
            _ = NDIlib_version();
            return true;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    public static IntPtr CreateSendAdvertiser(string? discoveryServerUrl)
    {
        var settings = new NDIlib_send_advertiser_create_t
        {
            p_url_address = string.IsNullOrWhiteSpace(discoveryServerUrl) ? null : discoveryServerUrl
        };
        return NDIlib_send_advertiser_create(ref settings);
    }

    public static void DestroySendAdvertiser(IntPtr instance)
    {
        if (instance != IntPtr.Zero)
        {
            NDIlib_send_advertiser_destroy(instance);
        }
    }

    public static bool SendAdvertiserAddSender(IntPtr advertiser, IntPtr sender, bool allowMonitoring) =>
        NDIlib_send_advertiser_add_sender(advertiser, sender, allowMonitoring);

    public static bool SendAdvertiserRemoveSender(IntPtr advertiser, IntPtr sender) =>
        NDIlib_send_advertiser_del_sender(advertiser, sender);

    public static IntPtr CreateRecvAdvertiser(string? discoveryServerUrl)
    {
        var settings = new NDIlib_recv_advertiser_create_t
        {
            p_url_address = string.IsNullOrWhiteSpace(discoveryServerUrl) ? null : discoveryServerUrl
        };
        return NDIlib_recv_advertiser_create(ref settings);
    }

    public static void DestroyRecvAdvertiser(IntPtr instance)
    {
        if (instance != IntPtr.Zero)
        {
            NDIlib_recv_advertiser_destroy(instance);
        }
    }

    public static bool RecvAdvertiserAddReceiver(
        IntPtr advertiser,
        IntPtr receiver,
        bool allowControlling,
        bool allowMonitoring,
        string? inputGroupName) =>
        NDIlib_recv_advertiser_add_receiver(advertiser, receiver, allowControlling, allowMonitoring, inputGroupName);

    public static bool RecvAdvertiserRemoveReceiver(IntPtr advertiser, IntPtr receiver) =>
        NDIlib_recv_advertiser_del_receiver(advertiser, receiver);

    public static IntPtr CreateRecvListener(string? discoveryServerUrl)
    {
        var settings = new NDIlib_recv_listener_create_t
        {
            p_url_address = string.IsNullOrWhiteSpace(discoveryServerUrl) ? null : discoveryServerUrl
        };
        return NDIlib_recv_listener_create(ref settings);
    }

    public static void DestroyRecvListener(IntPtr instance)
    {
        if (instance != IntPtr.Zero)
        {
            NDIlib_recv_listener_destroy(instance);
        }
    }

    public static bool RecvListenerIsConnected(IntPtr listener) =>
        NDIlib_recv_listener_is_connected(listener);

    public static IReadOnlyList<NdiAdvertisedReceiver> RecvListenerGetReceivers(IntPtr listener)
    {
        var count = 0u;
        var ptr = NDIlib_recv_listener_get_receivers(listener, ref count);
        if (ptr == IntPtr.Zero || count == 0)
        {
            return Array.Empty<NdiAdvertisedReceiver>();
        }

        var size = Marshal.SizeOf<NDIlib_receiver_t>();
        var list = new List<NdiAdvertisedReceiver>((int)count);
        for (var i = 0; i < count; i++)
        {
            var raw = Marshal.PtrToStructure<NDIlib_receiver_t>(ptr + i * size);
            list.Add(MapReceiver(raw));
        }

        return list;
    }

    public static bool RecvListenerWaitForReceivers(IntPtr listener, uint timeoutMs) =>
        NDIlib_recv_listener_wait_for_receivers(listener, timeoutMs);

    public static bool RecvListenerSendConnect(IntPtr listener, string receiverUuid, string? sourceName) =>
        NDIlib_recv_listener_send_connect(listener, receiverUuid, sourceName);

    public static string? PtrToAnsiString(IntPtr ptr) =>
        ptr == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(ptr);

    private static NdiAdvertisedReceiver MapReceiver(NDIlib_receiver_t raw)
    {
        var commands = new List<NDIlib_receiver_command_e>();
        if (raw.p_commands != IntPtr.Zero && raw.num_commands > 0)
        {
            var elemSize = sizeof(int);
            for (var i = 0; i < raw.num_commands; i++)
            {
                commands.Add((NDIlib_receiver_command_e)Marshal.ReadInt32(raw.p_commands, i * elemSize));
            }
        }

        var streams = new List<NDIlib_receiver_type_e>();
        if (raw.p_streams != IntPtr.Zero && raw.num_streams > 0)
        {
            var elemSize = sizeof(int);
            for (var i = 0; i < raw.num_streams; i++)
            {
                streams.Add((NDIlib_receiver_type_e)Marshal.ReadInt32(raw.p_streams, i * elemSize));
            }
        }

        return new NdiAdvertisedReceiver(
            PtrToAnsiString(raw.p_uuid) ?? string.Empty,
            PtrToAnsiString(raw.p_name) ?? string.Empty,
            PtrToAnsiString(raw.p_input_name) ?? string.Empty,
            PtrToAnsiString(raw.p_address) ?? string.Empty,
            commands.Contains(NDIlib_receiver_command_e.NDIlib_receiver_command_connect),
            streams.Contains(NDIlib_receiver_type_e.NDIlib_receiver_type_metadata));
    }

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "NDIlib_version")]
    private static extern IntPtr NDIlib_version_native();

    private static string? NDIlib_version()
    {
        var ptr = NDIlib_version_native();
        return PtrToAnsiString(ptr);
    }

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_send_advertiser_create(ref NDIlib_send_advertiser_create_t p_create_settings);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_send_advertiser_destroy(IntPtr p_instance);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_send_advertiser_add_sender(IntPtr p_instance, IntPtr p_sender, [MarshalAs(UnmanagedType.U1)] bool allow_monitoring);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_send_advertiser_del_sender(IntPtr p_instance, IntPtr p_sender);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_recv_advertiser_create(ref NDIlib_recv_advertiser_create_t p_create_settings);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_recv_advertiser_destroy(IntPtr p_instance);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_recv_advertiser_add_receiver(
        IntPtr p_instance,
        IntPtr p_receiver,
        [MarshalAs(UnmanagedType.U1)] bool allow_controlling,
        [MarshalAs(UnmanagedType.U1)] bool allow_monitoring,
        string? p_input_group_name);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_recv_advertiser_del_receiver(IntPtr p_instance, IntPtr p_receiver);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_recv_listener_create(ref NDIlib_recv_listener_create_t p_create_settings);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_recv_listener_destroy(IntPtr p_instance);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_recv_listener_is_connected(IntPtr p_instance);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_recv_listener_get_receivers(IntPtr p_instance, ref uint p_num_receivers);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_recv_listener_wait_for_receivers(IntPtr p_instance, uint timeout_in_ms);

    [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_recv_listener_send_connect(IntPtr p_instance, string p_receiver_uuid, string? p_source_name);
}

public readonly record struct NdiAdvertisedReceiver(
    string Uuid,
    string Name,
    string InputGroup,
    string Address,
    bool SupportsConnectCommand,
    bool SupportsMetadata);
