#include <gnu/libc-version.h>
#include <inttypes.h>
#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int main(int argc, char **argv) {
    if (argc == 2 && strcmp(argv[1], "--version") == 0) {
        printf("glibc %s regcomp/regexec, C locale, ASCII, byte offsets\n", gnu_get_libc_version());
        return 0;
    }
    if ((argc < 5 || argc > 7) || (strcmp(argv[1], "BRE") != 0 && strcmp(argv[1], "ERE") != 0)
        || (strcmp(argv[2], "0") != 0 && strcmp(argv[2], "1") != 0)
        || (argc >= 6 && strcmp(argv[5], "0") != 0 && strcmp(argv[5], "1") != 0)
        || (argc == 7 && (strlen(argv[6]) != 1 || argv[6][0] < '0' || argv[6][0] > '3'))
        || setlocale(LC_ALL, "C") == NULL) {
        fprintf(stderr, "Expected dialect, newline flag, pattern and subject in the C locale.\n");
        return 2;
    }
    int flags = strcmp(argv[1], "ERE") == 0 ? REG_EXTENDED : 0;
    if (strcmp(argv[2], "1") == 0) { flags |= REG_NEWLINE; }
    if (argc >= 6 && strcmp(argv[5], "1") == 0) { flags |= REG_ICASE; }
    regex_t expression;
    int status = regcomp(&expression, argv[3], flags);
    if (status != 0) {
        if (argc >= 6) { puts("compile-error"); return 0; }
        fprintf(stderr, "regcomp failed with code %d.\n", status);
        return 2;
    }
    size_t count = expression.re_nsub + 1;
    regmatch_t *matches = calloc(count, sizeof *matches);
    if (matches == NULL) { regfree(&expression); return 2; }
    int execution_flags = 0;
    if (argc == 7) {
        int requested = argv[6][0] - '0';
        if (requested & 1) { execution_flags |= REG_NOTBOL; }
        if (requested & 2) { execution_flags |= REG_NOTEOL; }
    }
    status = regexec(&expression, argv[4], count, matches, execution_flags);
    if (status == REG_NOMATCH) {
        puts("no-match");
    } else if (status == 0) {
        for (size_t index = 0; index < count; index++) {
            printf("%s%jd,%jd", index == 0 ? "" : ";",
                (intmax_t)matches[index].rm_so, (intmax_t)matches[index].rm_eo);
        }
        putchar('\n');
    } else {
        fprintf(stderr, "regexec failed with code %d.\n", status);
    }
    free(matches);
    regfree(&expression);
    return status == 0 || status == REG_NOMATCH ? 0 : 2;
}
