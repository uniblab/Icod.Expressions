#include <gnu/libc-version.h>
#include <inttypes.h>
#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* These are observations of this host, not required diagnostic choices for POSIX. */
static const char *diagnostic_name(int status) {
    switch (status) {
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
        case REG_EEND: return "REG_EEND";
        case REG_ESIZE: return "REG_ESIZE";
        case REG_ERPAREN: return "REG_ERPAREN";
        default: return NULL;
    }
}

int main(int argc, char **argv) {
    const char *locale = "C";
    if (argc > 1 && strcmp(argv[1], "--c-utf8") == 0) {
        locale = "C.UTF-8";
        ++argv;
        --argc;
    }
    if (setlocale(LC_ALL, locale) == NULL) {
        fprintf(stderr, "Required locale %s unavailable.\n", locale);
        return 2;
    }
    if (argc == 2 && strcmp(argv[1], "--version") == 0) {
        printf("glibc %s regcomp/regexec, %s locale, byte offsets\n", gnu_get_libc_version(), locale);
        return 0;
    }
    if ((argc < 5 || argc > 8) || (strcmp(argv[1], "BRE") != 0 && strcmp(argv[1], "ERE") != 0)
        || (strcmp(argv[2], "0") != 0 && strcmp(argv[2], "1") != 0)
        || (argc >= 6 && strcmp(argv[5], "0") != 0 && strcmp(argv[5], "1") != 0)
        || (argc >= 7 && (strlen(argv[6]) != 1 || argv[6][0] < '0' || argv[6][0] > '3'))
        || (argc == 8 && strcmp(argv[7], "--diagnostic") != 0)) {
        fprintf(stderr, "Expected dialect, newline flag, pattern and subject in the %s locale.\n", locale);
        return 2;
    }
    int flags = strcmp(argv[1], "ERE") == 0 ? REG_EXTENDED : 0;
    if (strcmp(argv[2], "1") == 0) { flags |= REG_NEWLINE; }
    if (argc >= 6 && strcmp(argv[5], "1") == 0) { flags |= REG_ICASE; }
    regex_t expression;
    int status = regcomp(&expression, argv[3], flags);
    if (status != 0) {
        if (argc == 8) {
            const char *name = diagnostic_name(status);
            if (name == NULL) { fprintf(stderr, "Unknown regcomp code %d.\n", status); return 2; }
            printf("compile-error:%s\n", name);
            return 0;
        }
        if (argc >= 6) { puts("compile-error"); return 0; }
        fprintf(stderr, "regcomp failed with code %d.\n", status);
        return 2;
    }
    size_t count = expression.re_nsub + 1;
    regmatch_t *matches = calloc(count, sizeof *matches);
    if (matches == NULL) { regfree(&expression); return 2; }
    int execution_flags = 0;
    if (argc >= 7) {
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
