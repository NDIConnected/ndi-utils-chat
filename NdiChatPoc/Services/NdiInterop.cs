using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace NdiChatPoc.Services;

public enum NdiInteropFrameType
{
    None,
    Metadata,
    Error,
    StatusChange,
    Connection
}

/// <summary>
/// Minimal P/Invoke surface to the NDI native SDK needed for metadata-only chat.
/// </summary>
internal static partial class NdiInterop
{
    private const string NativeLib = "Processing.NDI.Lib.x64.dll";

    private static bool _initialized;

    public static bool Initialize()
    {
        if (_initialized)
        {
            return true;
        }

        if (!Environment.Is64BitProcess)
        {
            return false;
        }

        try
        {
            _initialized = NDIlib_initialize();
        }
        catch (DllNotFoundException)
        {
            _initialized = false;
        }
        catch (BadImageFormatException)
        {
            _initialized = false;
        }

        return _initialized;
    }

    public static void Destroy()
    {
        if (_initialized)
        {
            NDIlib_destroy();
            _initialized = false;
        }
    }

    public static IEnumerable<NdiSource> FindSources(TimeSpan timeout)
    {
        var settings = new NDIlib_find_create_t
        {
            show_local_sources = true,
            p_groups = null,
            p_extra_ips = null
        };

        var finder = NDIlib_find_create_v2(ref settings);
        if (finder == IntPtr.Zero)
        {
            yield break;
        }

        try
        {
            NDIlib_find_wait_for_sources(finder, (uint)timeout.TotalMilliseconds);
            uint count = 0;
            var sourcesPtr = NDIlib_find_get_current_sources(finder, ref count);
            var size = Marshal.SizeOf<NDIlib_source_t>();

            for (var i = 0; i < count; i++)
            {
                var source = Marshal.PtrToStructure<NDIlib_source_t>(sourcesPtr + i * size);
                if (source.p_ndi_name is null || source.p_url_address is null)
                {
                    continue;
                }

                yield return new NdiSource(source.p_ndi_name, source.p_url_address);
            }
        }
        finally
        {
            NDIlib_find_destroy(finder);
        }
    }

    public static NdiSendHandle? CreateSender(string ndiName)
    {
        var create = new NDIlib_send_create_t
        {
            p_ndi_name = ndiName,
            p_groups = null,
            p_clock_audio = null,
            p_clock_video = null
        };

        var handle = NDIlib_send_create(ref create);
        return handle == IntPtr.Zero ? null : new NdiSendHandle(handle);
    }

    public static NdiRecvHandle? CreateReceiver(NdiSource source)
    {
        var recvCreate = new NDIlib_recv_create_v3_t
        {
            source_to_connect_to = new NDIlib_source_t
            {
                p_ndi_name = source.Name,
                p_url_address = source.Url
            },
            color_format = NDIlib_recv_color_format_e.NDIlib_recv_color_format_fastest,
            bandwidth = NDIlib_recv_bandwidth_e.NDIlib_recv_bandwidth_metadata_only,
            allow_video_fields = false,
            p_ndi_recv_name = null
        };

        var handle = NDIlib_recv_create_v3(ref recvCreate);
        return handle == IntPtr.Zero ? null : new NdiRecvHandle(handle);
    }

    public static void DestroySender(NdiSendHandle handle) => NDIlib_send_destroy(handle.Handle);
    public static void DestroyReceiver(NdiRecvHandle handle) => NDIlib_recv_destroy(handle.Handle);

    public static bool SendMetadata(NdiSendHandle handle, string xml)
    {
        using var frame = NdiMetadataFrame.FromString(xml);
        NDIlib_send_send_metadata(handle.Handle, ref frame.Frame);
        return true;
    }

    public static bool SendMetadataFromReceiver(NdiRecvHandle handle, string xml)
    {
        using var frame = NdiMetadataFrame.FromString(xml);
        NDIlib_recv_send_metadata(handle.Handle, ref frame.Frame);
        return true;
    }

    public static string? CaptureReceiverMetadata(NdiRecvHandle handle, TimeSpan timeout)
    {
        var type = CaptureReceiverFrame(handle, timeout, out var xml);
        return type == NdiInteropFrameType.Metadata ? xml : null;
    }

