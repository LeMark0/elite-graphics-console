# 025 — Undo and version history

Status: Proposed, 2027-01-01. Accepted when this change is merged. Builds on ADRs 001, 006,
009, 021 and 024.

Trying a setting or moving a whole stick should not feel like a risk. Graphics presets had
revisions, but only as a list to open one from. Switch profiles and stick setups had
nothing: a save replaced what was there.

## Decision

Every editor has the same three buttons in its header: undo, redo and **History**.

**Undo and redo** take back one thing the pilot did. They work on the document on screen,
which is a graphics preset, a switch profile or a stick and throttle setup.

- A step is whole. Moving eight controls with all their modes, with the conflict that was
  settled on the way, goes back with one press. The button names the step.
- A step holds the state before and after, not a list of changes to replay. If the document
  is no longer in that state, or other values were saved under it by another copy of the
  console, the step is not offered. Nothing is ever replayed onto something else.
- Undo goes on past a save. It makes the earlier values an unsaved change again and removes
  no version.
- A selection, a search, a refresh, a cancelled question and a value that did not change are
  not steps. A new edit ends redo. Steps are kept until the console closes.
- Saying which control sends a signal is not a step. The steps stay, and the plans in them go
  to the new number with their controls.
- `Ctrl+Z` and `Ctrl+Y` (also `Ctrl+Shift+Z`) do the same. A text field takes back its own
  text first. The keys do nothing on the dashboard, on the flight page, in Performance, on
  read-only pages or in the box that waits for a key to bind.

**History** lists the saved versions of that document. Any two can be compared, and so can
what is there now and not saved yet.

- A version is made on purpose: by saving a preset or a profile, by keeping a stick setup
  as a version, or when a copy for Elite is written. Single keystrokes make none, and
  neither do two saves of the same content.
- **Restore** makes a new version with the old content. Later versions stay. Work that was
  not saved is asked about first, or set aside as a version, and undo brings it back.
- **Copy** makes a new document with a history of its own. A stick setup copied this way
  gives a preset a second setup, and the list on the left switches between them.
- **Removed** holds what was deleted, with all its versions, and brings it back. That is why
  deleting no longer ends a profile's history. There is no command that destroys versions.

## What it never does

History stays inside the console. Undo, redo, restore, copy, remove and bring back write
nothing into Elite's folders, apply nothing, confirm nothing and send nothing. The switches
use their applied copy, so a restore during a flight changes nothing in it. Apply and
writing a copy keep every check they had, with the same review of before and after.

Protected baselines and presets from before a migration cannot be restored into, only
copied. Recorded runs stay with the version they were made with.

## Storage

- Graphics revisions are stored as before. A restore is a normal revision that says where
  it came from. The newest is the one with the highest number, so a clock that was set back
  changes nothing. Two windows that save at once take turns.
- Versions of profiles and setups are files of their own in `cockpit/history`. Each is written
  as pending and counts only when the profile itself is saved. No version file is overwritten.
- When the console was cut off while saving and an older version then saved the same profile,
  nothing shows any more whether the cut off one was ever saved. It stays in the list with just
  those words, and can be compared, restored and copied.
- A setup's versions hold what the pilot planned for a control, not the number it has today.
  Two that press the same button today can still differ, and then the window says how.
- When an older version may have saved the same content itself, the list does not say that it was
  a restore or a copy.
- A removed profile moves to `cockpit/removed` in one step. Its versions stay in place.
- An older console sees neither folder and harms neither. If it saves a profile, that
  number is missing in the list. Nothing is made up for it, or for the time before history.
- A damaged version is named and left as it is. The others can still be used, and the rest of
  the library opens.

## Limits

- Notes and the name of a document are not steps. Renaming makes no version.
- Steps do not survive a restart. Versions do.
- A stick setup belongs to one Elite preset. Once Elite uses the written copy, that copy has a
  setup of its own. The earlier one is there again whenever Elite uses its preset.
- Version 1.9.5 does not wait its turn. Do not save graphics presets in an old and a new console
  at the same time.
- Versions are not thinned out. They are small text files, and the data folder can be
  backed up as a whole.
