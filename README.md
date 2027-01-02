# Elite Console

A Windows desktop graphics profile manager for Elite Dangerous Odyssey, with a cockpit-inspired interface, switch panel profiles and a local performance notebook. Designed for VR through Virtual Desktop / OpenComposite / VDXR and for flat-screen play. SteamVR is not required.

![Dashboard: one tile per module, with the settings, switches and runs of the next flight](docs/images/dashboard.png)

![Graphics module: the read-only game files, the preset list, and a preset compared with the game files](docs/images/graphics.png)

![Cockpit module: the switch panel, with a line from every switch to what it does](docs/images/cockpit.png)

![Cockpit module: an X52 Pro throttle, with a line from every control to what it does in Elite](docs/images/throttle.png)

![Performance module: past runs of two presets side by side, by scenario](docs/images/performance.png)

Screens show generated sample data.

## Install and start

Download the Windows x64 ZIP from this repository's [releases](https://github.com/LeMark0/elite-graphics-console/releases), extract it, and run `EliteGraphicsConsole.exe`. The package includes its .NET runtime; no SDK or administrator access is required. The executable is not code-signed.

The current version is 2.0.0-rc.1, a release candidate. See [what is new and what is not tested yet](docs/RELEASE-2.0.0-rc.1.md).

Public-readiness work ships in [small milestones](docs/PUBLIC-READINESS.md). Version 1.9.3 adds public-file privacy cleanup and current .NET 10 LTS servicing, retaining managed-file restrictions, target validation and transaction locking. Repository/release gates and general-user setup remain pending; this is not yet a general-user release. See [release details](docs/RELEASE-1.9.3.md) and [recovery instructions](docs/RELEASE-1.9.2.md).

The program file, install folder, shortcut and data folder keep the earlier name, Elite Graphics Console, so an update finds your existing library.

To install under your user account and create a desktop shortcut, run `Install.ps1` from the extracted folder. Installation does not change Elite's graphics files.

Close Elite normally before the first launch. The app captures the existing graphics files byte for byte as a protected baseline, prepares a separate 4096 planet + galaxy candidate, and imports legacy VR/FLAT folders only when a legacy path has been explicitly configured. It never runs the batch file. Check **Paths** if installation discovery needs correcting.

## Everyday workflow

1. Read the **Next flight** line. It names the preset whose files Elite reads at its next start, or says that no saved preset matches. **Details** lists the values and the past runs with those exact files.
2. Open **Game files** to read every saved value without changing anything, or choose **Edit a copy** to open them as unsaved current settings. Open a preset to edit it. The **Game files** column shows what the game has now, with differences highlighted.
3. Edit a value inline (Enter or focus loss commits; Esc cancels), or use **More → Advanced XML editor**. **Update preset** saves a revision; **Fork preset** creates a new preset. Protected baselines are fork-only. In the list, the highlight is the open preset, **Applied** means its files equal the game files, and unfinished work is named under the preset. **All**, **VR** and **Flat** only filter the list.
4. Open **Compare** and select two or more presets. Each selected revision has its own column; amber cells differ from the first column. **Differences only** hides equal settings. The resolved view shows friendly quality labels and inferred effective planet/background values; **Raw XML / all overrides** includes older `.fxcfg` files and indexed duplicate elements. Collapse the preset picker for more table space. Selections are remembered. Formatting-only changes are omitted from this table; the apply preview still reports them.
5. With Elite closed, choose **Apply** in the header and inspect the final diff and the past runs for both sides. Apply uses the displayed values, including unsaved edits; creating or saving a preset is optional. **APPLIED** describes the game files; an asterisk separately marks unsaved preset changes. Verified backups are retained for **More → Restore previous apply**.
6. Launch Elite through your usual route. This app does not launch a VR runtime or modify driver/mod configuration.
7. In **Performance**, record matching runs before deciding whether a candidate improves the experience.

