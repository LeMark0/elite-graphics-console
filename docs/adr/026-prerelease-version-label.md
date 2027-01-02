# 026 — Show the prerelease part of the version

Status: Accepted, 2027-01-02. Clarifies ADR 018, which stays in force.

ADR 018 takes the version label from the running assembly, in three parts. A release
candidate has a fourth: 2.0.0-rc.1. Without it the label would say 2.0.0, which is another
release.

- The label shows the product version of the running assembly. Build metadata after a plus
  sign is left out. Without a product version it shows the three assembly numbers, as before.
- `Directory.Build.props` stays the only place that names the version. The label, the file
  properties and the package name follow it.
- The workflow tests compare the label with the version the build was given, not with the
  assembly it came from, so a lost suffix is found.
- The program file, the install folder, the shortcut and the data folder keep their names.
