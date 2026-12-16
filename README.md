# Retracement 1.4.2

Retracement keeps recent video in a local rolling buffer for players who want to save the previous few seconds without managing a full session recording.

## Run

Open **Run.cmd**, or open **dist/1.4.2/Retracement/Retracement.exe** directly. Keep the files next to it in place. The archive contains the .NET runtime. Microsoft Edge WebView2 Runtime and Windows media components must be available. The target is Windows x64, build 19041 or newer. Capturing selected audio processes needs build 20348 or newer. The test machine runs Windows 11 build 26100.

The installer **dist/1.4.2/InstantReplaySetup.exe** installs Retracement for the current user. Exit any installed copy from the tray first.

## Daily Use

1. Choose **Display** or **Game Window** in the top bar. A fresh profile uses Display. A previously chosen source is retained. Display includes the entire monitor. Game Window waits for a matching foreground window. Add executable and optional title rules in **Settings → Games**.
2. Open **Settings → Audio** to choose system, game or selected application audio. The microphone is off by default. Check your migrated profile before recording.
3. Choose quality and duration on **Replay**. Save the draft with the disk button next to the source selector or Ctrl+S. This restarts an active replay buffer and discards its unsaved footage. Save any wanted clip first. Turning capture on also commits a valid draft. The undo button restores the last saved values. Theme, notification, close-to-tray and log preferences save automatically without interrupting capture. The default is 60 seconds at 60 FPS with balanced quality and automatic encoding. The 1 GiB video memory budget and keyframe boundaries can shorten the saved duration.
4. Switch on **Instant Replay** to start capture. Save a clip using **Save Clip → Save**, the tray menu, or Ctrl+Shift+F8 by default. Change the shortcut in **Settings → Application**. Closing to tray keeps an enabled capture running. Stop from the switch or tray menu. Stopping loses unsaved buffered footage. Starting the app never enables capture automatically.
5. Open **Library → All Clips** or **Favorites**. Select a clip to play or edit. Click the filmstrip to pause on a frame. Drag either end of the filmstrip or enter seconds, then choose the crop and **Save** to export a new file. F or a double click toggles full screen. Esc leaves full screen. Space or K plays and pauses, M mutes. The arrows seek, with Shift for smaller steps. During editing, arrow keys on the crop move it and Shift resizes it.
6. Use **Ctrl+K** or the magnifier to find settings and clips. Search by full game name or short label, or try *fps*, *GPU*, *shortcut*, *theme* or *mic*. Arrow keys and Enter select a result. Tab and Alt navigation are disabled inside the studio. Windows dialogs keep their normal behavior.
7. **Storage** selects a local folder and free space reserve. The default is Retracement Clips in Windows Videos. Changing the selection leaves existing files in place. The application never automatically purges your clips.

## Data And Updates

The per-user profile is under %LOCALAPPDATA%\\Retracement. On first launch the app copies previous Loopmark settings and favorites when available. It keeps existing clip paths, ignores removed fields and leaves the previous profile intact. The optional sign-in entry is separate. Portable builds keep this same profile between versions. The app has no registration, telemetry pipeline or media upload.

Use **Settings → Application → Check Update** to request the latest public stable release from GitHub. **Update** appears only for a newer verified release manifest. Confirm the download, then exit from the tray and run the verified setup selected in Explorer. A portable user can instead extract the new ZIP to a fresh folder. No background network check runs.

For a new release, configure ReleasePackage.Repository in src/Updates.cs before building if the destination differs from vpskvd/fbuzgcmodkjz. Update Version in src/Retracement.csproj, build, test and publish a stable vMAJOR.MINOR.PATCH tag with the exact asset name InstantReplaySetup.exe. The updater requires GitHub's SHA-256 asset digest, a matching release URL and size. See [release metadata](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) and [release assets](https://docs.github.com/en/rest/releases/assets). The digest checks file integrity. This build has no publisher signature. Keep the Inno AppId stable for subsequent updates.

## Development

Use a Windows x64 shell in the project directory. Install Visual Studio Build Tools with the C++ x64 toolchain and Windows SDK, Rust stable x86_64-pc-windows-msvc, .NET SDK 10 and optionally Inno Setup 6. Tested with MSVC 14.44.35207, SDK 26100, Rust 1.100.1, .NET SDK 10.0.405, WebView2 SDK 1.0.4258.31. If the .NET SDK is absent, dot-source the checked SDK helper before the other commands. It stages the SDK in build/ and does not change the global PATH.

```powershell
. .\tools\sdk.ps1
.\tools\build.ps1 -Installer
.\tools\check.ps1 -WithSession -Fixture
```

Omit -Installer for ZIPs only. Run without -Fixture to require the actual foreground match. Keep the QA source window active for this test. Only use the QA flags in a test build. The suite uses a generated window and a very quiet generated sound, never the active desktop or microphone. Tests generate media, WebView profiles and screenshots under build/. Each subsequent publish uses a new output directory and updates Run.cmd. Use **.\tools\source.ps1** to package the studio source after publishing. For a CLI-only native test run use **cargo test --release --locked --manifest-path engine/Cargo.toml**. Run `node tests/games.cjs` to validate short labels against the entire local catalog. Node.js can also regenerate the UI glyph subset.

## Source And Evidence

- **engine/** contains Rust capture, mixing, encoding and muxing code. **src/** contains the WinForms host, WebView2 bridge, recorder, storage, editor, game rules, manual updater and local UI.
- **design/** contains shared components, tokens, input, notifications and SYSTEM.md. **tools/icon.ps1** packages the centered ☬ emblem for the header, desktop application and tray.
- **docs/REPORT-1.4.md** records verification, performance and limitations. **docs/REFERENCE.md**, **docs/SETTINGS.md** and **docs/PARITY.md** contain the source study and crosswalk. **docs/screens/v1.4.2** contains only test media screenshots. The historical research is in Russian. The app UI, guide and release report are in English.
- Third-party notices and licences are in **licenses/**. The engine is adapted from [Instant Replay](https://github.com/vpskvd/fbuzgcmodkjz/tree/80191f318caef25834f38ab11e1355103f7b2b23) under MIT.
