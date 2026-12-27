#define _GNU_SOURCE 1
#ifdef HAVE_CONFIG_H
# include <config.h>
#endif
#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* Our own harness. The pinned Gnulib source remains in ephemeral build space. */
int main(int argc, char **argv) {
    if ((argc < 6 || argc > 25) || !setlocale(LC_ALL, "C") ||
        (strcmp(argv[2], "0") && strcmp(argv[2], "1")) ||
        (strcmp(argv[3], "0") && strcmp(argv[3], "1")) ||
        (argc >= 7 && strcmp(argv[6], "0") && strcmp(argv[6], "1")) ||
        (argc >= 8 && strcmp(argv[7], "0") && strcmp(argv[7], "1")) ||
        (argc >= 9 && strcmp(argv[8], "0") && strcmp(argv[8], "1")) ||
        (argc >= 10 && strcmp(argv[9], "0") && strcmp(argv[9], "1")) ||
        (argc >= 11 && strcmp(argv[10], "0") && strcmp(argv[10], "1")) ||
        (argc >= 12 && strcmp(argv[11], "0") && strcmp(argv[11], "1")) ||
        (argc >= 13 && strcmp(argv[12], "-") && strcmp(argv[12], "0") && strcmp(argv[12], "1")) ||
        (argc >= 14 && strcmp(argv[13], "-") && strcmp(argv[13], "0") && strcmp(argv[13], "1")) ||
        (argc >= 15 && strcmp(argv[14], "0") && strcmp(argv[14], "1")) ||
        (argc >= 16 && strcmp(argv[15], "0") && strcmp(argv[15], "1")) ||
        (argc >= 17 && strcmp(argv[16], "-") && strcmp(argv[16], "0") && strcmp(argv[16], "1")) ||
        (argc >= 18 && strcmp(argv[17], "-") && strcmp(argv[17], "0") && strcmp(argv[17], "1")) ||
        (argc >= 19 && strcmp(argv[18], "-") && strcmp(argv[18], "0") && strcmp(argv[18], "1")) ||
        (argc >= 20 && strcmp(argv[19], "-") && strcmp(argv[19], "0") && strcmp(argv[19], "1")) ||
        (argc >= 21 && strcmp(argv[20], "-") && strcmp(argv[20], "0") && strcmp(argv[20], "1")) ||
        (argc >= 22 && strcmp(argv[21], "-") && strcmp(argv[21], "0") && strcmp(argv[21], "1")) ||
        (argc >= 23 && strcmp(argv[22], "-") && strcmp(argv[22], "0") && strcmp(argv[22], "1")) ||
        (argc >= 24 && strcmp(argv[23], "-") && strcmp(argv[23], "0") && strcmp(argv[23], "1")) ||
        (argc >= 25 && strcmp(argv[24], "-") && strcmp(argv[24], "0") && strcmp(argv[24], "1"))) {
        return 2;
    }
    reg_syntax_t syntax;
    if (!strcmp(argv[1], "Basic")) {
        syntax = RE_SYNTAX_POSIX_BASIC;
    } else if (!strcmp(argv[1], "Extended")) {
        /* Isolate the new control from legacy context-dependent anchors. */
        syntax = RE_SYNTAX_POSIX_EXTENDED & ~RE_CONTEXT_INDEP_ANCHORS;
    } else if (!strcmp(argv[1], "Emacs")) {
        /* The pinned revision includes classes/intervals in this macro.
           Some system headers still define the older zero-bit composition. */
        syntax = RE_CHAR_CLASSES | RE_INTERVALS;
    } else {
        return 2;
    }
    if (atoi(argv[2])) { syntax |= RE_NEWLINE_ALT; }
    else { syntax &= ~RE_NEWLINE_ALT; }
    if (atoi(argv[3])) {
        syntax &= ~RE_DOT_NEWLINE;
        syntax |= RE_HAT_LISTS_NOT_NEWLINE;
    }
    if (argc >= 7 && atoi(argv[6])) { syntax |= RE_BACKSLASH_ESCAPE_IN_LISTS; }
    else { syntax &= ~RE_BACKSLASH_ESCAPE_IN_LISTS; }
    if (argc >= 8 && atoi(argv[7])) { syntax |= RE_CONTEXT_INDEP_ANCHORS; }
    else { syntax &= ~RE_CONTEXT_INDEP_ANCHORS; }
    if (argc >= 9 && atoi(argv[8])) { syntax |= RE_LIMITED_OPS; }
    else { syntax &= ~RE_LIMITED_OPS; }
    if (argc >= 10 && atoi(argv[9])) { syntax |= RE_NO_BK_REFS; }
    else { syntax &= ~RE_NO_BK_REFS; }
    if (argc >= 11 && atoi(argv[10])) { syntax |= RE_NO_GNU_OPS; }
    else { syntax &= ~RE_NO_GNU_OPS; }
    int suppressed = argc >= 12 && atoi(argv[11]);
    if (suppressed) { syntax |= RE_NO_SUB; }
    else { syntax &= ~RE_NO_SUB; }
    /* '-' retains the selected syntax and newline defaults. */
    if (argc >= 13 && !strcmp(argv[12], "1")) { syntax |= RE_DOT_NEWLINE; }
    else if (argc >= 13 && !strcmp(argv[12], "0")) { syntax &= ~RE_DOT_NEWLINE; }
    if (argc >= 14 && !strcmp(argv[13], "1")) { syntax |= RE_HAT_LISTS_NOT_NEWLINE; }
    else if (argc >= 14 && !strcmp(argv[13], "0")) { syntax &= ~RE_HAT_LISTS_NOT_NEWLINE; }
    if (argc >= 15 && atoi(argv[14])) { syntax |= RE_CHAR_CLASSES; }
    else if (argc >= 15) { syntax &= ~RE_CHAR_CLASSES; }
    if (argc >= 16 && atoi(argv[15])) { syntax |= RE_INTERVALS; }
    else if (argc >= 16) { syntax &= ~RE_INTERVALS; }
    if (argc >= 17 && !strcmp(argv[16], "1")) { syntax |= RE_BK_PLUS_QM; }
    else if (argc >= 17 && !strcmp(argv[16], "0")) { syntax &= ~RE_BK_PLUS_QM; }
    if (argc >= 18 && !strcmp(argv[17], "1")) { syntax |= RE_NO_BK_BRACES; }
    else if (argc >= 18 && !strcmp(argv[17], "0")) { syntax &= ~RE_NO_BK_BRACES; }
    if (argc >= 19 && !strcmp(argv[18], "1")) { syntax |= RE_NO_BK_PARENS; }
    else if (argc >= 19 && !strcmp(argv[18], "0")) { syntax &= ~RE_NO_BK_PARENS; }
    if (argc >= 20 && !strcmp(argv[19], "1")) { syntax |= RE_NO_BK_VBAR; }
    else if (argc >= 20 && !strcmp(argv[19], "0")) { syntax &= ~RE_NO_BK_VBAR; }
    if (argc >= 21 && !strcmp(argv[20], "1")) { syntax |= RE_UNMATCHED_RIGHT_PAREN_ORD; }
    else if (argc >= 21 && !strcmp(argv[20], "0")) { syntax &= ~RE_UNMATCHED_RIGHT_PAREN_ORD; }
    if (argc >= 22 && !strcmp(argv[21], "1")) { syntax |= RE_INVALID_INTERVAL_ORD; }
    else if (argc >= 22 && !strcmp(argv[21], "0")) { syntax &= ~RE_INVALID_INTERVAL_ORD; }
    if (argc >= 23 && !strcmp(argv[22], "1")) { syntax |= RE_CONTEXT_INDEP_OPS; }
    else if (argc >= 23 && !strcmp(argv[22], "0")) { syntax &= ~RE_CONTEXT_INDEP_OPS; }
    if (argc >= 24 && !strcmp(argv[23], "1")) { syntax |= RE_CONTEXT_INVALID_OPS; }
    else if (argc >= 24 && !strcmp(argv[23], "0")) { syntax &= ~RE_CONTEXT_INVALID_OPS; }
    if (argc >= 25 && !strcmp(argv[24], "1")) { syntax |= RE_CONTEXT_INVALID_DUP; }
    else if (argc >= 25 && !strcmp(argv[24], "0")) { syntax &= ~RE_CONTEXT_INVALID_DUP; }
    re_set_syntax(syntax);
    struct re_pattern_buffer buffer = {0};
    const char *error = re_compile_pattern(argv[4], strlen(argv[4]), &buffer);
    if (error) {
        puts("compile-error");
        regfree(&buffer);
        return 0;
    }
    buffer.newline_anchor = atoi(argv[3]);
    size_t count = buffer.re_nsub + 1;
    regmatch_t *spans = calloc(count, sizeof(*spans));
    if (!spans) { regfree(&buffer); return 3; }
    if (suppressed) {
        if (!buffer.no_sub) { free(spans); regfree(&buffer); return 3; }
        for (size_t index = 0; index < count; index++) {
            spans[index].rm_so = -7;
            spans[index].rm_eo = -9;
        }
        int result = regexec(&buffer, argv[5], count, spans, 0);
        for (size_t index = 0; index < count; index++) {
            if (spans[index].rm_so != -7 || spans[index].rm_eo != -9) {
                free(spans); regfree(&buffer); return 3;
            }
        }
        regoff_t length = (regoff_t)strlen(argv[5]);
        regoff_t start = re_search(&buffer, argv[5], length, 0, length, NULL);
        if (result == REG_NOMATCH && start == -1) { puts("no-match"); }
        else if (result == 0 && start >= 0) {
            regoff_t matched = re_match(&buffer, argv[5], length, start, NULL);
            if (matched < 0) { free(spans); regfree(&buffer); return 3; }
            printf("%d,%d\n", (int)start, (int)(start + matched));
        } else { free(spans); regfree(&buffer); return 3; }
        free(spans);
        regfree(&buffer);
        return 0;
    }
    int result = regexec(&buffer, argv[5], count, spans, 0);
    if (result == REG_NOMATCH) { puts("no-match"); }
    else if (result == 0) {
        for (size_t index = 0; index < count; index++) {
            printf("%s%d,%d", index ? ";" : "", (int)spans[index].rm_so, (int)spans[index].rm_eo);
        }
        puts("");
    }
    free(spans);
    regfree(&buffer);
    return result == 0 || result == REG_NOMATCH ? 0 : 3;
}
