# Architecture

`EliteGraphics.Core` is a dependency-free .NET 10 library. `EliteGraphics.App` is a Windows WPF shell. `EliteGraphics.Tests` is an executable test harness using generated temporary fixtures; it never targets the real graphics directory.

## Profiles

A revision directory contains raw `Graphics` files, `Definitions.xml` from the installed game and `revision.json` with parent revision, build, mode and hashes. New revisions have unique IDs. Baseline capture preserves the original bytes; editing serializes only affected XML files and retains unknown elements. Managed files are top-level `.xml`, `.fxcfg` and `.start` files. Basename validation rejects traversal and alternate streams; linked files, XML DTDs and unexpectedly large documents are rejected.

Effective planet/background resolution follows Environment quality's installed feature mapping. Duplicate override values are retained; conflicting selected values are ambiguous. The latest numeric Custom schema is an inference and explicitly labelled. Migrating a historical preset copies known old values into a clone of current settings, retaining fields introduced by the current schema.

## Apply/recovery

Apply checks process state, a fresh preview fingerprint, installed build/definition hashes and Custom schema. It writes a durable transaction record and original backups before staging replacements. Each destination file is replaced through a temporary sibling; all final bytes are verified. Failure attempts rollback. If recovery cannot safely finish, its Prepared journal remains for a later recovery action.

Restore verifies backup hashes and accepts only recorded before/after states of affected live files. It pauses on other external changes. Each transaction is scoped to its recorded target directory. Other files are not mirrored away. Process checks and fingerprints reduce races with Elite/managers; they do not lock out arbitrary external applications. Users should close Elite and other profile managers during apply/restore.

## Benchmarks

Each run has metadata, a flushed GPU CSV and optional copied screenshots/PresentMon CSV. NVIDIA's existing `nvidia-smi` process supplies read-only counters from GPU index 0 once per second. Missing counters stay null. Hotkeys are registered for the lifetime of the WPF window. There is no injection, overlay interception, runtime switching, network upload or background service.

VR performance evidence comes from manual headset/VD observations alongside GPU trends. PresentMon import is FLAT-only and isolates one Elite swapchain. Comparison links results to recorded revision IDs and actual saved-file hashes.

Performance links runs to settings through `ActualHashes`. `RunEvidence` groups runs by scenario name, prefers a finished in-game run over a telemetry check and exposes FPS only for FLAT runs with imported frames. The Graphics module, the Next flight details and the apply review use the same functions.

## Shell

`MainWindow` hosts three modules and the Next flight line. `GameFiles.cs` reads the game files, finds the saved revisions with equal hashes and drives the read-only view and the preset list. The editor draft lives beside that state and is replaced only by opening a preset, loading a copy, saving, discarding or deleting. The console checks every three seconds whether Elite is running and rereads the files when that changes, when the window is activated and on request.

`Dashboard.cs` is the Next flight line opened up. It reads the state the modules already hold and has no timer, port or file access of its own. `OpenAtStart` picks the first screen from `LastModule` and `OpenLastSection`.

## Undo and history

`EditHistory<T>` in the core holds the steps of one document as whole states, in memory. Every call names the state the document is in, and steps that were made for another state are dropped. `GraphicsHistory.cs`, `CockpitView.History.cs` and `HotasView.History.cs` each feed it from one place: `AcceptDraft`, the end of a drawing, and `Change`.

`HistoryWindow` shows versions, comparisons and removed documents for all three through `IHistorySource`. `ProfileStore` and `CockpitStore` hold the versions. A source can reach its own store and nothing that writes to Elite.

## Cockpit

`EliteGraphics.Core/Cockpit` decides, `EliteGraphics.App/Cockpit` shows and holds the wording. The core returns enums, IDs and numbers.

- `Devices`, `Bindings`, `ActionCatalogue` and `Outputs`: the panel layout, a read-only view of the active ship preset, searchable actions, and the choice of key or joystick button with its conflicts.
- `CockpitStore`: profiles, the applied copy, joystick numbers, confirmations, stick setups and the versions of profiles and setups under `cockpit` in the data folder. Writes are atomic. A version is pending until its document is saved. A damaged or newer file is reported and left alone.
- `SwitchEngine`: what one movement asks for. Practice and flight use the same engine. Practice has no port, store or path.
- `BindingsSetup`: writes, verifies and undoes the separate preset copy, never the preset Elite uses. It holds the ADR 015 target lock in the Bindings folder, and asks the caller once more whether the reviewed plan still holds. The caller answers with `CockpitStore.Hold`, so no other window of the console changes the store until the file is in place. The last look at the game, the selection and the target comes after that answer. Nothing else writes in Elite's folder from this module.
- `CockpitFlight`: joins the panel, the ship and one output behind the gates of ADR 021. `Watch` only reads. `Use` is the only call that can send. All steps run under one lock, so a stop falls between two of them.
- `InputDevices`, `ControlMap` and `GameModes`: the controls of a stick or throttle and their signals, every binding of the presets in use, and which modes can be live together. A model that no preset names yet has a planned key. `MapEditor.Settle` gives its changes to the real device on every read. A control whose signal was given to another control has no signal, and its changes stay planned until the pilot finds one. Both writers refuse a planned key.
- `MapEditor` and `MapCheck`: a draft is a set of slot changes without an order. The check looks at the whole result, never at one step, and offers only fixes that hold in it.
- `InputFinder`: Find by pressing. It reads one controller through its own port, which has no way to send.
- `Ports` and `WindowsPorts`: everything that touches Windows. Tests use pretend ports. `CockpitPorts.None` cannot send.

`CockpitView` edits drafts, `FlightView` leads from a saved profile to switches that work. `HotasView` edits sticks and throttles. `DeviceMap` lays out the labels and lines around a stick or throttle, and `DeviceArt` holds those drawings as paths. An X52 is one `InputDevice` whose inputs have a `DevicePart`, and the page shows one part at a time. `HotasLink` keeps the stored draft, where a plan stands for a control, and `MapEditor.Settle` works out the draft for the page, the review and the writer. `PanelArt` turns the PZ55's measurements and the reported positions into shapes through one small camera, and `PanelDrawing` lays them out with their labels and keys. Both kinds of key are a `PickKey`, which shows its frame only while the keyboard is used. The window reads the latest flight snapshot; it does not keep its own copy.

## Release

`build.ps1 -Publish` tests, builds and publishes a self-contained x64 package. Runtime/native extraction is handled by .NET single-file deployment. Packaging includes runtime legal notices, documentation and a per-user install script. Application data is outside installation and source folders. Updating binaries leaves profiles and benchmark history in place.

Use GitHub CLI for source/release operations. Release notes should identify checks actually completed and distinguish telemetry validation from an in-game benchmark. Do not commit user snapshots, game definitions, audit reports, captures, local paths/settings or credentials.
