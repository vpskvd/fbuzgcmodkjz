# Retracement · Studio UI

The capture screen exposes the source, recording switch and buffer health. The editor prioritizes the video and the selected interval. Every page uses the same rail, typography and compact controls.

## Geometry

- The Windows shell holds 800 × 656 logical pixels with compositor-managed corners on Windows 11. FitMenu respects monitor DPI and available work area. A smaller work area scales the window. The QA viewport at 776 × 540 exercises compressed rows separately. Full screen requests square corners and clears the minimum and sizing limits, then restores the previous bounds.
- The 178 px rail groups Replay and Settings under Capture, Library and Storage under Media. One current child owns the selected background. Clicking its parent again preserves the current selection. The header is 59 px high and a 35 × 30 px Save button shares a divider with a 132 × 30 px source selector. No status tile occupies the rail.
- Standard 16 px gutters, 12 px column gap, 18 px content inset and 41.25 px rows. Each label and its control share one vertical center. The status hint consumes the remainder below the capture grid and centers its text. Library results own their scroll area above a pinned 44 px disk line.
- The editor uses a flexible video stage, one deck and nine real decoded samples. The light crop hairline uses 2 px corner marks with 22 px hit areas. The 6 px trim handles have 16 px hit targets. Overlapping targets use the nearest edge. Both edges and the 2 px accent marker share identical top and bottom positions. Explicitly selecting a frame pauses playback. The marker clears on playback, edge adjustment or reset. The full-screen deck is capped at 960 px with a 36–50 px timeline. The speed popup shows all eight entries above its trigger.

## Tokens And Components

- tokens.css defines base, rail, surface, lift, divider, line, text, sub, quiet, accent, warning and error roles. Light mode overrides roles centrally. System follows the OS. Theme changes suppress transitions through the first painted frame, preventing mismatched surface and border shades.
- controls.css defines interaction tokens, rail expansion, shared popup geometry and field states. components.css covers buttons, rows, toggle travel, inputs, selections and dialogs. Layout-specific CSS lives in src/ui/app.css and player.css.
- Noto Sans with regular body weight, 12.5 px text, 13 px rail, 14 px heading and 9 px uppercase group headings. Times use tabular figures. Normal labels use English title case. Explanations use sentence case and appear on hover. Long file and device names retain their original case.
- Font Awesome Free solid icons use a common box. The centered ☬ emblem comes from design/brand/khanda.png. The 144 px header artwork and twelve Windows sizes are sampled independently. Its ink uses #96A4FF on #090F1B. The symbol occupies 60.4% of the tile height, 64.8% at 24–32 px, and 68.6% at 16–20 px. Capture state appears in the header, window title and tray text. The native menu uses the active palette and antialiased DPI-scaled labels. Labelled buttons typically omit icons. Standalone actions and navigation retain glyphs.
- kit.js and controls.js own fields, segmented choices, switches, dialogs, popups and tooltips. Native select values remain the source of truth behind custom lists. Hover changes surface tone, pressed feedback uses a neutral fill, checked states use the accent, disabled controls remain muted. Forced colors restore visible focus. Shared overlays.js renders help at the viewport pixel ratio with 12.5 px text and a 17 px line height after a 350 ms dwell. The right-hand hints appear beside the window if work area permits and move in bounds at screen edges.
- A 360 ms debounce saves appearance, notifications, tray behavior and logging. Other edits stay in a reversible draft until Save, Ctrl+S or explicit start. Saving during capture replaces the buffer after validation. The WebView retains mounted controls across acknowledgements.
- The active studio stacks notices in the upper right. While inactive it requests one non-activating top-right desktop card on the pointer's display. New desktop notices replace the previous one. Normal desktop messages respect the notification preference. Errors remain visible. Neither surface includes a filename or Open button for saves.
- Posters use a decoded video frame with centered cover fitting and no border. Wheel scrolling remains available. The file and player aspect ratio are unchanged.

## Motion And Checks

Hover takes 150 ms, a switch travels for 255 ms, popups enter in 190 ms and exit in 115 ms. Page entry and rail expansion take 270 ms. The collapsing rail uses about 167 ms without a delay. Segmented choices slide for 255 ms. The two easing functions are defined by --curve and --glide. The system reduced-motion preference bypasses motion. Only the main viewport participates in page snapshots. The rail persists during navigation.

Run tools/check.ps1 for the QA states and inspect docs/screens/v1.4.0. The production app has no component browser. Regression checks sample switch transforms, dropdown opacity and branch height before settling transitions for screenshot comparisons.
