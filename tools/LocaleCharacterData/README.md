# Pinned locale character data

See [immutable profiles](../../doc/LOCALE-PROFILES.md) for APIs, source pins,
generation, independent qualification and package scope.
The [locale HOWTO](../../doc/HOWTO-LOCALES.md#generate-character-data)
lists the inputs, dataset choices and compatibility checks for a new locale.

`run.sh SOURCE OUTPUT` validates the pinned locale input inventory, compiles
private locales and emits native raw/component streams. `Program.cs` produces
three immutable datasets plus `character-data.json`; it does not reference the
managed library. `test.sh` checks corruption/environment rejection and exact
reproduction. Native streams and executables stay in temporary directories.
