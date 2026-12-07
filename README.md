# Bass Relay

**Movies and music — feel the bass through your cockpit.**

Bass Relay brings movies and music to the bass shakers in your cockpit. It sends low frequencies from Windows audio to your shaker sound cards, so you can feel the bass through your seat. Choose a sound card, set the strength, and adjust the frequency range to suit your setup.

**Switch from movies or music to racing without manually pausing Bass Relay.** When SimHub reports that a game is running, Bass Relay automatically pauses all its shaker outputs and leaves the effects to SimHub. It stays paused between effects, including quiet stretches of road. When that status ends, bass output resumes unless you have paused manually. Automatic pause is enabled by default and can be turned off.

## Choose how to use it

| | Standalone app | SimHub plugin |
| --- | --- | --- |
| Controls | A small window and tray menu | A page inside SimHub |
| Movies and music | Works with or without SimHub | SimHub must stay open |
| Automatic game pause | Uses SimHub's local web server | Reads the game status directly from SimHub |
| Download | [Windows app 1.5.0](https://github.com/Lord-of-the-Bots/BassRelay/releases/tag/v1.5.0) | [SimHub plugin 0.4.0](https://github.com/Lord-of-the-Bots/BassRelay/releases/tag/simhub-v0.4.0) |

Both editions send bass from the current Windows output to your shaker sound cards. Choose the plugin if you prefer to keep everything in SimHub, or the standalone app if you want movies and music without running SimHub.

## Inside SimHub

The plugin has native SimHub controls for each sound card, vibration strength, frequency range, manual pause and automatic game pause. Devices refresh automatically. The interface follows SimHub's theme and language, with English, German, French, Italian, Korean, Russian and Simplified Chinese included. No separate Bass Relay process or SimHub web server is needed.

![Bass Relay inside SimHub](docs/simhub-en.png)

1. Download **BassRelay-SimHub-0.4.0.zip** from the [plugin release](https://github.com/Lord-of-the-Bots/BassRelay/releases/tag/simhub-v0.4.0).
2. Close SimHub and copy **BassRelay.SimHub.dll** and **BassRelay.Audio.dll** beside **SimHubWPF.exe** in your SimHub folder.
3. Start SimHub, enable **Bass Relay** in **Additional plugins**, and select your shaker sound cards on its page.

**The enabled plugin takes priority over the standalone app.** It closes a running standalone Bass Relay through its normal exit command and prevents it from starting again while the plugin is enabled, including during manual and automatic pauses. Disable the plugin or close SimHub to use the standalone app again. This works with standalone 1.4.1 without updating it. The standalone app's settings and Windows startup preference are preserved; its settings are separate from the plugin's.

The plugin runs inside the Windows .NET Framework version of SimHub. See the [plugin guide](BassRelay.SimHub/README.md) for installation, compatibility and updates.

## Standalone app

![Bass Relay interface](docs/interface-en.png)

1. Download and run **BassRelay-Setup-1.5.0.exe** from the [standalone release](https://github.com/Lord-of-the-Bots/BassRelay/releases/tag/v1.5.0). No administrator rights or separate .NET installation needed.
2. Choose the sound card connected to your shaker amplifier.
3. Adjust vibration strength. The default frequency range is **40–90 Hz**.

Use **+ Add shaker** for more sound cards, each with its own strength and frequency range. Closing the window keeps the app in the tray. Startup with Windows and closing to the tray can both be disabled in Settings.

Prefer no installer? Download the portable ZIP, extract it to a permanent writable folder, and run **BassRelay.exe**. Keep the included third-party notices with your copy. Settings are saved in `Data` beside the executable.

## Made for a cockpit that does more than racing

### Custom channel mapping in app 1.5.0 and plugin 0.4.0

Keep a sound card in 5.1 or 7.1 and send bass only to selected outputs. Enable **Custom channels** beside the frequency controls, choose **Open mapper**, and select channels with the checkboxes. Each selected channel has its own 0–200 Hz frequency range; vibration strength stays common to the sound card. Unchecked channels receive no audio from Bass Relay.

Existing settings keep custom mapping off and continue to send bass to all channels with the original frequency range. Turning mapping off restores that behavior without deleting the saved channel settings. Multichannel output now uses the device's channel layout when opening the Windows audio stream.

![Choose output channels and a frequency range for each](docs/channel-mapper-en.png)

### Features

- Bass from the current Windows default audio output, including ordinary stereo films. No separate LFE track required.
- Automatically follows changes to the Windows default output.
- Separate strength and low/high frequency limits for each shaker sound card.
- Manual **Pause / Resume**; the button shows the action currently available.
- SimHub auto-pause enabled by default, with an option to turn it off.
- Windows 10/11. The standalone app is x64 and works without SimHub for films and music.

Frequency limits are **0–200 Hz**; the lower limit must be below the upper limit. A lower limit of 0 disables the high-pass filter. **20–80 Hz** is a useful starting range to experiment with; the right setting depends on your shaker and mounting.

Vibration strength depends on the audio level captured from the main Windows output. Adjust the volume in your player or game first, then set the shaker strength. The main Windows device volume slider may not change the level captured by Bass Relay.

The standalone interface is available in English, Russian, Brazilian Portuguese and Spanish; it uses the Windows interface language initially. The plugin follows SimHub's language instead.

## How the SimHub handover works

Bass Relay reads SimHub's local `GameRunning` status. It pauses **all its shaker outputs** while that status is true, including quiet stretches between game effects. It resumes when the status becomes false, unless you have paused manually.

The **plugin** reads the status directly from SimHub. The **standalone app** needs SimHub's local web server enabled, normally on port **8888**; no plugin is required. If you use another port with the standalone app, close it and update `SimHubPort` in `Data/settings.json`.

For some games, the status becomes active only when entering the track and ends in menus. Starting SimHub alone does not trigger the pause. Other applications and a game's built-in LFE output do not trigger it independently of SimHub.

For the standalone app, if SimHub is unavailable at startup, normal audio continues. If the connection drops during auto-pause, it holds the last active status for about five seconds before resuming. The plugin waits for SimHub's game status if it is unavailable and automatic pause is enabled. Use manual Pause when you need Bass Relay to stay silent until you resume it.

## Local control API (standalone 1.6+)

The standalone app exposes a **localhost-only** HTTP API so tools such as Stream Deck bridges can pause, resume, and change vibration strength **without restarting** Bass Relay. It binds to `127.0.0.1` only (default port **18989**) and rejects non-loopback clients.

Configure it in **Settings → Local API & strength…**, or in `Data/settings.json`:

| Setting | Default | Notes |
| --- | --- | --- |
| `ControlApiEnabled` | `true` | Turn the API on or off |
| `ControlApiPort` | `18989` | Loopback port |
| `MaxGainPercent` | `100` | Slider ceiling (`100`–`400`). New shakers still start at **100%** (`Gain` `1.0`) |

| Method | Path | Body | Effect |
| --- | --- | --- | --- |
| `GET` | `/v1/status` | — | Running state, pause flag, average gain, percent, max gain |
| `POST` | `/v1/pause` | — | Manual pause |
| `POST` | `/v1/resume` | — | Manual resume |
| `POST` | `/v1/toggle` | — | Toggle manual pause |
| `POST` | `/v1/gain` | `{"gain":0.0-max}` | Set strength on every shaker (`1.0` = 100%) |
| `POST` | `/v1/gain/adjust` | `{"delta":+/-0.1}` | Nudge average strength |

Example:

```powershell
Invoke-RestMethod http://127.0.0.1:18989/v1/status
Invoke-RestMethod http://127.0.0.1:18989/v1/gain -Method Post -ContentType 'application/json' -Body '{"gain":0.45}'
```

Gain matches the on-screen strength slider. Changes apply live through the same path as the UI and are written to settings.

## Build

Requires Windows and the **.NET 10 SDK**.

```powershell
.\BassRelay\build.ps1
```

Creates a self-contained executable in `output/BassRelay`.

```powershell
.\BassRelay\build-installer.ps1 -CompilerPath "C:\Path\To\Inno Setup 6\ISCC.exe"
```

The installer uses Inno Setup 6. To build the plugin, also provide your SimHub installation folder:

```powershell
.\BassRelay.SimHub\build-plugin.ps1 -SimHubDirectory 'C:\Program Files (x86)\SimHub'
```

This produces the plugin ZIP in `output`. SimHub's assemblies are used for compilation and are not redistributed. Audio is implemented with NAudio 2.2.1 and WASAPI loopback. Dependency notices are in [THIRD-PARTY-NOTICES.txt](BassRelay/THIRD-PARTY-NOTICES.txt) and [Licenses](BassRelay/Licenses).

## Feedback

If something isn't working, [open an issue](https://github.com/Lord-of-the-Bots/BassRelay/issues). Include your sound cards, Windows version, and a description of what happens.

## Support Bass Relay

If Bass Relay adds something to your setup, you can support its development with a crypto donation:

BTC (Bitcoin):
1NbtPNkofnKZRjLpULRjhKuAtbh12DovC9

USDT, TRX (TRC20):
TUgM6hPokF1vPUW8CRp77CgvF3YroabwFP

TON:
UQBLdOWJeVeVg4b0-HkQGNVV8HG6-xWS7moZOUfNBz2-Jf3u

ETH (ERC20):
0x14bba7b8b76ea4743a202bdee2144e4d558ddf93

LTC (Litecoin):
LRRS5YBeqfkYpw2jC2bDAWgpcgm7Wpu6pM
