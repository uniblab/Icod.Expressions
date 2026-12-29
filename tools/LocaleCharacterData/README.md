# Pinned locale character data

See [immutable profiles](../../doc/LOCALE-PROFILES.md) for APIs, source pins,
generation, independent qualification and package scope.

`run.sh SOURCE OUTPUT` validates the pinned locale input inventory, compiles
private locales and emits native raw/component streams. `Program.cs` produces
three immutable datasets plus `character-data.json`; it does not reference the
managed library. `test.sh` checks corruption/environment rejection and exact
reproduction. Native streams and executables stay in temporary directories.
