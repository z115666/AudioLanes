<p align="center"><img src="docs/logo.png" width="112" alt="AudioLanes logo"></p>

<h1 align="center">AudioLanes</h1>
<p align="center">Pick the audio output of every Windows app — browser on headphones, music app on speakers, at the same time.</p>
<p align="center"><a href="README.es.md">Español</a></p>

---

## Features
- **One output per app**: headphones, speakers, HDMI… each app plays where you choose, simultaneously.
- **Remember**: pin an app to a device and AudioLanes re-applies it every time the app plays again.
- **Per-app microphone** too: Discord on the headset mic, OBS on another one.
- **Profiles** (Gaming, Work…) applied with one click or Ctrl+Alt+1…9.
- **Lives in the notification area** and can **start with Windows**; rules are re-applied when an app restarts or a device is plugged back in.
- **Live level meters** and **per-app volume and mute**.
- **One-click updates**: signed, verified, installed and restarted automatically — and rolled back on its own if a new version fails to start.
- **Minimal, responsive WinUI 3 UI**: Mica, light/dark/high-contrast, keyboard and Narrator friendly, Spanish/English.
- **Safe by design**: no admin rights, no telemetry, network only for signed updates, validated settings with automatic backup.

## Requirements
Windows 10 1803 or later / Windows 11 (x64).

## Install
**Microsoft Store** (recommended, coming soon): signed by Microsoft and updated automatically.

**Installer:** Download **`AudioLanes-Setup-vX.Y.Z.exe`** from [Releases](https://github.com/z115666/AudioLanes-releases/releases/latest), double-click it and accept the Windows permission prompt (UAC). It installs to *Program Files*, adds AudioLanes to the Start menu and can be removed from *Settings › Apps*. Windows SmartScreen may warn because the installer is not code-signed: *More info › Run anyway*.

## Usage
1. Run `AudioLanes.exe`.
2. Start playing audio in your apps — they show up in the list.
3. Choose an output in each app's selector. Click the pin to remember it.
4. When a new version is out, a banner offers **Update and restart**.

## Build
- Visual Studio 2022 (17.8+) with **.NET desktop development** and **WinUI application development** workloads, or
- .NET 8 SDK on Windows:
  ```powershell
  dotnet test tests/AudioLanes.Core.Tests
  dotnet publish src/AudioLanes.App -c Release -r win-x64 -p:Platform=x64 -o publish
  ```

## Project layout
| Project | Purpose |
|---------|---------|
| `AudioLanes.Core` | Domain, routing engine, rules persistence, validation (cross-platform) |
| `AudioLanes.Presentation` | View models, UI-agnostic and unit tested |
| `AudioLanes.Windows` | Windows Core Audio + per-app routing interop |
| `AudioLanes.Updater` | Installer with automatic rollback (NativeAOT) |
| `AudioLanes.App` | WinUI 3 desktop app |
| `tests/AudioLanes.Core.Tests` | xUnit tests |

Engineering docs (Spanish): [requirements](docs/REQUIREMENTS.md) · [architecture](docs/ARCHITECTURE.md) · [threat model](docs/THREAT_MODEL.md) · [SDLC](docs/SDLC.md) · [testing](docs/TESTING.md).

## How it works
AudioLanes uses the same Windows mechanism as *Settings › Sound › App volume and device preferences* (see [ADR-0002](docs/adr/0002-undocumented-audio-policy-api.md)). Some apps only switch output after their next playback or a restart.

## License
[MIT](LICENSE) © 2026 Alberto.
