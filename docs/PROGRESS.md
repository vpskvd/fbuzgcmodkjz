# Retracement 1.5.2

The editor keeps native input active while loading thumbnails in both layouts. Playhead and boundary movement repaint only the affected areas. A late host resize requests fresh native bounds. Thumbnail PNG encoding runs off the UI thread. The fullscreen editor fits to physical pixels, saves vertical space and compensates for detail loss on downscale. The control bar stays outside the frame. The right button retains unfiltered original pixel inspection.

The selected option receives a hover background while retaining its normal text glow. Replay and Library toolbar labels moved up one pixel. Favorites and All Clips use the standard page transition with persistent filter controls.

Win-x64 release built with tools/build.ps1 -Installer -SkipTests. Interactive checks and performance measurements are pending user testing.

# Retracement 1.5.1

The timeline and blue grips share a smaller 4 px outer radius in the Windows control and web fallback. The video and crop stay at 11 px. Focused offscreen QA passed in both themes, including outer corner pixels, both grip positions, 120 playhead repaints per theme and fullscreen entry.

# Retracement 1.5.0

Windowed playback, editing and fullscreen use a single video surface. Holding the playhead no longer swaps a filtered canvas for the decoder output. The right button still inspects original pixels. A seek updates the requested time once, and playback after a paused keyboard jump advances the progress control. Crop geometry uses the video's fractional dimensions. The selected option in a list uses bright text and a soft glow.

The Windows timeline caches rounded lit and dimmed surfaces. Native and DOM views share one thumbnail sheet per layout. A separate web decoder is used only if native thumbnail extraction fails. Pointer updates keep the latest position, skip identical coordinates and coalesce redundant repaints. The timeline no longer translates vertically during initial placement.

Windows x64 release and installer built. 74 Rust tests, 33 offline checks and two isolated installer upgrade paths passed. The 800 × 638 and 776 × 540 WebView2 runs passed 64 and 61 checks respectively, including seek, playback, geometry, fullscreen, crop and export. A 1920 × 1080 fixture reported 30 total frames and zero dropped at the first one-second sample. At startup the 480 × 360 clip reported 9 drops in 64 frames once. The separate --cadence test after settling reported zero drops in each of the window, fullscreen and editor samples for 480, 960 and 1920 pixel wide clips (88, 88 and 42 frames per mode respectively). Each native grip followed 100 one-pixel steps. The playhead matched 120 sampled pixel positions across 120 offscreen repaints in 30.3 ms. These timings measure synthetic drawing only. Physical display latency and concurrent gameplay remain unmeasured.

# Retracement 1.4.11

A native WinForms child control now owns the filmstrip while editing. As in Instant Replay v1.2.3 (80191f3, MainWindow.xaml.cs), pointer movement directly sets the grip position. Only video preview messages are throttled. WebView uses a direct-position fallback during loading and popups. The 34 ms easing has been removed. MediaComposition prepares the native thumbnail sheet from the indexed clip. Files changed include TrimStrip.cs, Program.cs, Bridge.cs, player.js, studio.js, the project version and tests/Ui.cs. Release and setup built, 74 Rust tests passed. The focused --grips QA run exercised 100 individual pixels per grip in a 1080p fixture, checked the player times and native fullscreen activation. Physical pointer latency during a game and the complete UI regression pass remain unverified.

# Retracement 1.4.10

Windows x64, .NET 10, WebView2 and Rust. Both trim grips and the seek line follow the pointer immediately over large distances. The final fraction of a physical pixel interpolates over 34 ms. The grip, selection and mask use the same floating-point position. Release cancels interpolation and applies the exact timestamp. During a drag, native preview replaces the filtered canvas. The crop corners use inset arcs. The shell moves the alpha fringe and host in a single position batch. Tray hover rows are inset. A single option gets a highlight and lists persist across focus loss for screen snipping. Player and toolbar glyphs now use the same licensed Font Awesome Free 6.7.2 paths as navigation.

