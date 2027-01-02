# 2.0.0-rc.1 — Cockpit, sticks and throttles, history (prerelease)

The first release candidate of Elite Console 2.0.

- **Cockpit** sets up the PZ55 switch panel, an X56 stick and an X52 or X52 Pro with its stick
  and throttle. Each device is drawn, and every control says what it does in Elite.
- A device can be set up before it is plugged in. Its plan waits until Elite's preset names it.
- Changes are checked for conflicts and written only into a separate copy of the bindings
  preset. The preset Elite uses is never changed, and the pilot chooses the copy in Elite.
- **Find by pressing** shows which control sends a signal. It only reads the controller.
- **Undo, redo and history** for graphics presets, switch profiles and stick setups.
- A dashboard, a next-flight line and the Play typeface.
- The status bar shows the whole version, with the prerelease part.

Existing presets, profiles and settings are read as they are. The program file, install folder
and data folder keep their names.

Not tested yet: a real controller, panel, headset or Elite itself reading a written copy. The
button numbers of the standard X52 and a few switches of its stick are partly inferred, and the
page says so where it matters. The executable is not code-signed.

Known limit: when a binding changes in Elite after a change was kept here, a control can look
free although it still has its binding. The review and the write refuse that change, so no
binding is lost. Take the change back, or make it again.
