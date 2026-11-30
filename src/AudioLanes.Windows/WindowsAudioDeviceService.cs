using System.Runtime.InteropServices;
using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Validation;
using AudioLanes.Windows.Interop;

namespace AudioLanes.Windows;

/// <summary>Lists active render endpoints through IMMDeviceEnumerator.</summary>
public sealed class WindowsAudioDeviceService : IAudioDeviceService
{
    public IReadOnlyList<AudioDevice> GetOutputDevices() => GetDevices(EDataFlow.Render);

    public IReadOnlyList<AudioDevice> GetInputDevices() => GetDevices(EDataFlow.Capture);

    private static AudioDevice[] GetDevices(EDataFlow flow)
    {
        var enumerator = ComHelpers.CreateEnumerator();
        try
        {
            var defaultId = GetDefaultId(enumerator, flow);
            var kind = flow == EDataFlow.Capture ? AudioFlow.Input : AudioFlow.Output;
            return Enumerate(enumerator, flow)
                .Select(d => d with { IsDefault = string.Equals(d.Id, defaultId, StringComparison.OrdinalIgnoreCase), Flow = kind })
                .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }
        finally
        {
            ComHelpers.Release(enumerator);
        }
    }

    internal static List<AudioDevice> Enumerate(IMMDeviceEnumerator enumerator, EDataFlow flow)
    {
        var result = new List<AudioDevice>();
        Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(flow, CoreAudioConstants.DeviceStateActive, out var collection));
        try
        {
            Marshal.ThrowExceptionForHR(collection.GetCount(out var count));
            for (uint i = 0; i < count; i++)
            {
                if (collection.Item(i, out var device) < 0)
                {
                    continue;
                }

                try
                {
                    if (device.GetId(out var id) < 0 || !InputValidator.IsValidDeviceId(id))
                    {
                        continue;
                    }

                    result.Add(new AudioDevice(id, ReadFriendlyName(device) ?? id, false));
                }
                finally
                {
                    ComHelpers.Release(device);
                }
            }
        }
        finally
        {
            ComHelpers.Release(collection);
        }

        return result;
    }

    private static string? GetDefaultId(IMMDeviceEnumerator enumerator, EDataFlow flow)
    {
        if (enumerator.GetDefaultAudioEndpoint(flow, flow == EDataFlow.Capture ? ERole.Communications : ERole.Multimedia, out var device) < 0)
        {
            return null; // no output device at all
        }

        try
        {
            return device.GetId(out var id) < 0 ? null : id;
        }
        finally
        {
            ComHelpers.Release(device);
        }
    }

    private static string? ReadFriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0 /* STGM_READ */, out var store) < 0)
        {
            return null;
        }

        try
        {
            var key = CoreAudioConstants.DeviceFriendlyName;
            if (store.GetValue(in key, out var value) < 0)
            {
                return null;
            }

            try
            {
                if (value.VarType != CoreAudioConstants.VtLpwstr || value.Pointer == IntPtr.Zero)
                {
                    return null;
                }

                var name = Marshal.PtrToStringUni(value.Pointer);
                return TextSanitizer.Clean(name);
            }
            finally
            {
                _ = NativeMethods.PropVariantClear(ref value);
            }
        }
        finally
        {
            ComHelpers.Release(store);
        }
    }
}
