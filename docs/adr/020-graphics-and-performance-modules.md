# 020 — Graphics and Performance modules, and the next flight

Status: Proposed, 2026-12-30. Accepted when this change is merged.

The preset list showed the open preset in a strong highlight and nothing else. It did
not show which preset the game would read, which preset had unsaved edits, or that the
All, VR and Flat buttons could swap the open preset. Recorded runs sat in a tab that was
not linked to the settings they measured.

- Split the console into Graphics and Performance. Reopen on the last module. Changing
  module keeps the draft, a pending edit and typed run notes.
- Keep a Next flight line on every screen. It names the saved revision whose files equal
  the game files, or says that none does, and whether Elite is running. Details list the
  values and the past runs with those exact files.
- Show the game files as a read-only view beside the presets. Opening it leaves the
  editor alone. Edit a copy opens the unsaved workspace of ADR 005.
- Use one word per fact in the preset list. The highlight is the open preset. Applied is
  byte equality with the game files. The line under the name holds unfinished work:
  Unsaved changes, or Newer save not applied.
- A filter changes the list only. It never changes the editor.
- Add a Game files column to the settings table of ADR 008 and ADR 012. Descriptions stay
  in the inspector.
- Link runs to settings through the file hashes saved with each run, never by name.
  Show the latest finished run per scenario. "Not run", "No GPU samples", a telemetry
  check without Elite and a measured zero are four different results.
- Show FPS only from an imported flat-screen PresentMon file. A VR run shows whole-GPU
  memory and the pilot's own notes, quoted and not parsed. Headset FPS is not measured.
- Compare two tested sets of files at a time, chosen in a list over each column. The second
  column prefers the same mode as the first, because VR and flat figures do not compare.
- A new recording is linked to the saved revision that equals the game files, because the
  preset list is not visible in Performance. If several presets have those files, the open
  one is linked, then the last applied, and the others are named. With no match, capture is
  off. The game journal is not read, and a match does not prove what Elite has loaded.
- Call the app Elite Console on screen. The program file, install folder, shortcut, data
  folder and release names stay as they are, so updates keep working.

Save and Apply keep their separate reviews (ADR 013, ADR 017). The apply review also
lists past runs for both sides. There is still one draft at a time, with the leave dialog
of ADR 009. The write scope, transactions and file formats are unchanged. settings.json
gains two optional fields, LastModule and LastAppliedRevisionId. Version 1.9.5 ignores
them and drops them on its next save, which only loses the remembered module and the
name of the last applied preset.
