# 023 — Dashboard and what opens at the start

Status: Proposed, 2026-12-31. Accepted when this change is merged. Refines two points of
ADR 020: the Next flight details become the dashboard, and "Reopen on the last module"
becomes a choice. The rest of ADR 020 stands.

With three modules, a pilot had to open each one to learn whether anything needed
attention before a flight.

- The Next flight line opens the dashboard on every screen. So does the app name. Close
  and Escape lead back to the module that was open. It is not a step before a flight.
- Three tiles, one per module, in the order of the tabs. A tile says what is true now and
  names at most one thing to resolve, the most serious first. The settings, switches and
  runs of the next flight are listed below.
- A tile opens its module. Nothing on the dashboard applies, writes, records, starts or
  stops. Stop switches stays in the header.
- It shows only what the modules already know. It does not look for a panel, read run
  samples or the graphics card, or start a check of its own. Outside a flight, the answer
  about the panel carries the time of the last look. Files are never called what Elite uses now, and a headset run shows no frame rate.
- Waiting is never called on. A key or button that may still be down comes before
  everything else in Cockpit.
- "Open the last section on startup" is a checkbox on the dashboard, saved at once.
  Ticked, the console opens Graphics, Cockpit or Performance, whichever was open last.
  Unticked, it opens the dashboard. It starts ticked, so an update changes nothing. With
  no last section yet, the console starts on the dashboard.
- The dashboard is never stored as the last section. The switches are off at every start,
  whatever opens.

settings.json gains one optional field, OpenLastSection. Version 1.9.5 ignores it and
drops it on its next save, which returns the choice to ticked.
