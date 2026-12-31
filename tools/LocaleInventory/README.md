# Locale reference inventory

This tool inventories the sources and native behavior of the language
profiles independently of the managed matcher. Start with the
[locale HOWTO](../../doc/HOWTO-LOCALES.md) when extending the catalog.

See the [inventory record](../../doc/LOCALE-DATA-INVENTORY.md) for source pins,
data/notice provenance, result formats, native build boundaries and commands.
The [reference files](reference/source-inventory.json) record source identity;
`reference/elements.tsv` lists declarations and `reference/native-capabilities.json`
records separate glibc/included-Gnulib observations.

`run.sh` builds private locales and both native oracles, records observations,
then runs the rejection checks in `test.sh`. `UNICODE-LICENSE.txt` preserves
the notice from the pinned Unicode inputs. Neither upstream generators nor
native binaries are distributed in the NuGet package.
