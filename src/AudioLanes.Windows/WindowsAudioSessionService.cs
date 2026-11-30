using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Validation;
using AudioLanes.Windows.Interop;

namespace AudioLanes.Windows;

/// <summary>
/// Reads and controls audio sessions on every active output endpoint.
/// Stateless with respect to COM: every call creates and releases its own objects, so it is
/// safe to call from any MTA thread pool thread.
/// </summary>
public sealed class WindowsAudioSessionService : IAudioSessionService
{
    private static readonly Guid EventContext = new("6B2C4C8E-7D4A-4C1F-9C3B-3A1D4E5F6A7B");
    private readonly ConcurrentDictionary<int, ProcessIdentity> _identities = new();

    public IReadOnlyList<AudioSessionInfo> GetSessions()
    {
        var sessions = new List<AudioSessionInfo>();
        ForEachSession((endpointId, flow, session, pid) =>
        {
            var identity = Identify(pid);
            if (identity is null)
            {
                return;
            }

            session.GetState(out var state);
            float volume = 1f;
            var muted = false;
            if (session is ISimpleAudioVolume simple)
            {
                _ = simple.GetMasterVolume(out volume);
                _ = simple.GetMute(out muted);
            }

            sessions.Add(new AudioSessionInfo(
                pid,
                identity.AppKey,
                identity.DisplayName,
                endpointId,
                InputValidator.ClampVolume(volume),
                muted,
                state == CoreAudioConstants.AudioSessionStateActive,
                flow == EDataFlow.Capture ? AudioFlow.Input : AudioFlow.Output));
        });

        // Forget identities of processes that no longer have sessions (handles pid reuse).
        var live = sessions.Select(s => s.ProcessId).ToHashSet();
        foreach (var pid in _identities.Keys.Where(p => !live.Contains(p)))
        {
            _identities.TryRemove(pid, out _);
        }

        return sessions;
    }

    public void SetVolume(IReadOnlyCollection<int> processIds, float volume)
    {
        ArgumentNullException.ThrowIfNull(processIds);
        var level = InputValidator.ClampVolume(volume);
        var context = EventContext;
        ForEachSession((_, flow, session, pid) =>
        {
            if (flow == EDataFlow.Render && processIds.Contains(pid) && session is ISimpleAudioVolume simple)
            {
                Marshal.ThrowExceptionForHR(simple.SetMasterVolume(level, ref context));
            }
        });
    }

    public void SetMute(IReadOnlyCollection<int> processIds, bool muted)
    {
        ArgumentNullException.ThrowIfNull(processIds);
        var context = EventContext;
        ForEachSession((_, flow, session, pid) =>
        {
            if (flow == EDataFlow.Render && processIds.Contains(pid) && session is ISimpleAudioVolume simple)
            {
                Marshal.ThrowExceptionForHR(simple.SetMute(muted, ref context));
            }
        });
    }

    public IReadOnlyDictionary<int, float> GetPeaks()
    {
        var peaks = new Dictionary<int, float>();
        ForEachSession((_, flow, session, pid) =>
        {
            if (flow == EDataFlow.Render && session is IAudioMeterInformation meter && meter.GetPeakValue(out var peak) >= 0)
            {
                peaks[pid] = Math.Max(peaks.GetValueOrDefault(pid), InputValidator.ClampVolume(peak));
            }
        }, flows: [EDataFlow.Render]);
        return peaks;
    }

    private static void ForEachSession(Action<string, EDataFlow, IAudioSessionControl2, int> visit, EDataFlow[]? flows = null)
    {
        foreach (var flow in flows ?? [EDataFlow.Render, EDataFlow.Capture])
        {
            ForEachSession(flow, (endpoint, session, pid) => visit(endpoint, flow, session, pid));
        }
    }

    private static void ForEachSession(EDataFlow flow, Action<string, IAudioSessionControl2, int> visit)
    {
        var enumerator = ComHelpers.CreateEnumerator();
        try
        {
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
                        if (device.GetId(out var endpointId) < 0 || !InputValidator.IsValidDeviceId(endpointId))
                        {
                            continue;
                        }

                        VisitDevice(device, endpointId, visit);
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
        }
        finally
        {
            ComHelpers.Release(enumerator);
        }
    }

    private static void VisitDevice(IMMDevice device, string endpointId, Action<string, IAudioSessionControl2, int> visit)
    {
        var iid = CoreAudioConstants.IidAudioSessionManager2;
        if (device.Activate(ref iid, CoreAudioConstants.ClsctxAll, IntPtr.Zero, out var managerObject) < 0)
        {
            return;
        }

        var manager = (IAudioSessionManager2)managerObject;
        try
        {
            if (manager.GetSessionEnumerator(out var sessions) < 0)
            {
                return;
            }

            try
            {
                if (sessions.GetCount(out var count) < 0)
                {
                    return;
                }

                for (var i = 0; i < count; i++)
                {
                    if (sessions.GetSession(i, out var session) < 0)
                    {
                        continue;
                    }

                    try
                    {
                        if (session.IsSystemSoundsSession() == 0
                            || session.GetState(out var state) < 0
                            || state == CoreAudioConstants.AudioSessionStateExpired
                            || session.GetProcessId(out var pid) < 0
                            || pid == 0
                            || pid > int.MaxValue)
                        {
                            continue;
                        }

                        visit(endpointId, session, (int)pid);
                    }
                    finally
                    {
                        ComHelpers.Release(session);
                    }
                }
            }
            finally
            {
                ComHelpers.Release(sessions);
            }
        }
        finally
        {
            ComHelpers.Release(manager);
        }
    }

    private ProcessIdentity? Identify(int pid)
    {
        if (_identities.TryGetValue(pid, out var cached))
        {
            return cached;
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            var appKey = InputValidator.NormalizeAppKey(process.ProcessName);
            if (!InputValidator.IsValidAppKey(appKey))
            {
                return null;
            }

            var display = TryGetDescription(process) ?? TextSanitizer.Clean(process.ProcessName) ?? appKey;
            var identity = new ProcessIdentity(appKey, display);
            _identities[pid] = identity;
            return identity;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null; // process exited between enumeration and lookup
        }
    }

    private static string? TryGetDescription(Process process)
    {
        try
        {
            var path = process.MainModule?.FileName;
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            return TextSanitizer.Clean(FileVersionInfo.GetVersionInfo(path).FileDescription);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException or FileNotFoundException)
        {
            return null; // protected/elevated process: fall back to the executable name
        }
    }

    private sealed record ProcessIdentity(string AppKey, string DisplayName);
}
