/* Maintenance only. Keep the whole UTF-8 subject for every start and
   preserve native registers verbatim, even incomplete or reversed pairs. */
#define _GNU_SOURCE 1
#ifdef HAVE_CONFIG_H
# include <config.h>
#endif
#include <errno.h>
#include <gnu/libc-version.h>
#include <inttypes.h>
#include <langinfo.h>
#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int observe(const char *pattern, size_t pattern_length, const char *subject, regoff_t length,
                   reg_syntax_t mask, regoff_t first, int exact, int suppressed, int flags) {
    struct re_pattern_buffer compiled = {0};
    struct re_registers regs = {0};
    re_set_syntax(mask | (suppressed ? RE_NO_SUB : 0));
    const char *error = re_compile_pattern(pattern, pattern_length, &compiled);
    if (error) {
        char message[256];
        regerror(REG_ECOLLATE, NULL, message, sizeof message);
        if (strcmp(error, message)) { fprintf(stderr, "%s: %s\n", pattern, error); return 2; }
        fputs("E:REG_ECOLLATE", stdout);
        return 0;
    }
    if (!!compiled.no_sub != suppressed) { return 3; }
    compiled.not_bol = !!(flags & 1);
    compiled.not_eol = !!(flags & 2);
    compiled.newline_anchor = !!(flags & 4);
    regoff_t start = re_search(&compiled, subject, length, first, exact ? 0 : length - first,
                               suppressed ? NULL : &regs);
    if (start == -1) { fputs("N", stdout); }
    else if (start < 0 || start < first || start > length || (exact && start != first)) { return 3; }
    else if (suppressed) {
        regoff_t count = re_match(&compiled, subject, length, start, NULL);
        if (count < 0 || count > length - start) { return 3; }
        printf("M:%jd,%jd", (intmax_t)start, (intmax_t)(start + count));
    } else {
        if (!regs.start || !regs.end || regs.num_regs <= compiled.re_nsub || regs.start[0] != start) { return 3; }
        for (size_t i = 0; i <= compiled.re_nsub; ++i) {
            printf("%s%jd,%jd", i ? ";" : "M:", (intmax_t)regs.start[i], (intmax_t)regs.end[i]);
        }
    }
    free(regs.start);
    free(regs.end);
    regfree(&compiled);
    return ferror(stdout) ? 3 : 0;
}

static int flag(const char *value) { return !strcmp(value, "0") || !strcmp(value, "1"); }

/* Execution requests carry explicit lengths so LF and NUL can occur in
   either field. Decode the lowercase hexadecimal bytes in place. */
static int decode(char *field, size_t *length) {
    const char *digits = "0123456789abcdef";
    if (*length % 2) { return 0; }
    *length /= 2;
    for (size_t i = 0; i < *length; ++i) {
        const char *high = strchr(digits, field[2 * i]);
        const char *low = strchr(digits, field[2 * i + 1]);
        if (!high || !low) { return 0; }
        field[i] = (char)((high - digits) * 16 + (low - digits));
    }
    field[*length] = 0;
    return 1;
}

int main(int argc, char **argv) {
    int execution = argc == 3 && !strcmp(argv[2], "--execution");
    if ((argc != 2 && !execution) || strcmp(gnu_get_libc_version(), "2.41") || !setlocale(LC_ALL, "C")
        || !setlocale(LC_CTYPE, argv[1]) || !setlocale(LC_COLLATE, argv[1])
        || strcmp(nl_langinfo(CODESET), "UTF-8")) { return 2; }
    char *line = NULL;
    size_t size = 0;
    ssize_t length;
    while ((length = getline(&line, &size, stdin)) >= 0) {
        if (!length || length > 16384 || line[length - 1] != '\n') { return 2; }
        line[length - 1] = 0;
        char *rest = line, *fields[7];
        for (int i = 0; i < 7; ++i) {
            fields[i] = strsep(&rest, "\t");
            if (!fields[i]) { return 2; }
        }
        if (!flag(fields[2]) || !flag(fields[6])) { return 2; }
        size_t pattern_length = strlen(fields[3]), subject_length = strlen(fields[4]);
        int flags = 0;
        if (execution) {
            if (!rest || strlen(rest) != 1 || *rest < '0' || *rest > '7'
                || !decode(fields[3], &pattern_length) || !decode(fields[4], &subject_length)) { return 2; }
            flags = *rest - '0';
        } else if (rest) { return 2; }
        char *end;
        errno = 0;
        unsigned long mask = strtoul(fields[1], &end, 16);
        if (errno || end == fields[1] || *end) { return 2; }
        unsigned long offset = strtoul(fields[5], &end, 10);
        if (errno || end == fields[5] || *end || offset > subject_length
            || ((unsigned char)fields[4][offset] & 0xc0) == 0x80) { return 2; }
        if (*fields[2] == '1') { mask |= RE_ICASE; }
        fputs(fields[0], stdout);
        for (int suppressed = 0; suppressed <= 1; ++suppressed) {
            putchar('\t');
            int result = observe(fields[3], pattern_length, fields[4], (regoff_t)subject_length,
                                 mask, (regoff_t)offset, *fields[6] == '1', suppressed, flags);
            if (result) { fprintf(stderr, "Failed request %s\n", fields[0]); return result; }
        }
        putchar('\n');
    }
    free(line);
    return ferror(stdin) || ferror(stdout) ? 3 : 0;
}
