# 021 — Cockpit module: panel switches for Elite

Status: Proposed, 2026-12-31. Accepted when this change is merged.

A pilot with a Logitech / Saitek switch panel (PZ55) needs an external mapper to use it in
Elite. A mapper sends a key on every flip. It does not know what the ship is doing, so a
switch and the ship drift apart, and a toggle can go the wrong way.

## Decision

- Add Cockpit between Graphics and Performance. It works without the panel, without vJoy
  and without Elite's files. The panel is one device type; profiles, storage and the
  flight code do not name it.
- Ask one question at a time: what should it do, like this, try it, keep it. Every switch
  keeps its own draft. Reset drops that draft only.
- Lay the steps out as tiles. A filled tile is something to press, an outlined box only
  informs, and one amber tile leads on. ADR 023 uses the same tile on the dashboard. Colours
  follow ADR 007, the typeface ADR 022.
- A switch has a fixed direction: up is on, and the gear lever is on when it is down.
  There is no invert option.
- Offer three ways to press. "Only when needed" follows what the ship reports and presses
  only when the switch and the ship differ. It exists for eight ship actions in the public
  journal manual. "On every flip" presses once. "While it is up" holds.
- Send either one joystick button through the pilot's own vJoy installation or one key or
  chord. Never both, and never one in place of the other. A joystick button belongs to a
  game action, so it stays the same in every profile and on every switch.
- Read actions from the ship preset Elite uses now. Without it, offer a short list of
  common ship actions and say so. Vehicle and on foot actions are not offered.
- Saving, applying and turning the switches on are three separate steps. The switches are
  off at every start.

## Writing to Elite's bindings

This is separate from the graphics transactions of ADR 014 and ADR 015 and has its own
history folder. The app writes one kind of preset: a copy of the active one under a new
name, in Elite's own Bindings folder. It fills the secondary slot of the chosen actions.
Primary slots, all other XML, the pilot's presets and the start-preset file stay as they
are. Elite uses the copy only when the pilot selects it there.

A preset Elite is set to use is never written, replaced or undone, not even our own copy.
A later change goes into the next copy, which starts from the one in use. Replacing a
secondary needs a tick, and the tick belongs to that exact slot, source and copy.

A copy gets new buttons for one vJoy device only: the one that is ready, or the one all
saved buttons of the profile belong to. A button saved on another device is named and not
written. If vJoy is away and the saved buttons disagree, nothing is written.

Every route an earlier write gave is a promise. This covers the copy being updated and the
copy Elite uses now, if this app wrote it. Before a write the app builds the whole copy in
memory, reads it back and asks about every promise what a flight would ask. Each one is
kept, or two actions share a key or button and nothing is written, or it is gone and named
before the write. The copy waits while the switches are on.

Elite must be closed. The write checks the source and the pilot's choice again, refuses
linked paths, names in use and copies that someone else changed or wrote since the
review. The latest write can be undone while its copy is unchanged and not in use. One
lock file in the Bindings folder, the same kind as in ADR 015, keeps two data folders
from writing at once and points to an unfinished write. A temporary file stands beside
the copy during a write. After a crash the next look at the setup page settles the write
and removes it.

## Before a key or button is sent

All of these must hold at that moment: exactly one panel, a first report since the
switches were turned on, no known mapper and no second console running, the exact key or
button on that action in the active preset, the pilot's own confirmation for that
preset, a free vJoy device for joystick buttons, the expected Elite process in front for
half a second, a journal session in the main ship with no panel or map open, a ship
report no older than 15 seconds, no other key held for keyboard output, and a window of
this app that answered within the last two seconds, so that Stop can be pressed. Focus,
held keys, the ship, its open panels and the age of the report are asked again in the last
step, all within 25 milliseconds. The window's last answer and the permission of Stop are
checked there too.

Losing focus, the session, the report or a free keyboard pauses. So does a ship file
that cannot be read, and a window that does not answer. Anything else stops, and the
pilot turns the switches on again. A movement read before the switches were on, while
waiting, or more than half a second ago is dropped and never sent later. One flip gives
at most one press. No answer within five seconds is reported and not retried. Unknown is
shown as unknown, never as off.

After Stop no new press starts. Every exit path releases what is held. A key or button
that did not come up is named, blocks the next start and can be released again. Stop is
on every screen until everything is up. Until then the paths cannot be changed, and closing
the app asks first.

## Limits

- Windows cannot tie a key press to a window. Focus and held keys are checked right before
  the press, and a change in that instant can still send the key elsewhere or mix with
  another key. Other mappers, the bindings and the game process are checked within half a
  second before it.
- If Windows changes the time, the switches wait for the next ship report. After a change
  back, they can stay paused until Elite is restarted.
- If a driver hangs, the app says that Cockpit is not answering and sends nothing new. A key
  that is already down stays down until the driver answers.
- A press already handed to Windows when Stop arrives may still finish. Its release follows.
- If this app's window stops answering, a switch moved in the next two seconds can still send.
- The panel gives no time with its reports. Windows holds them for the app, so if the app
  reads one late, an older flip can look new.
- With Elite in front, Stop is out of sight. Going to it pauses the switches first.
- The check for other held keys covers the keyboard, not mouse buttons. A key conflict is
  checked in the ship and general bindings. Actions the app does not know count as
  conflicts.
- vJoy devices with more than 32 buttons are refused, because only 32 can be read back.
- If the app is killed during a press, a key can stay down until it is pressed by hand.
- How Elite numbers a first vJoy device is assumed when the preset has no vJoy binding.
  The app says so and asks the pilot to check.
- The panel, vJoy, keyboard, focus and headset code is covered by tests with pretend
  devices only. It has not been verified in the game. The 15 second limit may pause a
  quiet flight if Elite does not rewrite its status file.
- The gear lights are drawn and not driven.
- vJoy is optional. The app does not include, install or configure it.
