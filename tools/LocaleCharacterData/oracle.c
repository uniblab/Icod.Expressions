/* Generate independent scalar and case-component references from the pinned
   locale. Maintenance only; no native code is used by the managed assembly. */
#define _GNU_SOURCE 1
#include <gnu/libc-version.h>
#include <langinfo.h>
#include <locale.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wctype.h>

#define LIMIT 0x110000
static uint32_t masks[LIMIT], parents[LIMIT];
static const char *const names[] = {
    "alnum", "alpha", "blank", "cntrl", "digit", "graph", "lower", "print",
    "punct", "space", "upper", "xdigit", "combining", "combining_level3"
};
static int scalar(uint32_t value) { return value < LIMIT && !(value >= 0xd800 && value <= 0xdfff); }
static uint32_t root(uint32_t value) {
    while (parents[value] != value) { parents[value] = parents[parents[value]]; value = parents[value]; }
    return value;
}
static void join(uint32_t left, uint32_t right) {
    left = root(left); right = root(right);
    if (left < right) { parents[right] = left; }
    else { parents[left] = right; }
}
static int word(FILE *output, uint32_t value) {
    unsigned char bytes[4] = {value & 255, (value >> 8) & 255, (value >> 16) & 255, (value >> 24) & 255};
    return fwrite(bytes, 1, 4, output) == 4;
}
int main(int argc, char **argv) {
    if (argc != 4 || strcmp(gnu_get_libc_version(), "2.41") || !setlocale(LC_ALL, "C")
        || !setlocale(LC_CTYPE, argv[1])
        || (strcmp(argv[1], "C") && strcmp(nl_langinfo(CODESET), "UTF-8"))) {
        fputs("Expected glibc 2.41 and an explicit C or pinned private UTF-8 locale.\n", stderr); return 2;
    }
    FILE *raw = fopen(argv[2], "wb"), *closure = fopen(argv[3], "wb");
    if (!raw || !closure) { return 2; }
    wctype_t types[14];
    for (size_t i = 0; i < 14; i++) { types[i] = wctype(names[i]); }
    for (uint32_t value = 0; value < LIMIT; value++) { parents[value] = value; }
    for (uint32_t value = 0; value < LIMIT; value++) {
        if (!scalar(value)) { continue; }
        uint32_t upper = towupper(value), lower = towlower(value);
        if (!scalar(upper) || !scalar(lower)) { return 3; }
        for (size_t i = 0; i < 14; i++) {
            if (types[i] && iswctype(value, types[i])) { masks[value] |= (uint32_t)1 << i; }
        }
        join(value, upper); join(value, lower);
        if (!word(raw, masks[value]) || !word(raw, upper) || !word(raw, lower)) { return 3; }
    }
    for (uint32_t value = 0; value < LIMIT; value++) {
        if (!scalar(value)) { continue; }
        uint32_t key = root(value);
        unsigned char bytes[5] = {masks[value] & 255, (masks[value] >> 8) & 255, key & 255, (key >> 8) & 255, (key >> 16) & 255};
        if (fwrite(bytes, 1, 5, closure) != 5) { return 3; }
    }
    if (fclose(raw) || fclose(closure)) { return 3; }
    return 0;
}