Verification passed for 74 Rust tests, 33 offline cases, two isolated installer upgrade paths and 60 + 57 UI checks at 800 × 638 and 776 × 540. A local offscreen WebView2 comparison on a generated 1080p clip injected 30 one-pixel steps per side over 1.2 s. Animation-frame sampling of grip geometry saw 30 changes per side on 1.4.9 and 174 left / 172 right on 1.4.10. A separate slow-drag test observed a maximum 0.821 px gap and zero residual offset. With 600 inputs per side in 1.2 s the 95th percentile interval between position changes was 7.1 / 7.2 ms in the isolated repeat. Overlapping UI automation produced occasional gaps up to 66.4 ms. These are DOM samples, not measured display latency. Automated checks exercised simulated Meta+Shift+S with blur, coordinated window movement, menu rendering, seek and export. Live Snipping Tool, physical dragging during gameplay and all Explorer configurations were not verified.

# Retracement 1.4.9

Windows x64, .NET 10, WebView2 and Rust. The player remembers the last explicit seek inside the trim range for replay after the end. Pointer input drives the playhead and trim handles directly. The decoder takes the latest requested preview without a fixed 45 ms delay, and release commits the final time even during a pending seek. Only fullscreen viewing hides the controls. The fullscreen editor reserves space for the title and deck. The stage and crop marks share an 11 px radius. Filtered reduction and right-button original pixel inspection affect only the preview. The tray uses click-relative placement and a 260 ms fade. Moving the window retains a shadow without trailing bright corner pixels. Single-choice rows use a neutral fill. The source selector uses body type and the Save Clip action sits one pixel higher.

Release checks passed on Windows x64. There were 74 Rust tests, 33 offline checks, two isolated installer upgrade cases, 57 UI checks at 800 × 638 and 54 UI checks at 776 × 540. The long fixture covered a seek from a nonzero in point, presentation of the requested frame, playback and replay from the marker, and MP4 export. Drag sampling showed 31 distinct boundary positions for 30 moves in 473 ms. These are UI observations, not a decoded FPS measurement. Tray positioning and shadow visibility were exercised in the QA host. Live Explorer placements and simultaneous gaming were not tested.

# Retracement 1.4.8

The filmstrip positions its playhead, trim grips, selection and masks using transforms. Pointer input updates positions without waiting for a seek. The player remembers the selected time separately from the decoder and retains the play or pause state on scrub. Strong downscaling in windowed playback uses a filtered preview at display pixel density. The original video remains the playback and export source. Playback controls hide after two idle seconds and return on activity. The editing deck stays visible in the window. Save and Ctrl+S ignore unchanged drafts and the icon stays neutral. Editor and dialog labels moved up one CSS pixel. Range input no longer recomputes library totals while dragging.

Windows x64. Release passed 74 Rust tests, 33 offline checks and both isolated setup probes. UI automation passed 53 checks at 800 × 638 with a generated 1080p clip and 52 at 776 × 540 with a 480 × 360 clip. A resize notification loop in the first run was fixed by deferring layout work to the next frame. Final runs checked playback after seeking in both states, pointer position at the trim edge, no-op Save, control fading and export. The 1080p run observed 31 distinct boundary positions for 30 injected moves in 518 ms. These are UI samples, not measured display latency or decoded frames. Concurrent gameplay was not benchmarked.

# Retracement 1.4.7

Restored the native system menu and minimize styles on the borderless host. The separately composited edge hides for the duration of a native move loop. Tray menus fit the monitor work area and avoid the overflow panel. They fade in over 155 ms. The editor asks before navigation transitions and handles Escape before numeric inputs. Full screen uses an overlay deck. Video and crop share the original aspect ratio. Timeline updates are synchronized to display frames and coalesce pending preview seeks. Trimming retains an in-range playhead. Playback stops at the out point.

Windows x64 release passed 74 Rust tests, 33 offline checks, and 52 UI checks at 800 × 638. A small-window pass on an intermediate build passed 51 checks. The generated 1920 × 1080 fixture displayed at 1920 × 1080 in fullscreen edit. The drag probe sampled 31 distinct boundary positions in 503 ms across 30 mouse moves. This measures UI changes, not decoder throughput. The editor exported a 1080 × 1080 copy. Both isolated setup probes passed.

Checked native style bits, simulated minimize/restore and move events, and four taskbar work areas. An isolated menu probe checked opacity and positioning separately on two openings. No interactive Explorer clicks or live desktop drag test during the user's session. No installation over the user's running copy.

# Retracement 1.4.6

