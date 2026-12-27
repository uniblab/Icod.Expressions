/* Host observations for raw bytes outside ASCII. No locale-specific UTF-8 claims. */
#include <gnu/libc-version.h>
#include <locale.h>
#include <regex.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static size_t observations;

static void check(const char *family, const char *pattern, const char *subject,
                  int flags, int expected) {
    regex_t expression;
    int status = regcomp(&expression, pattern, flags);
    if (status != 0) {
        fprintf(stderr, "%s compilation failed for byte %02x, flags %d: %d\n",
                family, (unsigned char)subject[0], flags, status);
        exit(1);
    }
    regmatch_t spans[2];
    status = regexec(&expression, subject, 2, spans, 0);
    int valid = expected
        ? status == 0 && spans[0].rm_so == 0 && spans[0].rm_eo == (regoff_t)strlen(subject)
          && (expression.re_nsub == 0 || (spans[1].rm_so == 0 && spans[1].rm_eo == 1))
        : status == REG_NOMATCH;
    regfree(&expression);
    if (!valid) {
        fprintf(stderr, "%s changed for byte %02x, flags %d, expected match %d, status %d\n",
                family, (unsigned char)subject[0], flags, expected, status);
        exit(1);
    }
    observations++;
}

int main(void) {
    if (setlocale(LC_ALL, "C") == NULL) { return 2; }
    const char *classes[] = {
        "[[:alnum:]]", "[[:alpha:]]", "[[:blank:]]", "[[:cntrl:]]", "[[:digit:]]",
        "[[:graph:]]", "[[:lower:]]", "[[:print:]]", "[[:punct:]]", "[[:space:]]",
        "[[:upper:]]", "[[:xdigit:]]"
    };
    for (int extended = 0; extended <= 1; extended++) {
        for (int fold = 0; fold <= 1; fold++) {
            int flags = (extended ? REG_EXTENDED : 0) | (fold ? REG_ICASE : 0);
            for (int value = 0x80; value <= 0xff; value++) {
                char single[] = {(char)value, 0};
                char other[] = {(char)(value ^ 0x20), 0};
                char equivalent[] = {'[', '[', '=', (char)value, '=', ']', ']', 0};
                for (size_t i = 0; i < sizeof classes / sizeof classes[0]; i++) {
                    check(classes[i], classes[i], single, flags, 0);
                }
                check("literal", single, single, flags, 1);
                check("distinct literal", single, other, flags, 0);
                check("equivalence", equivalent, single, flags, 1);
                check("distinct equivalence", equivalent, other, flags, 0);
                check("range", "[\x80-\xff]", single, flags, 1);
                check("ASCII range", "[A-Z]", single, flags, 0);
                if (!extended) {
                    char pair[] = {(char)value, (char)value, 0};
                    check("reference", "^\\(.\\)\\1$", pair, flags, 1);
                    pair[1] = other[0];
                    check("distinct reference", "^\\(.\\)\\1$", pair, flags, 0);
                }
            }
        }
    }
    printf("%zu raw high-byte observations verified against glibc %s in the C locale.\n",
           observations, gnu_get_libc_version());
    return observations == 9728 ? 0 : 1;
}
