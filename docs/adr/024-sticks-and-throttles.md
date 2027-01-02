# 024 — Sticks and throttles in Cockpit

Status: Proposed, 2027-01-01. Accepted when this change is merged. Builds on ADR 021. It
adds to the section "Writing to Elite's bindings" there and changes none of its promises.

A pilot who swaps a stick or a throttle has to find every action again in Elite's list,
one line at a time, and cannot see which physical control a number stands for.

## Decision

- Add the X56 stick and the X52, throttle and stick, beside the PZ55. The first page shows the whole
  device with a line from every control to what it does in Elite. Select a label or the
  control itself to see every mode and to change it, or find an action to see its control.
- These devices talk to Elite directly. The console reads and edits Elite's own bindings
  and sends nothing for them. It works with nothing plugged in and does not say whether
  something is.
- Name an input by its device and its signal, never by the number alone. An index that the
  preset does not give is never filled in. If the preset names two sticks of one kind, the
  pilot says which one is meant.
- A preset can have a controller under its name or under its raw ID. The console does not
  decide whether both are the same one. Only the same name with the same number is. Anything
  that merely could be the same is asked about or refused, and never rewritten or cleared.
- To Elite an X52 stick and throttle are one device, and so they are here: one entry in the
  list, one identity, one plan and one history. Only the page shows them as two parts, because
  they are two things on a desk. A control of one is never drawn on the other. The page does
  not say that the stick is there. It says how many of its controls the preset uses.
- The standard X52 and the X52 Pro number their controls differently. The model comes from
  the preset or from the pilot.
- Keep an answer on this PC first. Nothing is written until the pilot reviews all kept
  changes and writes them into a separate copy, the same copy the panel uses.

## The drawing

- Show the real device in one three-quarter view, and a close-up of the side that faces
  away. Plates with grouped controls were tried first. They did not show where a control is.
- Print what is printed on the unit, and nothing else. Words that would be too small to
  read are left out, because the label beside the control has the name.
- A line stops short of its control and crosses no other. The window tests check that in
  both sizes.
- The device is drawn as light: a dark body, one bright outline, dim lines inside. Only the
  chosen control is solid, with a soft light that ends close around it. It stands still. The text keeps the colours of ADR 007.
- The PZ55 is drawn the same way, as a whole device with its flat top, leaning face and left
  wall, turned a little to the right so that its switches stand out. A line leads from every
  switch to its action. This replaces the flat drawing of ADR 021. What the panel does
  and how a switch is set up stay as they are there.
- The whole panel comes first. Selecting a switch, the gear lever or a selector position opens
  it below the drawing, and **All controls** or Escape goes back.
- Where a switch stands is its shape, and only the panel's own report sets it. Without a report
  a rocker lies even, the selector has no pointer and the lever is dashed. The same goes for
  a selector or lever between two stops. What is being edited is a colour and never moves a
  control.
- All five words around the selector stay readable and can be selected. The knob itself is
  none of its five positions, so a press on it asks which one is meant.
- A press belongs to what is drawn at that place. A rocker stands out of the plate and leans
  over its neighbour, and that part of it is still its own.
- The X52 stick has a second view from the right, which shows both stages of the trigger and
  the pinky switch inside the guard. An arrow around the grip stands for the twist. The
  switches in the base go by the names printed beside them, T1 to T6.
- A label and its control light up together, and only the labels take the keyboard, so each
  input is one stop. The cyan frame shows only while the keyboard is used.
- A press on a control always chooses it and says what it is, also when nothing is known about
  what it does. Not assigned, not known and not in this preset are three different things.

## Before the device is there

A model of the catalogue can be set up in full while it is not plugged in, and before the
preset or Elite's own list names it.

- Such a plan is kept by model and control, with no name of a device. It can be changed,
  checked for conflicts, kept as a version and undone like any other.
- The two X52 models number their buttons differently, so each has a plan of its own. Both
  plans are taken over when a preset names both, whichever one the page shows.
- It is never written. Elite drops a whole preset with a name it does not know. One planned
  change holds back the whole copy, because taking an action off its old place can belong to it.
- Once the preset names the device, the plan belongs to it, in whichever order things were
  plugged in. If there are two of one kind, the console asks once, and the answer can be
  changed. Taking a plan over writes, applies and sends nothing.
- What is stored stays a plan for a control. The page, the review and the copy work it out for
  the device that is there. So the plan still follows when the pilot finds out later which
  signal a control really sends, also after a version was kept or something else was changed.