    public static NdiInteropFrameType CaptureReceiverFrame(NdiRecvHandle handle, TimeSpan timeout, out string? xml)
    {
        xml = null;
        var metadata = new NDIlib_metadata_frame_t();
        var type = NDIlib_recv_capture_v2(handle.Handle, IntPtr.Zero, IntPtr.Zero, ref metadata, (uint)timeout.TotalMilliseconds);
        return MapFrameType(handle, ref metadata, type, out xml);
    }

    public static string? GetReceiverConnectedSourceName(NdiRecvHandle handle, uint timeoutMs = 0)
    {
        var namePtr = IntPtr.Zero;
        if (!NDIlib_recv_get_source_name(handle.Handle, ref namePtr, timeoutMs))
        {
            return null;
        }

        return namePtr == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(namePtr);
    }

    public static void ConnectReceiver(NdiRecvHandle handle, NdiSource source)
    {
        var ndiSource = new NDIlib_source_t
        {
            p_ndi_name = source.Name,
            p_url_address = source.Url
        };
        NDIlib_recv_connect(handle.Handle, ref ndiSource);
    }

    public static bool IsSourceAvailable(NdiSource source)
    {
        if (!Initialize())
        {
            return false;
        }

        return FindSources(TimeSpan.FromMilliseconds(800))
            .Any(s => string.Equals(s.Name, source.Name, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(s.Url, source.Url, StringComparison.OrdinalIgnoreCase));
    }

    private static NdiInteropFrameType MapFrameType(NdiRecvHandle handle, ref NDIlib_metadata_frame_t metadata, NDIlib_frame_type_e type, out string? xml)
    {
        xml = null;
        switch (type)
        {
            case NDIlib_frame_type_e.NDIlib_frame_type_metadata:
                try
                {
                    xml = PtrToStringUtf8(metadata.p_data, metadata.length);
                }
                finally
                {
                    NDIlib_recv_free_metadata(handle.Handle, ref metadata);
                }

                return NdiInteropFrameType.Metadata;
            case NDIlib_frame_type_e.NDIlib_frame_type_error:
                return NdiInteropFrameType.Error;
            case NDIlib_frame_type_e.NDIlib_frame_type_status_change:
                return NdiInteropFrameType.StatusChange;
            case NDIlib_frame_type_e.NDIlib_frame_type_connection:
                return NdiInteropFrameType.Connection;
            default:
                return NdiInteropFrameType.None;
        }
    }

    public static string? CaptureSenderMetadata(NdiSendHandle handle, TimeSpan timeout)
    {
        var metadata = new NDIlib_metadata_frame_t();
        var type = NDIlib_send_capture(handle.Handle, ref metadata, (uint)timeout.TotalMilliseconds);
        if (type != NDIlib_frame_type_e.NDIlib_frame_type_metadata)
        {
            return null;
        }

        try
        {
            return PtrToStringUtf8(metadata.p_data, metadata.length);
        }
        finally
        {
            NDIlib_send_free_metadata(handle.Handle, ref metadata);
        }
    }

    private static string PtrToStringUtf8(IntPtr ptr, int length)
    {
        if (ptr == IntPtr.Zero || length <= 0)
        {
            return string.Empty;
        }

        var buffer = new byte[length];
        Marshal.Copy(ptr, buffer, 0, length);

        // Some NDI frames include a trailing null; trim it to keep XML parsers happy.
        var effectiveLength = Array.IndexOf(buffer, (byte)0);
        if (effectiveLength < 0)
        {
            effectiveLength = length;
        }

        var text = Encoding.UTF8.GetString(buffer, 0, effectiveLength);
        return text.TrimEnd('\0');
    }

    #region Native structures

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct NDIlib_find_create_t
    {
        [MarshalAs(UnmanagedType.U1)]
        public bool show_local_sources;
        public string? p_groups;
        public string? p_extra_ips;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct NDIlib_source_t
    {
        public string? p_ndi_name;
        public string? p_url_address;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct NDIlib_send_create_t
    {
        public string? p_ndi_name;
        public string? p_groups;
        public string? p_clock_video;
        public string? p_clock_audio;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NDIlib_metadata_frame_t
    {
        public int length;
        public long timestamp;
        public IntPtr p_data;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct NDIlib_recv_create_v3_t
    {
        public NDIlib_source_t source_to_connect_to;
        public NDIlib_recv_color_format_e color_format;
        public NDIlib_recv_bandwidth_e bandwidth;
        [MarshalAs(UnmanagedType.U1)]
        public bool allow_video_fields;
        public string? p_ndi_recv_name;
    }

    internal enum NDIlib_frame_type_e
    {
        NDIlib_frame_type_none = 0,
        NDIlib_frame_type_video = 1,
        NDIlib_frame_type_audio = 2,
        NDIlib_frame_type_metadata = 3,
        NDIlib_frame_type_error = 4,
        NDIlib_frame_type_status_change = 100,
        NDIlib_frame_type_connection = 101
    }

    internal enum NDIlib_recv_color_format_e
    {
        NDIlib_recv_color_format_fastest = 0,
        NDIlib_recv_color_format_best = 1
    }

    internal enum NDIlib_recv_bandwidth_e
    {
        NDIlib_recv_bandwidth_metadata_only = -10,
        NDIlib_recv_bandwidth_audio_only = 10,
        NDIlib_recv_bandwidth_lowest = 0,
        NDIlib_recv_bandwidth_highest = 100
    }

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_initialize();

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_destroy();

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_find_create_v2(ref NDIlib_find_create_t p_create_settings);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_find_destroy(IntPtr p_instance);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_find_wait_for_sources(IntPtr p_instance, uint timeout_in_ms);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_find_get_current_sources(IntPtr p_instance, ref uint p_no_sources);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_send_create(ref NDIlib_send_create_t p_create_settings);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_send_destroy(IntPtr p_instance);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_send_send_metadata(IntPtr p_instance, ref NDIlib_metadata_frame_t p_metadata);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern NDIlib_frame_type_e NDIlib_send_capture(IntPtr p_instance, ref NDIlib_metadata_frame_t p_metadata, uint timeout_in_ms);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_send_free_metadata(IntPtr p_instance, ref NDIlib_metadata_frame_t p_metadata);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr NDIlib_recv_create_v3(ref NDIlib_recv_create_v3_t p_create_settings);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_recv_destroy(IntPtr p_instance);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern NDIlib_frame_type_e NDIlib_recv_capture_v2(IntPtr p_instance, IntPtr p_video_data, IntPtr p_audio_data, ref NDIlib_metadata_frame_t p_metadata, uint timeout_in_ms);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_recv_free_metadata(IntPtr p_instance, ref NDIlib_metadata_frame_t p_metadata);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_recv_send_metadata(IntPtr p_instance, ref NDIlib_metadata_frame_t p_metadata);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void NDIlib_recv_connect(IntPtr p_instance, ref NDIlib_source_t source);

    [DllImport(NativeLib, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_recv_get_source_name(IntPtr p_instance, ref IntPtr p_source_name, uint timeout_in_ms);

    #endregion
}

public readonly record struct NdiSource(string Name, string Url)
{
    public override string ToString() => Name;
}

internal readonly struct NdiSendHandle
{
    public NdiSendHandle(IntPtr handle) => Handle = handle;
    public IntPtr Handle { get; }
}

internal readonly struct NdiRecvHandle
{
    public NdiRecvHandle(IntPtr handle) => Handle = handle;
    public IntPtr Handle { get; }
}

internal sealed class NdiMetadataFrame : IDisposable
{
    public NdiInterop.NDIlib_metadata_frame_t Frame;

    private NdiMetadataFrame()
    {
    }

    public static NdiMetadataFrame FromString(string xml)
    {
        var bytes = Encoding.UTF8.GetBytes(xml + "\0");
        var buffer = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, buffer, bytes.Length);

        return new NdiMetadataFrame
        {
            Frame = new NdiInterop.NDIlib_metadata_frame_t
            {
                p_data = buffer,
                length = bytes.Length - 1, // exclude null terminator
                timestamp = 0
            }
        };
    }

    public void Dispose()
    {
        if (Frame.p_data != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(Frame.p_data);
            Frame.p_data = IntPtr.Zero;
        }
    }
}
