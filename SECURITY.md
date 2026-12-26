# Security and data handling

Use ordinary local folders that you trust and control. This is a desktop organizer, not a sandbox. Do not run as administrator or use it on directory trees that an untrusted process can replace during a job. The program is designed to reject reparse points and re-check paths but does not provide a filesystem-wide transaction or a guarantee against malicious races.

The program does not contain network clients, analytics, updaters or an account system. Windows Shell dialogs and any sync services already running on your computer are separate. Output and reports stay where you choose. A report can reveal filenames and system error details. Review it before sharing. CSV is intended for viewing. JSON is better for exact names and automation.

The current release is unsigned. Compare archive hashes with a trusted release source, or review and build the source. A checksum alone does not authenticate an author.

If you find a security issue, use the repository's private vulnerability reporting option if enabled. Otherwise ask the maintainer for a private contact route without posting sensitive details. Include the version and a minimal synthetic example. Avoid public paths, tokens, private file contents and personal data.
