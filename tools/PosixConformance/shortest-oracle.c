#include <inttypes.h>
#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/utsname.h>

int main(int argc, char **argv) {
    if (argc == 2 && strcmp(argv[1], "--version") == 0) {
        struct utsname host;
        if (uname(&host) != 0) { return 2; }
#ifdef REG_MINIMAL
        printf("shortest-supported %s %s, system regcomp/regexec, C locale, ASCII", host.sysname, host.release);
#ifdef REG_ENHANCED
        printf(", REG_ENHANCED enabled");
#endif
        putchar('\n');
#else
        printf("shortest-unavailable %s %s, REG_MINIMAL absent from system regex.h\n", host.sysname, host.release);
#endif
        return 0;
    }
#ifndef REG_MINIMAL
    (void)argv;
    fprintf(stderr, "The host does not expose Issue 8 shortest matching.\n");
    return 2;
#else
    if (argc != 4 || (strcmp(argv[1], "0") != 0 && strcmp(argv[1], "1") != 0)
        || setlocale(LC_ALL, "C") == NULL) { return 2; }
    int flags = REG_EXTENDED;
#ifdef REG_ENHANCED
    /* Older macOS interfaces require this flag to expose the standardized syntax. */
    flags |= REG_ENHANCED;
#endif
    if (strcmp(argv[1], "1") == 0) { flags |= REG_MINIMAL; }
    regex_t expression;
    int status = regcomp(&expression, argv[2], flags);
    if (status != 0) {
        fprintf(stderr, "regcomp failed with code %d.\n", status);
        return 2;
    }
    size_t count = expression.re_nsub + 1;
    regmatch_t *matches = calloc(count, sizeof *matches);
    if (matches == NULL) { regfree(&expression); return 2; }
    status = regexec(&expression, argv[3], count, matches, 0);
    if (status == REG_NOMATCH) { puts("no-match"); }
    else if (status == 0) {
        for (size_t index = 0; index < count; index++) {
            printf("%s%jd,%jd", index == 0 ? "" : ";",
                (intmax_t)matches[index].rm_so, (intmax_t)matches[index].rm_eo);
        }
        putchar('\n');
    } else { fprintf(stderr, "regexec failed with code %d.\n", status); }
    free(matches);
    regfree(&expression);
    return status == 0 || status == REG_NOMATCH ? 0 : 2;
#endif
}
