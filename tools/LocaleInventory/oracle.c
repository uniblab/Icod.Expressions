/* Maintenance-only observations. Built separately against glibc and included
   Gnulib; neither executable nor upstream source is shipped in the package. */
#define _GNU_SOURCE 1
#ifdef HAVE_CONFIG_H
# include <config.h>
#endif
#include <errno.h>
#include <gnu/libc-version.h>
#include <langinfo.h>
#include <locale.h>
#include <regex.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wctype.h>

static const char *const classes[] = {
    "alnum", "alpha", "blank", "cntrl", "digit", "graph", "lower",
    "print", "punct", "space", "upper", "xdigit", "combining", "combining_level3"
};

static int initialize(const char *name) {
    /* Only regex-relevant categories change; diagnostics remain in C. */
    if (strcmp(gnu_get_libc_version(), "2.41") != 0
        || !setlocale(LC_ALL, "C") || !setlocale(LC_CTYPE, name)
        || !setlocale(LC_COLLATE, name) || strcmp(nl_langinfo(CODESET), "UTF-8")) {
        fputs("Expected glibc 2.41 and the requested UTF-8 locale.\n", stderr);
        return 0;
    }
    return 1;
}

static int write_word(FILE *output, uint32_t word) {
    unsigned char bytes[4] = {
        word & 255, (word >> 8) & 255, (word >> 16) & 255, (word >> 24) & 255
    };
    return fwrite(bytes, 1, sizeof bytes, output) == sizeof bytes;
}

static int character_data(const char *path) {
    FILE *output = fopen(path, "wb");
    if (!output) { return 2; }
    wctype_t types[14];
    uint32_t counts[14] = {0}, upper_edges = 0, lower_edges = 0;
    for (size_t i = 0; i < 14; i++) { types[i] = wctype(classes[i]); }
    for (uint32_t value = 0; value < 0x110000; value++) {
        if (value >= 0xd800 && value <= 0xdfff) { continue; }
        uint32_t mask = 0, upper = towupper(value), lower = towlower(value);
        if (upper >= 0x110000 || lower >= 0x110000
            || (upper >= 0xd800 && upper <= 0xdfff)
            || (lower >= 0xd800 && lower <= 0xdfff)) {
            fclose(output); return 3;
        }
        for (size_t i = 0; i < 14; i++) {
            if (types[i] && iswctype(value, types[i])) {
                mask |= (uint32_t)1 << i; counts[i]++;
            }
        }
        upper_edges += upper != value;
        lower_edges += lower != value;
        if (!write_word(output, mask) || !write_word(output, upper) || !write_word(output, lower)) {
            fclose(output); return 3;
        }
    }
    if (fclose(output) != 0) { return 3; }
    for (size_t i = 0; i < 14; i++) {
        printf("class\t%s\t%d\t%u\n", classes[i], types[i] != 0, counts[i]);
    }
    printf("case-edges\t%u\t%u\n", upper_edges, lower_edges);
    const uint32_t samples[] = {0x49, 0x69, 0x130, 0x131, 0xdf, 0x1e9e, 0x1c89};
    for (size_t i = 0; i < sizeof samples / sizeof *samples; i++) {
        printf("case\t%X\t%X\t%X\n", samples[i], (unsigned)towupper(samples[i]), (unsigned)towlower(samples[i]));
    }
    return ferror(stdout) ? 3 : 0;
}

static int nibble(char c) {
    if (c >= '0' && c <= '9') { return c - '0'; }
    if (c >= 'a' && c <= 'f') { return c - 'a' + 10; }
    if (c >= 'A' && c <= 'F') { return c - 'A' + 10; }
    return -1;
}

static char *decode(const char *hex, size_t *length) {
    size_t size = strlen(hex);
    if (size % 2 || size > 8192) { return NULL; }
    char *bytes = malloc(size / 2 + 1);
    if (!bytes) { return NULL; }
    for (size_t i = 0; i < size; i += 2) {
        int high = nibble(hex[i]), low = nibble(hex[i + 1]);
        if (high < 0 || low < 0) { free(bytes); return NULL; }
        bytes[i / 2] = (char)(high * 16 + low);
    }
    *length = size / 2;
    bytes[*length] = 0;
    return bytes;
}

static const char *error_name(int code) {
    switch (code) {
        case REG_BADPAT: return "REG_BADPAT";
        case REG_ECOLLATE: return "REG_ECOLLATE";
        case REG_ECTYPE: return "REG_ECTYPE";
        case REG_EESCAPE: return "REG_EESCAPE";
        case REG_ESUBREG: return "REG_ESUBREG";
        case REG_EBRACK: return "REG_EBRACK";
        case REG_EPAREN: return "REG_EPAREN";
        case REG_EBRACE: return "REG_EBRACE";
        case REG_BADBR: return "REG_BADBR";
        case REG_ERANGE: return "REG_ERANGE";
        case REG_ESPACE: return "REG_ESPACE";
        case REG_BADRPT: return "REG_BADRPT";
        default: return "REG_OTHER";
    }
}