Restored geometricPrecision in the studio, replaced variable weights with the bundled static Noto Sans Regular, Medium and SemiBold faces and moved the source field text up one CSS pixel. All Clips and Favorites reuse the current library view and its filters.

Update starts a verified download with one click. Minimizing no longer cancels an approved update. A live buffer is saved before setup, except when waiting for a game with no replay data. Setup shows progress and reopens the app with capture off. Existing 1.4.4 and 1.4.5 clients still have their original in-app confirmation. Standard manual setup retains the wizard.

Windows x64 release build passed 74 Rust tests. Offline checks passed 33 assertions. Offscreen WebView runs passed 48 assertions at 800 × 638 and 47 in the small layout. These include the loaded font faces, switching filters without a route transition and the update request and progress controls. The QA host does not install a real release.

Run tools/check-update.ps1 with PowerShell 7 and Inno Setup 6, then repeat with -Legacy. Both fixtures completed unattended replacement, preserved an adjacent file and launched a probe. These tests substitute the payload, install path, mutex and registration. A live upgrade of the installed copy was not performed.

# Retracement 1.4.5

The borderless host now animates opening, minimizing, restoring and hiding to the tray in-process. No Windows preferences are changed. The host checks for high contrast and uses a short opacity and position transition otherwise. Fullscreen exit restores the original window and WebView zoom on an unchanged screen. When the work area or DPI changes, it fits the available space again.

The trim selection has connected end caps, an adaptive strip of decoded frames, a time readout on the preview during a drag and grouped time inputs. Native text hinting with grayscale smoothing uses stronger small text weights. The search close target is square and has matching 5 px insets.

The automated offscreen Windows tests ran at 800 x 638 and 776 x 540 with 1920 x 1080 fullscreen. The regular run submitted 28 startup, 25 minimize and 30 restore frames. Counts measure application submissions, not display refreshes. The tests covered the Windows minimize command, immediate reversal, tray hide and show, search geometry, drag time, playback, reset and 360 x 360 MP4 export. The first compact test exposed a fullscreen bounds regression. After the fix the test passed. A separate QA run had a reserved shortcut conflict and was repeated with an available shortcut. The Rust suite passed 74 checks. The offline suite passed 33 checks. No live game, installation or signed upgrade test was performed.

# Retracement 1.4.4

Windows x64. The display and game recorder keeps the existing profile and shortcuts. Duration and Reserve accept temporary empty input. Blur or Enter restores the last valid value if the edit is incomplete. Escape undoes the edit. The editor restores empty time boundaries. Reserve uses GB. Its unit appears in the tooltip. The native window has a 16 logical pixel radius with a click-through, antialiased edge. Fullscreen clears both the shape and the shadow.

Alt is a supported global shortcut modifier. Tab, Shift+Tab and bare Alt do not move focus in the studio. The shortcut picker displays held modifiers. Registration conflicts keep the previous binding.

Update checks are manual. The user can save the replay before installing. The app verifies the GitHub release URL, length and SHA-256, then launches setup directly with --update. Setup waits for the application mutex and reopens the installed copy. Older clients still need one manual upgrade. The installer is unsigned.

Verification on Windows 11 included 74 native tests, 43 UI checks and 48 session and offline checks. The QA shortcut picker accepted Alt+F10 and Windows registered and released the combination. The test video was 4.632 seconds with one audio track from a synthetic source window. No game or microphone was used. UI tests exercised update confirmation, progress and cancellation with simulated release data. Offline checks covered invalid metadata, corrupt bytes and cancellation. The QA build does not launch setup. A real installed upgrade remains to be verified.

# Retracement 1.4.3

The Windows x64 studio is 800 by 638 logical pixels. Hover Status for the encoder and frame count. Audio and capture problems remain visible on Replay. The new Noto Sans variable font comes from google/fonts, ofl/notosans, Git blob 75575046c015ff623a848096a15779867ba71453. See licenses/Noto-OFL.txt.

QA passed the 800 by 638 and 776 by 540 layouts, fullscreen playback and export, 74 Rust tests, offline recovery and a 4.574 second MP4 with one audio track. The capture test supplied a test window to the foreground provider. It did not use a game. Windows setup and an installed upgrade are untested. The stable update channel requires a numeric version tag and InstantReplaySetup.exe. Setup remains unsigned.
