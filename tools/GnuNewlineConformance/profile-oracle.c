#define _GNU_SOURCE 1
#ifdef HAVE_CONFIG_H
# include <config.h>
#endif
#include <errno.h>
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
static char *decode_n(const char *hex, size_t count, size_t *length) {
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
static char *decode(const char *hex, size_t *length) {
    return decode_n(hex, strlen(hex), length);
}

static int observe(struct re_pattern_buffer *compiled, const char *input, regoff_t size,
                   regoff_t first, regoff_t range, struct re_registers *registers) {
    regoff_t start = re_search(compiled, input, size, first, range, registers);
    if (start == -1) { puts("no-match"); return 0; }
    if (start < 0) { return 3; }
    if (!registers) {
        regoff_t length = re_match(compiled, input, size, start, NULL);
        if (length < 0) { return 3; }
        printf("%jd,%jd\n", (intmax_t)start, (intmax_t)(start + length));
    } else {
        if (!registers->start || !registers->end || registers->num_regs <= compiled->re_nsub) { return 3; }
        for (size_t index = 0; index <= compiled->re_nsub; index++) {
            printf("%s%jd,%jd", index ? ";" : "", (intmax_t)registers->start[index], (intmax_t)registers->end[index]);
        }
        puts("");
    }
    return 0;
}

int main(int argc, char **argv) {
    if (!setlocale(LC_ALL, "C")) { return 2; }
    if (argc == 2 && !strcmp(argv[1], "--describe")) {
        for (size_t index = 0; index < sizeof(profiles) / sizeof(profiles[0]); index++) {
            printf("%s %jx\n", profiles[index].name, (uintmax_t)profiles[index].syntax);
        }
        return 0;
    }
    int all_starts = argc == 8 && !strcmp(argv[7], "--all-starts");
    int execution_matrix = argc == 8 && !strcmp(argv[7], "--execution-matrix");
    int subjects = argc == 8 && !strcmp(argv[7], "--subjects");
    int byte_domain = argc == 9 && !strcmp(argv[8], "--byte-domain");
    if (argc != 7 && argc != 9 && !all_starts && !execution_matrix && !subjects) { return 2; }
    for (int index = 2; index <= 4; index++) {
        if (strcmp(argv[index], "0") && strcmp(argv[index], "1")) { return 2; }
    }
    size_t selected = 0;
    while (selected < sizeof(profiles) / sizeof(profiles[0]) && strcmp(argv[1], profiles[selected].name)) { selected++; }
    if (selected == sizeof(profiles) / sizeof(profiles[0])) { return 2; }
    size_t pattern_length, input_length;
    char *pattern = decode(argv[5], &pattern_length);
    char *input = decode(execution_matrix || subjects ? "" : argv[6], &input_length);
    if (!pattern || !input) { free(pattern); free(input); return 2; }
    /* One fixed-length template, observed for every byte value. Selector zero
       retains a literal, one inserts the value, and two inserts value XOR 0x20. */
    size_t selectors_length = 0;
    char *selectors = byte_domain ? decode(argv[7], &selectors_length) : NULL;
    if (byte_domain) {
        int valid = selectors && selectors_length == input_length && input_length > 0;
        for (size_t index = 0; valid && index < selectors_length; index++) {
            valid = (unsigned char)selectors[index] <= 2;
        }
        if (!valid) { free(selectors); free(pattern); free(input); return 2; }
    }
    regoff_t first = 0;
    regoff_t range = (regoff_t)input_length;
    if (argc == 9 && !byte_domain) {
        char *end;
        errno = 0;
        uintmax_t offset = strtoumax(argv[7], &end, 10);
        if (argv[7][0] < '0' || argv[7][0] > '9' || *end || errno || offset > input_length
            || (strcmp(argv[8], "0") && strcmp(argv[8], "1"))) {
            free(pattern); free(input); return 2;
        }
        first = (regoff_t)offset;
        range = argv[8][0] == '1' ? 0 : range - first;
    }
    reg_syntax_t syntax = profiles[selected].syntax;
    if (atoi(argv[3])) { syntax |= RE_ICASE; }
    if (atoi(argv[4])) { syntax |= RE_NO_SUB; }
    re_set_syntax(syntax);
    struct re_pattern_buffer compiled = {0};
    const char *error = re_compile_pattern(pattern, pattern_length, &compiled);
    free(pattern);
    if (error) { puts("compile-error"); regfree(&compiled); free(selectors); free(input); return 0; }
    compiled.newline_anchor = atoi(argv[2]);
    int suppressed = atoi(argv[4]);
    if (!!compiled.no_sub != !!suppressed) { regfree(&compiled); free(selectors); free(input); return 3; }
    struct re_registers registers = {0};
    struct re_registers *output = suppressed ? NULL : &registers;
    regoff_t size = (regoff_t)input_length;
    int result = 0;
    if (execution_matrix || subjects) {
        /* Comma-separated hex subjects, including empty ones. Each search keeps
           the complete subject. Flags, start and exact/forward order are fixed. */
        const char *cursor = argv[6];
        do {
            const char *end = strchr(cursor, ',');
            size_t length;
            char *subject = decode_n(cursor, end ? (size_t)(end - cursor) : strlen(cursor), &length);
            if (!subject) { result = 2; break; }
            if (subjects) {
                result = observe(&compiled, subject, (regoff_t)length, 0, (regoff_t)length, output);
            }
            for (int flags = 0; execution_matrix && flags < 4 && result == 0; flags++) {
                compiled.not_bol = !!(flags & 1);
                compiled.not_eol = !!(flags & 2);
                for (size_t offset = 0; offset <= length && result == 0; offset++) {
                    result = observe(&compiled, subject, (regoff_t)length, (regoff_t)offset, (regoff_t)(length - offset), output);
                    if (result == 0) { result = observe(&compiled, subject, (regoff_t)length, (regoff_t)offset, 0, output); }
                }
            }
            free(subject);
            cursor = end ? end + 1 : NULL;
        } while (cursor && result == 0);
    } else if (byte_domain) {
        for (int value = 0; value < 256 && result == 0; value++) {
            for (size_t index = 0; index < input_length; index++) {
                if (selectors[index] == 1) { input[index] = (char)value; }
                if (selectors[index] == 2) { input[index] = (char)(value ^ 0x20); }
            }
            result = observe(&compiled, input, size, 0, 0, output);
        }
    } else if (all_starts) {
        /* Keep the original subject for every start. A zero range tests just that position. */
        for (size_t offset = 0; offset <= input_length && result == 0; offset++) {
            first = (regoff_t)offset;
            result = observe(&compiled, input, size, first, size - first, output);
            if (result == 0) { result = observe(&compiled, input, size, first, 0, output); }
        }
    } else {
        result = observe(&compiled, input, size, first, range, output);
    }
    free(registers.start); free(registers.end); regfree(&compiled); free(selectors); free(input);
    return result;
}
