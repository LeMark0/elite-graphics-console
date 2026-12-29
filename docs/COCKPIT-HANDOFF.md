# Elite Console v2 Cockpit handoff

Start with [ADR 019](adr/019-elite-console-v2-cockpit-feasibility.md). This
branch hands off discovery and an isolated proof of concept. The next milestone
is a supervised bench test with the project owner, followed by feasibility
review. The proposed module does not yet exist in the application.

## Intent

Retain Graphics and Performance and add a Cockpit module to replace the
external mapping tool for Elite. Preserve tactile use in VR and existing
primary keyboard and HOTAS bindings. Aim for one assignment per physical
switch, with secondary bindings where appropriate and conflicts surfaced
explicitly. Avoid startup inputs, stuck modifiers, and toggles driven by a
guess about game state.

## What the spike established

| Area | Evidence | Pending |
| --- | --- | --- |
| Repository | The baseline was commit `1998bfe`. The public-file check, all 68 core tests and the WPF build passed. | Optional UI and release packaging suites when implementation warrants them. |
| PZ55 | The native HID probe builds on .NET 10 x64 without NuGet dependencies. Its 20 synthetic checks cover first reports, duplicate and rapid edges, detents, gear, reconnect baseline reset and partial keyboard submission cleanup. | First report and all controls on physical hardware, unplug/replug, and LED color and channel behavior. |
| Input dispatch | An experimental single `SendInput` batch contains both downs and ups in order. The probe checks foreground executable identity, keyboard state and known competing mappers. The public probe takes the function key as an explicit parameter. | Pulse acceptance by Elite, modifier interaction, rapid counts and focus behavior in flat and VR. Windows input injection is not atomically bound to the foreground process. |
| Binding reconciliation | Read-only inspection can compare saved preset selection, action slots and normalized modifier chords against the mapper profile. The local audit found missing chords and a mismatch between an intended and a configured action. | Re-read actual selections with the owner on the target PC. Treat comments as intent and the executable mapping and binding slots as saved behavior. Verify live Controls categories and active contexts before enabling any action. |
| Telemetry | Journal events provide session and ship context. Frontier documents gear down and other cockpit flags in Status.json. Files can persist after the game exits. | Active update lag, idle behavior, freshness rules and how a gear transition appears on the target PC. |

Physical HID and keyboard delivery remain unverified. Keep the original local
report, actual profile mappings, game data,
and machine paths in the owner's workspace. Use the target PC for the bench
test, or have the owner run the steps and report results. A different account
can pick up this branch with repository access from its own checkout.

## Reproduce and continue

On Windows with the repository's pinned x64 .NET SDK:

```powershell
./build.ps1
dotnet build ./tools/CockpitSpike/CockpitSpike.csproj -c Release
$probe = './tools/CockpitSpike/bin/Release/net10.0-windows/CockpitSpike.dll'
dotnet $probe --self-test
dotnet $probe --probe
```

1. **Read-only HID.** Close the mapper before testing. Connect one PZ55 and
   verify that `--probe` reports one interface. With `--monitor`, observe a
   startup baseline, both edges of every switch, the five selector positions
   and both gear endpoints. Unplug and replug. Expect a fresh baseline
   without replay. Stop the monitor with Ctrl+C.
2. **LEDs.** With the mapper and monitor closed, run `--led-test`. Check
   upper, left and right green, all red, all amber, then dark. Record
   observations locally and distinguish device confirmation from a successful
   Windows feature write.
3. **Flat and VR input.** Use a parked ship in a normal cockpit view.
   With the physical keyboard first, prove the existing secondary
   Ctrl+Shift+function-key chord toggles ship night vision once with
   no other action. The experiment requires
   `--live-night-vision <absolute-path-to-EliteDangerous64.exe> <F1-F12>`,
   using the verified key. PITOT HEAT is the probe's test trigger, regardless
   of what that switch did under the mapper. Leave the mapper closed.
   Keep Elite foreground during emission. Check slow and rapid edges,
   startup, reconnect, process restart and a pre-held modifier or ordinary
   key. Test rejection with stable non-Elite focus. Repeat in the intended
   VR setup and stop on unexpected behavior. The single batched chord has
   no deliberate dwell. Do not attempt to exercise the focus race with
   live key emission during an active focus change.
4. **Telemetry.** Observe an in-game gear transition alongside timestamped
   Status.json updates. Record observation delay and whether travel can
   be distinguished from deployed or retracted. Repeat across a lifecycle
   transition, including game exit. Test the live read and state decision
   before driving LEDs from it. Use unknown when a current valid sample
   cannot be established.
5. **Review and sketch.** Bring the results and unresolved binding choices
   back to the owner before production work. Start with a low-fidelity
   connection and readiness sketch. Follow with the UX steps below, each
   with the owner's own walkthrough and recorded acceptance before coding.

### Sketch review checklist

| Step | A scenario for the owner to walk through |
| --- | --- |
| Enter Cockpit | Find it and return to Graphics with the panel absent. |
| Connect and enable | Distinguish detected from enabled. Recover from a competing mapper, missing game focus, or a disconnect. |
| Assign and resolve | Set up a switch once, understand a conflict with a saved Elite binding and verify the primary binding is preserved. |
| Preview and test | Preview the action and decide what to do after success, cancellation or failure. |
| Interpret desync and LEDs | Distinguish lever position, observed game state and stale or unknown telemetry. |
| Stop or resume | Find the immediate stop control and predict window close, Elite exit and VR focus behavior. |

The first module was estimated at **8.5–15.5 engineering days**, apart from
waiting for reviews or hardware. That estimate includes the bench,
headless worker hardening, read-only bindings and a gear pilot, sketch-tested
WPF work, and flat/VR acceptance. A failed input or focus gate may change
the plan.

## References

- [PZ55 input bits and LED masks](https://github.com/DCS-Skunkworks/DCSFlightpanels/blob/692c4f59b4199a9d5dff539d33ac71b8d8f678b4/src/NonVisuals/Panels/Saitek/Switches/SwitchPanelKey.cs)
- [DCSFlightpanels upstream licence](https://github.com/DCS-Skunkworks/DCSFlightpanels/blob/692c4f59b4199a9d5dff539d33ac71b8d8f678b4/LICENSE)
- [Windows SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)
- [Frontier Player Journal manual](https://hosting.zaonce.net/community/journal/v20/Journal_Manual_v20.pdf)
- [Status flag reference](https://elite-journal.readthedocs.io/en/latest/Status%20File.html)
