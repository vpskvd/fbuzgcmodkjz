# Retracement 1.4.0 · Windows x64

Local release, 17 December 2026. Launch with Run.cmd in the project root or extract the entire portable ZIP and open Retracement.exe. The setup package is an alternative per-user distribution. This build is unsigned. The installer was built but not installed.

## Daily use

The disk button left of the source selector and Ctrl+S commit recording settings. If capture is active, **save any footage you want to keep first** with Save Clip → Save or your configured shortcut. Committing parameters starts an empty buffer even if the settings are unchanged. Edits survive page navigation. Undo discards the draft. Turning on Instant Replay also commits a valid draft. Appearance, logging, desktop notifications and closing to tray persist independently.

The active window presents a save notice at the upper right. While inactive, Retracement shows one non-activating card at the top right of the work area on the pointer's monitor if desktop notices are enabled. Errors are still reported. Save notices omit the filename and Open action. They do not create an entry in Windows notification history.

The editor reserves the thin 2 px accent line for an explicitly selected frame. Click or drag inside the range to pause and inspect a frame. Play, trim or reset to clear the line. The trim edges are 6 px with wider invisible hit targets. Full-screen editing limits the strip to 50 px. Save exports a separate MP4 and leaves the original intact.

## Rendering and names

The Windows host now requests [compositor-managed window corners](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/apply-rounded-corners). Binary clipping masks were removed from the application and the tray menu. Windows chooses corner availability and radius, so a square fallback is possible. Internal and external help cards use the same WebView text rasterization, body and heading weights, line breaks and padding. Hover delay is 350 ms. Settings and Library collapse in about 167 ms without the old wait. See design/SYSTEM.md for values.

The ☬ icon uses a generated square master in design/brand, sampled at twelve ICO sizes plus a 144 px UI asset. Foreground scale is 60.4% of tile height, 64.8% at 24–32 px, 68.6% at 16–20 px. No status dot is drawn. The tray uses the small icon size supplied by Windows. The shell can retain a cached image for an old pinned shortcut. The actual Windows taskbar and tray at every DPI have not been independently measured.

The library reads a decoded frame first, fits it to the whole poster and uses a subtle brightness change on hover. On decode failure it requests a shell thumbnail, which can include its own margins. Cover fitting can trim the preview of a non-16:9 video. It leaves the recording and playback aspect ratio unchanged. Wheel and touch scrolling remain available with a hidden scrollbar.

Folder keys retain their original identities. Display names recover punctuation and case from built-in game entries or custom rules. The name list uses the bundled catalog, with additional checks against [Steam's game charts](https://store.steampowered.com/charts/mostplayed/), [Counter-Strike](https://store.steampowered.com/app/730/counter-strike-global-offensive/?l=english), [Rockstar's GTA V](https://www.rockstargames.com/gta-v), [GTA VI](https://www.rockstargames.com/VI) and [Zenless Zone Zero](https://zenless.hoyoverse.com/en-us/news/124540). Short labels are editorial choices, including the requested WUWA. The code uses 206 explicit rules covering 236 normalized spellings. Remaining long names use series, edition and initial rules. A generated abbreviation can be ambiguous. Hover or search for the full title. Recordings categorized as Desktop without game metadata stay Desktop. No file was renamed or moved to infer game titles.

## Observed checks

| Run | Result | Scope |
|---|---|---|
| Rust Release | 74 passed, 0 failed | Native capture, encoding, audio, buffer and regression tests in evidence/rust-140.txt |
| Offline | 29 checks passed | Profile migration and retained source, bad input, updater metadata, disk and media errors, no silent game-to-desktop fallback, audio retention, original file integrity |
| Live test source | Passed | Only RetracementPattern.exe and its own test audio. The mic was off. The real foreground rule matched. Changing duration left the recorder intact. Saving replaced it and frames resumed. The tray produced a 4.595 s file with one audio track. The external card was visible with no duplicate replay notice. A dispatched WM_HOTKEY saved a second clip. Stop released the session. |
| Main WebView | Passed | 800 × 656 and 1920 × 1080 full screen. Aligned controls, tooltip placement, mode and theme transitions, visible held modifiers, search, persistence, invalid drafts, favorites, real preview frames, seek, crop, marker, speed, reset, pause and 360 × 360 export of 1.102 s. |
| Small viewport | Passed | 776 × 540 and empty library. This earlier 1.4 run preceded the final emblem and selected-frame-only marker. The live and offline checks also preceded those final graphic changes. |
| Catalog | Passed | All 8,460 distinct catalog names returned a label. 2,507 labels shortened. 2,416 of 2,432 titles longer than 21 characters fit 21 characters after processing. These counts do not guarantee pixel fit or official abbreviations. |
| Icon and assets | Passed | Embedded app and setup icons inspected. In all twelve extracted ICO frames the thresholded center was within half a pixel per axis. The published UI and icon hashes matched source. |
| Local executable | Passed | Closed 1.3.0 with capture off and opened the published 1.4.0. Restored Close To Tray. Observed the saved source, shortcut, ten indexed clips and new navigation. Left the release open on Replay, capture off. |

## Measurements and limits

First home observed after 403 ms on the QA run. In 92 opacity samples during Ctrl+S, opacity was 1 and DOM anchors, scroll and vertical field positions stayed fixed. The audio selector had 21 distinct horizontal positions in 62 samples. The test-source tray interval reported 274 frames and zero drops with hardware D3D11 encoding. Host CPU over four seconds in the tray measured 0.49% of total machine capacity and host working set was 147 MiB. The UI test after editing reported 0.43% host CPU over 3.022 s, 170 MiB host working set plus 424 MiB summed WebView working sets including shared pages. These are short local samples. No game FPS, dedicated GPU load or long-session benchmark was performed.

The release check returned No Public Release. Download verification used local fixtures. There was no GitHub publication, real installer upgrade, physical shortcut test inside a game, microphone recording, exclusive-full-screen notification test or multi-monitor DPI sweep. The synthetic and real-profile library checks did not change user media. See evidence/*140.txt, screens/v1.4.0, PARITY.md, SETTINGS.md and README.md for details and build steps.