static const char *gnu_error_name(const char *error) {
    char text[256];
    for (int code = REG_BADPAT; code <= REG_BADRPT; code++) {
        regerror(code, NULL, text, sizeof text);
        if (!strcmp(error, text)) { return error_name(code); }
    }
    return "REG_OTHER";
}

static int observe(char **fields) {
    size_t pattern_size, subject_size;
    char *pattern = decode(fields[4], &pattern_size);
    char *subject = decode(fields[5], &subject_size);
    if (!pattern || !subject || (strcmp(fields[3], "0") && strcmp(fields[3], "1"))) {
        free(pattern); free(subject); return 2;
    }
    int ignore_case = !strcmp(fields[3], "1"), result = 0, compiled = 0;
    regex_t expression = {0};
    printf("%s\t", fields[0]);
    if (!strcmp(fields[1], "gnu")) {
        char *end;
        errno = 0;
        unsigned long mask = strtoul(fields[2], &end, 16);
        if (errno || end == fields[2] || *end) { result = 2; goto done; }
        re_set_syntax((reg_syntax_t)mask | (ignore_case ? RE_ICASE : 0));
        const char *error = re_compile_pattern(pattern, pattern_size, &expression);
        if (error) {
            printf("E:%s\n", gnu_error_name(error));
        } else {
            compiled = 1;
            struct re_registers registers = {0};
            regoff_t start = re_search(&expression, subject, (regoff_t)subject_size, 0,
                                       (regoff_t)subject_size, &registers);
            if (start == -1) { puts("N"); }
            else if (start < 0 || registers.num_regs <= expression.re_nsub) { result = 3; }
            else {
                fputs("M:", stdout);
                for (size_t i = 0; i <= expression.re_nsub; i++) {
                    printf("%s%ld,%ld", i ? ";" : "", (long)registers.start[i], (long)registers.end[i]);
                }
                putchar('\n');
            }
            free(registers.start); free(registers.end);
        }
    } else {
        int extended = !strcmp(fields[1], "ere");
        if ((!extended && strcmp(fields[1], "bre")) || memchr(pattern, 0, pattern_size)
            || memchr(subject, 0, subject_size)) { result = 2; goto done; }
        int error = regcomp(&expression, pattern, (extended ? REG_EXTENDED : 0) | (ignore_case ? REG_ICASE : 0));
        if (error) { printf("E:%s\n", error_name(error)); }
        else {
            compiled = 1;
            size_t count = expression.re_nsub + 1;
            regmatch_t *matches = calloc(count, sizeof *matches);
            if (!matches) { result = 3; goto done; }
            error = regexec(&expression, subject, count, matches, 0);
            if (error == REG_NOMATCH) { puts("N"); }
            else if (error) { result = 3; }
            else {
                fputs("M:", stdout);
                for (size_t i = 0; i < count; i++) {
                    printf("%s%ld,%ld", i ? ";" : "", (long)matches[i].rm_so, (long)matches[i].rm_eo);
                }
                putchar('\n');
            }
            free(matches);
        }
    }
done:
    if (compiled) { regfree(&expression); }
    free(pattern); free(subject);
    return result;
}

int main(int argc, char **argv) {
    if (argc == 2 && !strcmp(argv[1], "--describe")) {
#ifdef HAVE_CONFIG_H
        puts("engine\tincluded-gnulib");
#else
        puts("engine\tglibc");
#endif
        printf("libc\t%s\n", gnu_get_libc_version());
        printf("regoff-bytes\t%zu\n", sizeof(regoff_t));
        printf("bit-no-bk-parens\t%lx\n", (unsigned long)RE_NO_BK_PARENS);
        printf("bit-icase\t%lx\n", (unsigned long)RE_ICASE);
        printf("header-emacs\t%lx\n", (unsigned long)RE_SYNTAX_EMACS);
#ifdef REG_MINIMAL
        puts("reg-minimal\t1");
#else
        puts("reg-minimal\t0");
#endif
        return ferror(stdout) ? 3 : 0;
    }
    if ((argc != 2 && argc != 4) || !initialize(argv[1])) { return 2; }
    if (argc == 4) {
        if (strcmp(argv[2], "--ctype")) { return 2; }
        return character_data(argv[3]);
    }
    char *line = NULL;
    size_t capacity = 0;
    ssize_t length;
    while ((length = getline(&line, &capacity, stdin)) >= 0) {
        if (length > 20000 || length == 0 || line[length - 1] != '\n') { free(line); return 2; }
        line[length - 1] = 0;
        char *fields[6], *rest = line;
        for (size_t i = 0; i < 6; i++) {
            fields[i] = strsep(&rest, "\t");
            if (!fields[i]) { free(line); return 2; }
        }
        if (rest) { free(line); return 2; }
        int result = observe(fields);
        if (result) { free(line); return result; }
    }
    free(line);
    return ferror(stdin) || ferror(stdout) ? 3 : 0;
}