The hi-res candidate is **untested until flown**. It changes only planet/background texture sizes at the tiers selected by the saved environment quality. Existing dormant overrides and other custom values remain. Higher texture sizes may improve distant detail but do not fix render resolution, compression, terrain LOD or texture-streaming delays. Galaxy background changes are not assumed to be free of memory/loading cost.

## Undo and history

Every editor has undo, redo and **History** in its header, for graphics presets, switch profiles and stick setups alike.

![History of a preset: its versions, and two of them compared](docs/images/history.png)

- Undo takes back one thing you did, however much it changed, and names it first. It goes on past a save. `Ctrl+Z` and `Ctrl+Y` work too, and a text field takes back its own text first.
- **History** lists the saved versions. Compare any two, restore one as the newest, or copy it to a preset, profile or setup of its own. Later versions stay.
- Stick and throttle changes are kept as you make them. **Keep as a version** in History names a state you want to find again. Writing a copy for Elite keeps one as well.
- Deleted something? **Removed** in History brings it back with all its versions.

None of this touches Elite's files or sends anything. Applying a preset and writing a copy are still their own steps. See [ADR 025](docs/adr/025-undo-and-version-history.md).

## Dashboard

Select the **Next flight** line, or the app name, to open the dashboard: what is in the game files, what the switches will do, the latest run with these settings, and anything that needs you. Each tile opens its module and changes nothing. Untick **Open the last section on startup** to start here every time.

## Cockpit: a switch panel for Elite

**Cockpit** sets up a Logitech / Saitek switch panel (PZ55) without a separate mapper. You can prepare profiles with nothing connected.

1. Create a profile. The panel shows what every switch does. Select a switch or its label to open it, and **All controls** to go back.
2. Choose an action. Search takes its name, some Russian words or Elite's own ID.
3. Check what up and down do. **Presses** and **Sent as** can be changed.
4. **Try it** on a practice ship. Practice reaches neither Elite nor your profile.
5. Save it, or reset this change only.

**Use in flight** has four steps: apply the profile, set up Elite, check each key or button in Elite, then turn the switches on. They are off at every start, and **Stop switches** is on every screen.

- **Only when needed** compares the switch with what the ship reports and presses only when they differ. If the ship has not reported, nothing is pressed. If you change something on the ship, move the switch to match. That sends nothing.
- A switch sends one key or chord, or one joystick button through vJoy, a virtual joystick driver that you install yourself. vJoy is optional.
- For Elite, the app writes a separate copy of your active preset and fills secondary slots there. Your own preset is not changed. You select the copy in Elite under Options, Controls. A preset Elite uses is never changed, so a later change goes into the next copy. The latest write can be undone until you select it.
- If a key or button does not come up, the app names it, keeps **Let go again** on every screen and stays off until it is up.
- Close other mappers first. The switches stop when a known one starts.

### Sticks and throttles

**X56 stick** and **X52** (standard and Pro, throttle and stick) show the whole device with what every control does in Elite. These devices talk to Elite directly: the app edits Elite's own bindings and sends nothing for them. Nothing has to be plugged in. You can set up a new stick before it arrives, and the plan waits on this computer until your Elite preset names the device.

- Select a control to see what it does in the ship, in the SRV, on foot and in menus. Add an action, take one off, or move everything to another control.
- **Find an action** goes the other way: from an action to its control.
- If one press would do two things at the same time, both are named and you pick the way out. The same control may still do one thing in the ship and another in the SRV.
- A new stick does not mean starting over. **Move to the X56 stick**, beside the drawing of the X52 stick, lists what the old one does, says how many match a control on the X56 and moves those together. The throttle keeps what it has. You place the rest, one choice for all modes of a control.
- **Find by pressing** listens to that one controller and lights up what you press. It shows what Windows reported and what the preset says. It cannot see what Elite hears.
- Changes wait on this computer until **Review** writes them into a separate copy of the preset, the same copy the switch panel uses. Undo works until you select the copy in Elite.

