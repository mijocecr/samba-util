# Contributing to SAMBA-Util

Thanks for your interest in improving SAMBA-Util. Bug reports, feature
suggestions and pull requests are welcome.

## Before you start

- Search existing issues to avoid duplicates.
- For large changes, open an issue first so the approach can be discussed.
- Test destructive operations against a disposable Samba server or a backup of
  your configuration. Do not experiment on a production `smb.conf`.

## Development setup

Requirements:

- .NET 10 SDK
- Samba (`smbd`, `smbclient`, `testparm`, `smbpasswd`)
- A Linux desktop session for the GUI

Build and test:

```bash
dotnet build SAMBA-Util.sln -c Release
dotnet test SAMBA-Util.sln -c Release
```

Run from source:

```bash
dotnet run
```

When no graphical session is available the application opens its numbered CLI.

## Pull requests

- Keep changes focused and explain the motivation in the description.
- Add or update tests when behavior changes.
- Make sure the build has no warnings and all tests pass.
- Follow the existing code style and keep user-facing text in English.
- Update `README.md` and `CHANGELOG.md` when a change is user-visible.

## Commit messages

Use short, imperative English subjects, for example:

```
Keep share names with spaces intact in SMB URLs
```

## Packaging

Release builds are produced with `scripts/build-release.sh`. The generated
`SAMBA-Util.tar.gz` is the source used by the AUR `samba-util-bin` package, so it
must keep `samba-util.desktop` and `samba-util.png` at its root.
