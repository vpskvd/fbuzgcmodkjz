# Retracement 1.4.4

Windows x64. The display and game recorder keeps the existing profile and shortcuts. Duration and Reserve accept temporary empty input. Blur or Enter restores the last valid value if the edit is incomplete. Escape undoes the edit. The editor restores empty time boundaries. Reserve uses GB. Its unit appears in the tooltip. The native window has a 16 logical pixel radius with a click-through, antialiased edge. Fullscreen clears both the shape and the shadow.

Alt is a supported global shortcut modifier. Tab, Shift+Tab and bare Alt do not move focus in the studio. The shortcut picker displays held modifiers. Registration conflicts keep the previous binding.

Update checks are manual. The user can save the replay before installing. The app verifies the GitHub release URL, length and SHA-256, then launches setup directly with --update. Setup waits for the application mutex and reopens the installed copy. Older clients still need one manual upgrade. The installer is unsigned.

Verification on Windows 11 included 74 native tests, 43 UI checks and 48 session and offline checks. The QA shortcut picker accepted Alt+F10 and Windows registered and released the combination. The test video was 4.632 seconds with one audio track from a synthetic source window. No game or microphone was used. UI tests exercised update confirmation, progress and cancellation with simulated release data. Offline checks covered invalid metadata, corrupt bytes and cancellation. The QA build does not launch setup. A real installed upgrade remains to be verified.

# Retracement 1.4.3

The Windows x64 studio is 800 by 638 logical pixels. Hover Status for the encoder and frame count. Audio and capture problems remain visible on Replay. The new Noto Sans variable font comes from google/fonts, ofl/notosans, Git blob 75575046c015ff623a848096a15779867ba71453. See licenses/Noto-OFL.txt.

QA passed the 800 by 638 and 776 by 540 layouts, fullscreen playback and export, 74 Rust tests, offline recovery and a 4.574 second MP4 with one audio track. The capture test supplied a test window to the foreground provider. It did not use a game. Windows setup and an installed upgrade are untested. The stable update channel requires a numeric version tag and InstantReplaySetup.exe. Setup remains unsigned.
