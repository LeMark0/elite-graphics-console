# 019 — Elite Console v2 Cockpit feasibility and UX review

Status: Accepted for project naming, spike scope and sketch review. Proposed for
production architecture. Recorded 2026-12-29.

## Context

Elite Console v2 will extend the existing Elite Graphics Console into a modular
Elite Dangerous companion with Graphics, Performance and Cockpit. The Cockpit
goal is to replace the external panel mapper for Elite, simplify switch setup,
preserve existing primary bindings and support tactile operation in VR.

The current repository, released application and per-user data directory keep
their existing names during discovery. The spike uses the existing .NET 10,
Windows x64 and WPF baseline and carries forward the terminal visual system
in [ADR 007](007-elite-terminal-visual-system.md).

## Decision

Keep the Cockpit feasibility probe as a standalone console project under
`tools/CockpitSpike`. Its read-only modes exercise panel discovery and
transitions. LED and input experiments require explicit invocation. The probe
is outside the production application's build and packaging.

Adopt sketch review as a prerequisite for implementing **each user-facing
step**. Prepare static visual frames for the normal path and recovery states,
have the user walk through and test them, revise from their feedback, and
record their acceptance before coding that step. Re-review affected steps when
a design changes. Spike review and explicit authorization are required before
production feature work.

If the bench test succeeds, prefer a modular monolith. Keep Graphics and
Performance operational when the panel is absent. Give Cockpit its own
settings, switch policies and supervised lifecycle. Reuse Elite discovery
and add shared, read-only session and binding readers as needed. Resolve
window-close and background behavior during sketch review.

Keep game and mapper configuration read-only throughout the spike. Follow
[ADR 014](014-managed-write-scope.md) for existing graphics-write boundaries
and [ADR 016](016-privacy-and-runtime-servicing.md) for public-file privacy.
Use inbox HID and input APIs. Driver installation requires explicit
justification and approval. Game injection, game-memory reads and executable
patches are outside scope.

## Consequences

Proceed to supervised physical verification. Synthetic tests establish the
decoder and proposed dispatch sequence only. Validate startup, reconnection,
LED behavior, pulse acceptance, rapid input, modifiers and focus in flat and
VR play. A production decision must account for the residual SendInput focus
race and its inability to guarantee process-confined delivery.

Treat current-session telemetry as observed state. Preserve unknown when
state is missing, stale or context cannot be established. Keep lever state
distinct from game state and any inferred transition.

See the [continuation handoff](../COCKPIT-HANDOFF.md) for evidence, commands
and the remaining work.
