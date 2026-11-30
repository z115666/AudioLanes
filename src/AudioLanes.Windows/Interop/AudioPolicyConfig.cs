using System.Runtime.InteropServices;

namespace AudioLanes.Windows.Interop;

/// <summary>
/// Wrapper over the <b>undocumented</b> <c>Windows.Media.Internal.AudioPolicyConfig</c> activation
/// factory, the API behind Settings › Sound › "App volume and device preferences".
/// It is called through raw vtable slots instead of runtime COM interop so a layout mismatch
/// is contained here. See docs/adr/0002-undocumented-audio-policy-api.md.
/// </summary>
internal sealed unsafe class AudioPolicyConfig : IDisposable
{
    private const string ClassName = "Windows.Media.Internal.AudioPolicyConfig";

    // Windows 10 21H2+ / Windows 11 and Windows 10 1803..21H1 interface ids.
    private static readonly Guid IidModern = new("ab3d4648-e242-459f-b02f-541c70306324");
    private static readonly Guid IidLegacy = new("2a59116d-6c4f-45e0-a74f-707e3fef9258");

    // IUnknown (3) + IInspectable (3) + 19 members we never call.
    private const int SlotSetPersistedDefaultAudioEndpoint = 25;
    private const int SlotGetPersistedDefaultAudioEndpoint = 26;

    private const string MmDevApiPrefix = @"\\?\SWD#MMDEVAPI#";
    private const string RenderInterfaceSuffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
    private const string CaptureInterfaceSuffix = "#{2eef81be-33fa-4800-9670-1cd474972c3f}";

    private const int CoENotInitialized = unchecked((int)0x800401F0);
    private const int RoInitMultithreaded = 1;

    private IntPtr _factory;

    private AudioPolicyConfig(IntPtr factory) => _factory = factory;

    /// <summary>Activation results of the last <see cref="TryCreate"/>, for the diagnostics log.</summary>
    public static string LastDiagnostics { get; private set; } = string.Empty;

    /// <summary>
    /// Returns null when the API is unavailable on this Windows build. Availability is decided by
    /// activating the factory: a failed read for a process with no saved preference is normal and
    /// must not disable the feature (that was the 0.1.2 bug).
    /// </summary>
    public static AudioPolicyConfig? TryCreate()
    {
        var log = new System.Text.StringBuilder();
        foreach (var (name, iid) in new[] { ("modern", IidModern), ("legacy", IidLegacy) })
        {
            var factory = Activate(iid, out var hr);
            log.Append(System.Globalization.CultureInfo.InvariantCulture, $"{name}=0x{hr:X8} ");
            if (factory == IntPtr.Zero)
            {
                continue;
            }

            var config = new AudioPolicyConfig(factory);
            var probe = config.TryGet((uint)Environment.ProcessId, EDataFlow.Render, ERole.Multimedia, out _, out var probeHr);
            log.Append(System.Globalization.CultureInfo.InvariantCulture, $"probe=0x{probeHr:X8} ok={probe}");
            LastDiagnostics = log.ToString();
            return config;
        }

        LastDiagnostics = log.ToString();
        return null;
    }

    public void SetPreferred(uint processId, string? deviceId, EDataFlow flow = EDataFlow.Render)
    {
        ObjectDisposedException.ThrowIf(_factory == IntPtr.Zero, this);
        var hstring = IntPtr.Zero;
        try
        {
            if (deviceId is not null)
            {
                var full = MmDevApiPrefix + deviceId + (flow == EDataFlow.Capture ? CaptureInterfaceSuffix : RenderInterfaceSuffix);
                Marshal.ThrowExceptionForHR(NativeMethods.WindowsCreateString(full, (uint)full.Length, out hstring));
            }

            var vtable = *(IntPtr**)_factory;
            var set = (delegate* unmanaged[Stdcall]<IntPtr, uint, int, int, IntPtr, int>)vtable[SlotSetPersistedDefaultAudioEndpoint];

            // Windows routes "console" and "multimedia" independently; set both like the Settings app does.
            Marshal.ThrowExceptionForHR(set(_factory, processId, (int)flow, (int)ERole.Multimedia, hstring));
            Marshal.ThrowExceptionForHR(set(_factory, processId, (int)flow, (int)ERole.Console, hstring));
            if (flow == EDataFlow.Capture)
            {
                // Voice apps (Discord, Teams) open the microphone with the communications role.
                Marshal.ThrowExceptionForHR(set(_factory, processId, (int)flow, (int)ERole.Communications, hstring));
            }
        }
        finally
        {
            if (hstring != IntPtr.Zero)
            {
                _ = NativeMethods.WindowsDeleteString(hstring);
            }
        }
    }

    public string? GetPreferred(uint processId, EDataFlow flow = EDataFlow.Render) =>
        TryGet(processId, flow, ERole.Multimedia, out var id, out _) ? id : null;

    public void Dispose()
    {
        if (_factory != IntPtr.Zero)
        {
            Marshal.Release(_factory);
            _factory = IntPtr.Zero;
        }
    }

    private bool TryGet(uint processId, EDataFlow flow, ERole role, out string? deviceId, out int hresult)
    {
        deviceId = null;
        ObjectDisposedException.ThrowIf(_factory == IntPtr.Zero, this);

        var vtable = *(IntPtr**)_factory;
        var get = (delegate* unmanaged[Stdcall]<IntPtr, uint, int, int, IntPtr*, int>)vtable[SlotGetPersistedDefaultAudioEndpoint];
        IntPtr hstring = IntPtr.Zero;
        var hr = get(_factory, processId, (int)flow, (int)role, &hstring);
        hresult = hr;
        if (hr < 0)
        {
            return false;
        }

        try
        {
            if (hstring == IntPtr.Zero)
            {
                return true; // follows the system default
            }

            var buffer = NativeMethods.WindowsGetStringRawBuffer(hstring, out var length);
            var raw = length == 0 ? string.Empty : new string((char*)buffer, 0, checked((int)length));
            deviceId = StripInterfacePath(raw);
            return true;
        }
        finally
        {
            if (hstring != IntPtr.Zero)
            {
                _ = NativeMethods.WindowsDeleteString(hstring);
            }
        }
    }

    /// <summary>Converts <c>\\?\SWD#MMDEVAPI#{id}#{iface}</c> back to the MMDevice id.</summary>
    internal static string? StripInterfacePath(string raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        var id = raw;
        if (id.StartsWith(MmDevApiPrefix, StringComparison.OrdinalIgnoreCase))
        {
            id = id[MmDevApiPrefix.Length..];
        }

        var hash = id.IndexOf('#', StringComparison.Ordinal);
        if (hash >= 0)
        {
            id = id[..hash];
        }

        return id.Length == 0 ? null : id;
    }

    private static IntPtr Activate(Guid iid, out int hr)
    {
        hr = 0;
        var className = IntPtr.Zero;
        try
        {
            hr = NativeMethods.WindowsCreateString(ClassName, (uint)ClassName.Length, out className);
            if (hr < 0)
            {
                return IntPtr.Zero;
            }

            hr = NativeMethods.RoGetActivationFactory(className, iid, out var factory);
            if (hr == CoENotInitialized)
            {
                _ = NativeMethods.RoInitialize(RoInitMultithreaded);
                hr = NativeMethods.RoGetActivationFactory(className, iid, out factory);
            }

            return hr < 0 ? IntPtr.Zero : factory;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            hr = ex.HResult;
            return IntPtr.Zero;
        }
        finally
        {
            if (className != IntPtr.Zero)
            {
                _ = NativeMethods.WindowsDeleteString(className);
            }
        }
    }
}
