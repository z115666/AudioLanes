using System.Runtime.InteropServices;
using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Validation;
using AudioLanes.Windows.Interop;

namespace AudioLanes.Windows;

/// <summary>Lists active render endpoints through IMMDeviceEnumerator.</summary>
public sealed class WindowsAudioDeviceService : IAudioDeviceService
{
    public IReadOnlyList<AudioDevice> GetOutputDevices()
    {
        var enumerator = ComHelpers.CreateEnumerator();
        try
        {
            var defaultId = GetDefaultId(enumerator);
            return Enumerate(enumerator)
                .Select(d => d with { IsDefault = string.Equals(d.Id, defaultId, StringComparison.OrdinalIgnoreCase) })
                .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }
        finally
        {
            ComHelpers.Release(enumerator);
        }
    }

    internal static List<AudioDevice> Enumerate(IMMDeviceEnumerator enumerator)
    {
        var result = new List<AudioDevice>();
        Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(EDataFlow.Render, CoreAudioConstants.DeviceStateActive, out var collection));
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

    private static string? GetDefaultId(IMMDeviceEnumerator enumerator)
    {
        if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var device) < 0)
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
