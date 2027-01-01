# 022 — Play typeface and the app icon in the header

Status: Proposed, 2026-12-31. Accepted when this change is merged. Supersedes the
sentence "Keep Segoe UI for dependable Windows scaling" in ADR 007. The rest of ADR 007
stands.

Pilots read this app beside the game, and Segoe UI made it look like a system settings
page. Three directions were compared on the same running screen. A wide squared face came
closest to the game and took too much room in the header, titles and small labels.

- Use Play Regular for the whole app, at its natural width and spacing. It is squared
  like the game's interface and covers Latin and Cyrillic, so Russian preset and profile
  names need no second face.
- Use one weight. Size, capitals and colour carry the hierarchy. Capitals are for the
  app name, the module tabs, the switch labels and the leading tile. Questions, names and
  longer text keep mixed case.
- Show quiet labels in a dim amber instead of grey, with at least 4.5:1 contrast.
- Show the existing app icon, unchanged, at 24 units before the name.
- Embed the unmodified font in the program with its SIL Open Font License. Nothing is
  installed. Segoe UI stays as the fallback for signs Play does not have.
- Keep Consolas where characters must line up: XML paths, the XML editor and the plain
  text review.

Windows draws its own message boxes, so those keep the system font.
