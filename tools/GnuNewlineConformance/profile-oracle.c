#define _GNU_SOURCE 1
#ifdef HAVE_CONFIG_H
# include <config.h>
#endif
#include <inttypes.h>
#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* System glibc can retain the old zero-bit Emacs macro. Local qualification
   explicitly selects the pinned composition; included-Gnulib CI uses its macro. */
#ifndef HAVE_CONFIG_H
# undef RE_SYNTAX_EMACS
# define RE_SYNTAX_EMACS (RE_CHAR_CLASSES | RE_INTERVALS)
#endif

static const struct { const char *name; reg_syntax_t syntax; } profiles[] = {
    {"Emacs", RE_SYNTAX_EMACS}, {"Awk", RE_SYNTAX_AWK}, {"GnuAwk", RE_SYNTAX_GNU_AWK},
    {"PosixAwk", RE_SYNTAX_POSIX_AWK}, {"Grep", RE_SYNTAX_GREP}, {"Egrep", RE_SYNTAX_EGREP},
    {"PosixEgrep", RE_SYNTAX_POSIX_EGREP}, {"Ed", RE_SYNTAX_ED}, {"Sed", RE_SYNTAX_SED},
    {"PosixBasic", RE_SYNTAX_POSIX_BASIC}, {"PosixMinimalBasic", RE_SYNTAX_POSIX_MINIMAL_BASIC},
    {"PosixExtended", RE_SYNTAX_POSIX_EXTENDED}, {"PosixMinimalExtended", RE_SYNTAX_POSIX_MINIMAL_EXTENDED}
};

static int nibble(char c) {
    if (c >= '0' && c <= '9') { return c - '0'; }
    if (c >= 'a' && c <= 'f') { return c - 'a' + 10; }
    return -1;
}
static char *decode(const char *hex, size_t *length) {
    size_t count = strlen(hex);
    if (count % 2) { return NULL; }
    char *bytes = malloc(count / 2 + 1);
    if (!bytes) { return NULL; }
    for (size_t index = 0; index < count; index += 2) {
        int high = nibble(hex[index]), low = nibble(hex[index + 1]);
        if (high < 0 || low < 0) { free(bytes); return NULL; }
        bytes[index / 2] = (char)(high * 16 + low);
    }
    *length = count / 2;
    bytes[*length] = 0;
    return bytes;
}

int main(int argc, char **argv) {
    if (!setlocale(LC_ALL, "C")) { return 2; }
    if (argc == 2 && !strcmp(argv[1], "--describe")) {
        for (size_t index = 0; index < sizeof(profiles) / sizeof(profiles[0]); index++) {
            printf("%s %jx\n", profiles[index].name, (uintmax_t)profiles[index].syntax);
        }
        return 0;
    }
    if (argc != 7) { return 2; }
    for (int index = 2; index <= 4; index++) {
        if (strcmp(argv[index], "0") && strcmp(argv[index], "1")) { return 2; }
    }
    size_t selected = 0;
    while (selected < sizeof(profiles) / sizeof(profiles[0]) && strcmp(argv[1], profiles[selected].name)) { selected++; }
    if (selected == sizeof(profiles) / sizeof(profiles[0])) { return 2; }
    size_t pattern_length, input_length;
    char *pattern = decode(argv[5], &pattern_length);
    char *input = decode(argv[6], &input_length);
    if (!pattern || !input) { free(pattern); free(input); return 2; }
    reg_syntax_t syntax = profiles[selected].syntax;
    if (atoi(argv[3])) { syntax |= RE_ICASE; }
    if (atoi(argv[4])) { syntax |= RE_NO_SUB; }
    re_set_syntax(syntax);
    struct re_pattern_buffer compiled = {0};
    const char *error = re_compile_pattern(pattern, pattern_length, &compiled);
    free(pattern);
    if (error) { puts("compile-error"); regfree(&compiled); free(input); return 0; }
    compiled.newline_anchor = atoi(argv[2]);
    int suppressed = atoi(argv[4]);
    if (!!compiled.no_sub != !!suppressed) { regfree(&compiled); free(input); return 3; }
    struct re_registers registers = {0};
    regoff_t start = re_search(&compiled, input, (regoff_t)input_length, 0, (regoff_t)input_length, suppressed ? NULL : &registers);
    int result = 0;
    if (start == -1) { puts("no-match"); }
    else if (start < 0) { result = 3; }
    else if (suppressed) {
        regoff_t length = re_match(&compiled, input, (regoff_t)input_length, start, NULL);
        if (length < 0) { result = 3; }
        else { printf("%jd,%jd\n", (intmax_t)start, (intmax_t)(start + length)); }
    } else if (!registers.start || !registers.end || registers.num_regs <= compiled.re_nsub) { result = 3; }
    else {
        for (size_t index = 0; index <= compiled.re_nsub; index++) {
            printf("%s%jd,%jd", index ? ";" : "", (intmax_t)registers.start[index], (intmax_t)registers.end[index]);
        }
        puts("");
    }
    free(registers.start); free(registers.end); regfree(&compiled); free(input);
    return result;
}