Button numbers come from published sources, not from real hardware. Read the [limits](docs/adr/024-sticks-and-throttles.md#limits).

This part has been tested with pretend devices only, not yet with a real panel, stick or throttle in the game. Read the [limits](docs/adr/021-cockpit-module.md#limits) before you use it.

## Performance recording

**Performance** opens on **Compare runs**: two tested sets of files side by side, by scenario. Runs are linked by the file hashes saved with them, so an edited or newer revision has no runs until you record one. "Not run", "No GPU samples" and a telemetry check are shown as such, never as zero.

### How a run is linked to a preset

You name the scenario, start the capture and stop it. The console does not read the game journal, so it does not know where you are or when a flight begins. Use the same scenario name for the same route.

When a capture starts, the console compares the game files on disk with your saved presets, byte for byte, and stores the file hashes with the run. If several presets have the same files, the run counts for each of them. If none matches, capture is off until you save or apply one. The match describes the files on disk at that moment. If you changed settings while Elite was running, it may still use older values. Restart Elite before recording.

**Record** takes one whole-GPU NVIDIA sample per second: memory used, utilisation, temperature, graphics clock and power. Runs retain the selected revision ID, actual graphics file hashes, game build, hardware, timestamps, checkpoints and notes. `Ctrl+Shift+B` starts/stops a run; `Ctrl+Shift+M` adds a checkpoint. Buttons work if another app has reserved those hotkeys.

Record Virtual Desktop quality, refresh rate, SSW mode/state, codec, bitrate, overlay readings and visual observations manually. GPU samples are not per-frame timings, process-specific VRAM, headset FPS or continuous SSW measurements. A run started without Elite is labelled as a telemetry check. A new run is linked to the saved preset that matches the game files. Optional PresentMon CSV import is limited to FLAT runs; it reports Elite presentation intervals, average FPS, P95/P99 and intervals over 50 ms. See [the test protocol](docs/PERFORMANCE.md).

## Data and limits

- Data lives in `%LOCALAPPDATA%\EliteGraphicsConsole`: `profiles`, `benchmarks`, `transactions`, `cockpit`, and local `settings.json`. Back up this whole folder. None of it is automatically uploaded to GitHub.
- Revisions are immutable through the app and checked with SHA-256. These checks detect file changes, not malicious alteration of both data and metadata.
- The highest saved Custom schema is the **inferred** active preset, not live engine verification. Conflicting duplicate texture overrides are reported as ambiguous. Checkerboard precedence remains unverified when files disagree.
- v1 edits Custom presets. Saved built-in presets need conversion to Custom in Elite before capture. Older imported snapshots require migration onto current settings before apply.
- Apply is blocked while Elite runs, when previewed files drift, or when the captured game build/definitions no longer match. Following a game update, capture or migrate a new revision. Capturing definitions helps reproduce interpretation; it does not freeze the game executable or runtime.
- XML customisations are retained in snapshots. EDHM and other DLL/mod folders are outside the app's write scope and are not backed up. A separate manager can still overwrite game files later; refresh/capture those changes deliberately. Avoid running the old batch switcher alongside this app.
- Normal profile apply replaces only its managed graphics files and does not mirror/delete unrelated destination files. Rollback can remove a file only when that exact transaction created it. This is recoverable per-file replacement, not a filesystem-wide atomic transaction.
- Closing during capture saves the run. An interrupted apply retains a recovery journal. If external edits conflict with restoration, recovery stops to preserve them.

To use an isolated library for development: `EliteGraphicsConsole.exe --data-dir C:\some\test-library`. Set **Paths** to test copies before testing Apply.

## Build

On Windows with .NET SDK 10.0.401 (pinned in global.json):

```powershell
./build.ps1
./build.ps1 -Publish
./build.ps1 -Publish -UiTests
```

The first command runs the isolated core tests and builds WPF. `-Publish` also makes a self-contained Windows x64 ZIP and SHA-256 file in `artifacts`. `-DotnetPath` accepts a portable SDK executable. The included GitHub Actions template runs the same checks on Windows when enabled; uploading it requires GitHub CLI workflow permission. See [architecture](docs/ARCHITECTURE.md) for maintenance details.

An independent personal tool, not affiliated with Frontier Developments, Meta or NVIDIA.

See [public-file privacy](docs/PRIVACY.md) and [dependencies and servicing](docs/DEPENDENCIES.md).

### All settings (1.2)

The **All settings** tab lists every saved graphics value from the inferred active Custom schema, Settings.xml, DisplaySettings.xml and all XML overrides. Search by friendly name, raw field, value or source. The view follows the selected preset and its current draft. Configure and Advanced XML edit that draft; Update or Fork saves it.

Optional switches include older schemas and the revision's shipped definition snapshot (current installed definitions when inspecting current files). Exact indexed XML paths preserve duplicates and unknown/new fields. Quality names are inferred from saved definitions where supported; raw enum values remain visible. Conflicting checkerboard values are shown separately without guessing precedence. Available resolutions/refresh rates and unsaved menu changes cannot be established from saved files. This covers persisted graphics controls, not an independently verified menu-by-menu inventory of every game build.

### Read current settings and save a named preset (1.3)

Use the sidebar **+** to create a named preset from current saved game settings, an installed game default, or a saved preset. Current/default capture requires Elite to be closed. Default quality values inherit current display/headset mode, HUD and unspecified newer fields; other XML graphics overrides are excluded from the new copy. Creation does not apply settings.

Version 1.9.0 presents a compact Setting / Value table with descriptions in the right sidebar and an effective Visible star count control that follows the selected galaxy-map tier. Descriptions are searchable; technical details appear in the sidebar. SMAA, additional named mode choices and all quality tiers come from the mappings and saved definition snapshots. Localisation tokens display as readable reference labels; exact raw values remain in the inspector. Unknown values are retained. See [setting evidence and mapping limitations](docs/SETTING-REFERENCE.md) for verified and inferred mappings.

Version 1.4: selecting a preset opens its settings. **Update preset** saves changes under the same identity while retaining revision history; **Fork preset** creates a separate preset from the draft. Protected baselines are fork-only. Unsaved edits prompt before leaving. **History** lists earlier revisions. Design decisions are recorded in docs/adr/001 through 003.

Version 1.4.1: **Load current game settings…** creates and selects a named snapshot of saved game settings. **Check applied status** checks disk without discarding edits. The preset header shows Apply and APPLIED/NOT APPLIED (exact saved-file match); a running game may still have older settings in memory. Unsaved drafts are labelled separately. See ADR 004.

Version 1.5: Load current game settings opens an unsaved workspace and clears preset selection, without creating a preset. Save as preset works immediately or after edits. An asterisk marks edited settings. All settings offers Edit buttons and double-click editing with labelled known choices; changes share the Configure draft. Delete preset requires confirmation and hides all its revisions; **History**, under **Removed**, brings it back. Applied game settings stay unchanged. See ADRs 005 and 006.

### Terminal redesign (1.6)

The single **Settings** surface replaces Configure and All settings. Search or choose a category, edit choices with the triangle controls/dropdown, and edit raw numeric/text values inline. The inspector shows readable saved/draft values, units, source and exact XML path. Known percentages use raw fractions in the editor (0.7 = 70%); this is stated in the inspector. Unknown fields remain available without invented enum labels. **Reset value** restores the captured value; **Discard** restores the entire draft exactly. Effective texture resets may retain an explicit override equal to the captured value.

Pending invalid edits stay visible and block save/apply. Use Escape to cancel the active text edit. Applied status refers to saved game files, not measured runtime output. **Game files → Edit a copy** opens the current settings as a transient workspace; **+** creates a preset from current files, game defaults or a saved preset. Maintenance actions are under **More** and **Library tools**. Comparisons, performance pages and dialogs share the terminal palette. Animations are deferred.

Saving and applying show a before/after review. Save compares with the source preset or capture; Apply compares with current game files. Cancelling preserves your draft.
