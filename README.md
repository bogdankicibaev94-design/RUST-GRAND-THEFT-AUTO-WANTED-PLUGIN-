# Berries Studio

Berries Studio is a Windows 11 x64 desktop 3D editor prototype built with C# and .NET 8 Windows Forms.

## Current development branch

The project is isolated on the `berries-studio` branch. The repository's `main` branch is not changed.

## Version 0.1.1

- Fixes the startup crash caused by assigning `Keys.F` directly to `ToolStripMenuItem.ShortcutKeys`; the command now uses `Ctrl+F`.
- Adds crash logging to `%LOCALAPPDATA%\BerriesStudio\Logs\crash.log` and a visible startup error dialog.
- Keeps the original version 0.1.0 project features and formats.

## Source of truth and install

The versioned source package is stored as Base64 fragments under `source_archive/`. `InstallManifest.json` contains the SHA256 of the reconstructed ZIP. The PowerShell installer resolves the branch head, pins all downloads to that commit, verifies the source archive, builds a self-contained EXE with .NET 8, backs up an existing installation, and runs a startup smoke test.

GitHub Actions also builds the Windows x64 EXE and publishes it as a workflow artifact.
