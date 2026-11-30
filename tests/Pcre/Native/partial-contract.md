# Reproducing the native partial reference

Pins are recorded in [partial-contract.json](partial-contract.json): PCRE2
7978954dbd2efc6f2196869290553cf1871b4ce6, SLJIT
de0259c7aaf36aa40cba8014f3fad3edde9307f9 and PCRE.NET 1.6.0 bridge source
09639d45d4c03a8269fa2cde6edc7a7383bbc18c. The C executable uses the direct
PCRE2 API, independently of the managed native bridge.

Build the pinned checkout and its pinned SLJIT submodule outside the repository:

```sh
mkdir native-build
cd native-build
../pcre2/configure --enable-jit --enable-pcre2-16 --disable-shared --enable-static --disable-pcre2grep --disable-pcre2test
make -j4 libpcre2-8.la libpcre2-16.la
cc -O2 -std=c11 -Wall -Wextra -Werror -I src -I ../pcre2/src \
  /path/to/tests/Pcre/Native/partial-oracle.c \
  .libs/libpcre2-8.a .libs/libpcre2-16.a -o partial-oracle
```

Serialize PcreNativePartialCases.Queries() in catalog order, writing each
query.Input and one LF; generation uses .NET 8. This builds original-unit
hex input only and never asks a matcher for expected results. Run:

```sh
./partial-oracle < inputs.txt > actual.txt
cmp /path/to/tests/Pcre/Native/partial-contract.txt actual.txt
sha256sum inputs.txt actual.txt /path/to/tests/Pcre/Native/partial-oracle.c
```

Input fields, separated by |:

`id|profile|jit|compiled-defaults|call-mask|partial|pattern-hex|subject-hex|start|match-limit|depth-limit|heap-limit|compile-flags|extra-flags`

Profiles are 0=raw8, 1=UTF8, 2=raw16, 3=UTF16. Hex has two digits per byte or
four per word value, independent of host endian order; - means empty. JIT is
0/1/7; partial is 0=complete, 1=soft, 2=hard, 3=both. Policy bits retain the
existing six-bit [mapping](../PcreNativeMatchPolicy.cs). LF, Unicode BSR,
nesting 512, variable-behind 255, source 4,096 and compiled size 1MiB are
explicit context bounds. Zero native limit inputs retain native defaults.

Output fields are the six query-key fields followed by:

`kind|native-code|compile-offset|range|completed-captures|mark-hex|declared-capture-count`

M/P/N/X/E and defined data are specified in the
[contract](../../../doc/PCRE-NATIVE-PARTIAL-CONTRACT.md). Compile offsets are
valid only for E. Undefined capture slots and error marks are never printed.
JIT machine-code sizes are excluded. The protocol and oracle resources pin LF
checkout; a forced core.autocrlf=true checkout preserves their accepted hashes.
The accepted 19,808 lines and the
manifest fingerprints require explicit review; CI does not regenerate them.
The test dependency's width-8/16 exports reproduce these records on the
qualified 64-bit native hosts. PR validation uses Linux x64/.NET 8.
