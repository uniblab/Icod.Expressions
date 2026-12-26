#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int flag(const char *value) {
    if (strcmp(value, "0") == 0) { return 0; }
    if (strcmp(value, "1") == 0) { return 1; }
    fprintf(stderr, "Expected a boolean flag.\n");
    exit(2);
}

int main(int argc, char **argv) {
    if (argc == 2 && strcmp(argv[1], "--version") == 0) {
        puts("portable POSIX REG_NOSUB oracle");
        return 0;
    }
    if (argc != 9 || (strcmp(argv[1], "BRE") != 0 && strcmp(argv[1], "ERE") != 0)) {
        fprintf(stderr, "Expected dialect, newline, ignore-case, notbol, noteol, suppress, pattern, input.\n");
        return 2;
    }
    if (setlocale(LC_ALL, "C") == NULL) { return 2; }
    int compile_flags = strcmp(argv[1], "ERE") == 0 ? REG_EXTENDED : 0;
    if (flag(argv[2])) { compile_flags |= REG_NEWLINE; }
    if (flag(argv[3])) { compile_flags |= REG_ICASE; }
    int execute_flags = flag(argv[4]) ? REG_NOTBOL : 0;
    if (flag(argv[5])) { execute_flags |= REG_NOTEOL; }
    int suppress = flag(argv[6]);
    regex_t ordinary;
    int error = regcomp(&ordinary, argv[7], compile_flags);
    if (error != 0) {
        char message[256];
        regerror(error, &ordinary, message, sizeof(message));
        fprintf(stderr, "Ordinary compilation failed: %s\n", message);
        return 2;
    }
    /* re_nsub is only required to be defined without REG_NOSUB. */
    size_t count = ordinary.re_nsub + 1;
    if (count > 1024) { regfree(&ordinary); return 2; }
    regmatch_t *matches = calloc(count, sizeof(*matches));
    regmatch_t *untouched = calloc(count + 2, sizeof(*untouched));
    if (matches == NULL || untouched == NULL) {
        free(matches); free(untouched); regfree(&ordinary); return 2;
    }
    error = regexec(&ordinary, argv[8], count, matches, execute_flags);
    if (error != 0 && error != REG_NOMATCH) {
        free(matches); free(untouched); regfree(&ordinary); return 2;
    }
    if (suppress) {
        regex_t candidate;
        int compiled = regcomp(&candidate, argv[7], compile_flags | REG_NOSUB);
        if (compiled != 0) {
            fprintf(stderr, "REG_NOSUB compilation failed.\n");
            free(matches); free(untouched); regfree(&ordinary); return 2;
        }
        for (size_t i = 0; i < count + 2; i++) {
            untouched[i].rm_so = -7; untouched[i].rm_eo = -9;
        }
        int observed = regexec(&candidate, argv[8], count + 2, untouched, execute_flags);
        int valid = observed == error;
        for (size_t i = 0; i < count + 2; i++) {
            if (untouched[i].rm_so != -7 || untouched[i].rm_eo != -9) { valid = 0; }
        }
        regfree(&candidate);
        if (!valid) {
            fprintf(stderr, "REG_NOSUB changed match truth or touched a result register.\n");
            free(matches); free(untouched); regfree(&ordinary); return 2;
        }
    }
    if (error == REG_NOMATCH) {
        puts("no-match");
    } else {
        /* REG_NOSUB returns no offsets. Whole spans come from the ordinary mirror. */
        for (size_t i = 0; i < (suppress ? 1 : count); i++) {
            if (i > 0) { putchar(';'); }
            printf("%ld,%ld", (long)matches[i].rm_so, (long)matches[i].rm_eo);
        }
        putchar('\n');
    }
    free(matches); free(untouched); regfree(&ordinary);
    return 0;
}