- Saying that a signal belongs to another control takes it from the one that had it. What was
  planned there waits without a number. It is named and not written until its own signal is
  known.
- A change made for a controller with a number is for that one. If the preset names only
  another one of the same kind later, the change waits, blocks the copy and says so. The pilot
  can use it for the other one with one press.
- When a slot was changed in Elite meanwhile, the pilot looks at it again.
- Binding a new device in Elite often makes a new preset. The plan can follow there on request.
  A slot that holds something else there stays as it is and is named, and so is an action the
  new preset does not have. An action is not taken off its control when the change that needed
  the room stays behind.

## One page, one controller

- The drawing, the words and every edit are about the same controller. When a preset names
  several, the page says which one it shows. An action on another one is not opened on this
  drawing: the page says where it is and offers to show that controller.
- An unfinished answer is about a control and about what stood in a slot. It goes along when
  the control gets another signal. It closes, and says so, when the control has no known
  signal any more, when something else is in the slot it names by then, when the preset no
  longer has its controller, or when another setup is on the page. When only its effect
  became another one, the page says that and shows it again before anything is kept.
- Elite can turn to another preset while something is being done. A move that waits for its
  place, the review and a typed name for the copy were meant for the preset before, so they
  end and the page says so. Open answers wait with their preset.

## When two things meet

The whole result is checked after every choice and again on the finished file, so the
order of changes does not matter.

- A conflict is one input that would do two things in modes that can be live together. The
  same number on two devices is not one. Neither is a second way to reach an action, or one
  input used in the ship and in the SRV.
- Both sides are named with control, action and mode. The pilot can take the other action
  off, swap the two, leave one where it is, pick something else or cancel.
- An occupied slot is replaced only when the pilot picks it. A conflict the preset already
  had is shown and not blocked.
- A change that takes away or doubles what a switch of the applied panel profile sends is
  a conflict too.
- When the console took an action off a control to make room for another one, and that one
  no longer wants the control, the first action gets it back. What the pilot took off stays off.
- Where it is not known whether Elite keeps two modes apart, the page says so and asks the
  pilot to try it in Elite.

## Moving to another device

The point of the page for a pilot with a new stick is not to start from nothing. Move takes
everything one input does, in all its modes, and each line can stay behind. For two known
devices the console offers controls with the same role, all at once. Before anything moves
it says how many match, which have no match, what the throttle keeps and what clashes. The
pilot then places the unmatched ones, each with one choice for all its modes. An action is
never handed back to a stick that may be gone. Modifiers, long press, hold or toggle,
inversion and deadzone stay as they are.

## Find by pressing

Some buttons are hard to teach to Elite. On request the console listens to the one
controller on screen, lights up the control that was pressed and shows three separate
facts: what Windows reported, what the preset says, and that Elite's side is unknown. It
opens one controller at a time, for reading only. It listens to no mouse and no keyboard, writes
nothing, changes no driver setting, and stops when the page closes, when another preset or
controller is on it, or after two minutes.

## Where the numbers come from

The layout follows the manufacturer's manuals for the
[X56](https://www.logitech.com/assets/65324/3/x56-hotas.pdf) and the
[X52 Pro](https://www.logitech.com/assets/65327/x52-professional-hotas.pdf) and the
[X52](https://www.logitech.com/assets/65328/x52-hotas.pdf). The drawings
are our own. Numbers were compared across the
[Sporty's X56 button list](https://www.sportys.com/media/pdf/buttonconfig.pdf),
[EDRefCard](https://github.com/Imagix/EDRefCard),
[libx52](https://github.com/nirenjan/libx52) and
[h4r_x52_joyext](https://hacks4ros.github.io/h4r_x52_joyext/doc/doxygen/d3/d14/x52_general.html).
Two of these count from 0 and Elite counts from 1. A number that only one source gives, or
that two give differently, is marked as not certain. The pilot can press it, and say which
control a signal belongs to.

## Limits

- No number has been checked on real hardware yet. Neither has the reading of these
  controllers, which is tested with pretend devices only.
- The buttons under the X52 display, and any button above 32, are not certain. On the standard
  X52 that also goes for the hat and the mode ring of the stick.
- How Elite treats a button that is also part of a chord is not proven, so that is a note
  and not a conflict.
- Inversion and deadzone are shown and kept. They are changed in Elite.
- A preset with a part the console cannot read, or with one action written twice, is shown as
  far as it can be read. The page says so, and a change that would need the rest is not written.
- If Elite does not name a controller in its own list, no binding for it is written. Elite
  refuses a whole preset that names an unknown one.
