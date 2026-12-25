# Reporting a security issue

Please avoid putting private screenshots, clipboard content, system dumps, credentials or details of an unpatched issue in a public thread.

If the hosting repository offers private vulnerability reporting, use its **Security** tab to contact the maintainers. Otherwise, open a minimal issue requesting a private reporting channel without disclosing the sensitive details. A permanent contact has not yet been designated.

Include the affected version, Windows build, a synthetic reproduction, the expected boundary and the observed result. A minimal non-sensitive fixture is especially helpful for import, redaction and clipboard problems.

The current development target is the 1.0.x line. There is no guaranteed response time. Portable builds are unsigned and contain no automatic updater. Self-contained builds bundle a specific runtime. Rebuild with a serviced .NET SDK and runtime packs when shipping runtime fixes. Framework-dependent installations use the installed Windows Desktop Runtime.

Read [Privacy](PRIVACY.md) for details of the capture, clipboard and settings lifecycle.
