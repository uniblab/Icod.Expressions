# Locale collation data generator

Maintenance-only C# extractor of the exact pinned glibc 2.41 compiled
LC_COLLATE format. See [collation and bracket parsing](../../doc/LOCALE-COLLATION.md)
for data semantics, native probes, provenance, storage format and reproduction.
The wrapper verifies input inventories, builds private locale categories,
generates immutable managed resources and checks independent native BRE/ERE
observations. It does not ship a native library or provide a general-purpose
locale loader.

See the [locale HOWTO](../../doc/HOWTO-LOCALES.md#generate-collation-data)
before extending the compiled inventory or sharing an existing resource.
