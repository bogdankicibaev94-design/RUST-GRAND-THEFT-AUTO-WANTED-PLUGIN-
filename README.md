# Berries — Rust server plugins

Private source repository for the custom **Berries / Red Berries** Rust server plugin collection.

- **Author metadata in plugin files:** HyperX
- **Primary language:** C#
- **Runtime:** Rust Dedicated Server + uMod/Oxide (the exact server/API build must be checked before release)
- **Default branch:** `main`

## Repository contents

The plugin source files currently live in the repository root. This is intentional for the initial baseline; paths will only be reorganized in a separate, reviewed change.

See [the plugin catalog and static audit](docs/PLUGIN_CATALOG.md) for versions, commands, persistence, cross-plugin calls, and review notes.

## Working rules

1. Treat the files in this repository as the canonical source snapshot for this project.
2. Before changing a plugin, fetch its current version from GitHub; do not rely on an old chat excerpt or an outdated local copy.
3. Check related plugins for command/API/data-format dependencies before editing.
4. Commit every accepted source change to GitHub. If a change affects multiple plugins, update all affected files in the same change set.
5. Prefer a separate branch for substantial changes; keep `main` as the stable baseline until the change is reviewed.
6. Never claim a plugin is compiled or runtime-tested unless it was actually compiled against the target Rust/uMod assemblies and tested on a server.
7. Back up live server files and data before deploying changes. GitHub source files do not replace runtime data files.

## Suggested repository layout

The current root-level source layout is preserved. New supporting material belongs in:

- `docs/` — architecture notes, dependency maps, test plans, change notes.
- `examples/` — sanitized example configuration only, if needed later.

## Do not commit

- Passwords, API keys, tokens, private webhook URLs, or server credentials.
- Live player databases, personal data, server logs, or generated runtime data.
- Compiled server binaries or unrelated Rust installation files.

Review configuration files manually before uploading them. A private repository is still an external storage location.

## License

See [LICENSE](LICENSE). All rights are reserved by the repository owner unless separate written permission is granted.
