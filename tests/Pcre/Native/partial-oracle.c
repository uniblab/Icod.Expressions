/* Development-only PCRE2 10.48 oracle. Build against both pinned native widths. */
#define PCRE2_CODE_UNIT_WIDTH 0
#include <pcre2.h>
#include <errno.h>
#include <inttypes.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static uint32_t number(const char *s) {
    char *end; errno = 0; unsigned long value = strtoul(s, &end, 10);
    if (!*s || *s == '-' || *end || errno || value > UINT32_MAX) { exit(2); }
    return (uint32_t)value;
}
static unsigned nibble(char c) {
    if (c >= '0' && c <= '9') { return (unsigned)(c - '0'); }
    if (c >= 'A' && c <= 'F') { return (unsigned)(c - 'A' + 10); }
    exit(2);
}
static void *units(const char *hex, int word, PCRE2_SIZE *length) {
    const size_t digits = word ? 4u : 2u;
    const size_t count = strcmp(hex, "-") == 0 ? 0 : strlen(hex);
    if (count % digits || count / digits > 4096) { exit(2); }
    *length = count / digits;
    void *buffer = calloc(*length + 1, word ? 2u : 1u); if (!buffer) { exit(2); }
    for (size_t i = 0; i < *length; ++i) {
        unsigned value = 0;
        for (size_t j = 0; j < digits; ++j) { value = value * 16 + nibble(hex[i * digits + j]); }
        if (word) { ((uint16_t *)buffer)[i] = (uint16_t)value; }
        else { ((uint8_t *)buffer)[i] = (uint8_t)value; }
    }
    return buffer;
}
static uint32_t policy(uint32_t mask) {
    return (mask & 1 ? PCRE2_ANCHORED : 0) | (mask & 2 ? PCRE2_ENDANCHORED : 0)
        | (mask & 4 ? PCRE2_NOTEMPTY : 0) | (mask & 8 ? PCRE2_NOTEMPTY_ATSTART : 0)
        | (mask & 16 ? PCRE2_NOTBOL : 0) | (mask & 32 ? PCRE2_NOTEOL : 0);
}
static void range(const PCRE2_SIZE *vector, uint32_t group, PCRE2_SIZE length) {
    const PCRE2_SIZE start = vector[group * 2], end = vector[group * 2 + 1];
    if (start == PCRE2_UNSET) { putchar('-'); return; }
    if (start > length || end > length) { exit(3); }
    printf("%zu:%" PRId64, (size_t)start, (int64_t)end - (int64_t)start);
}
static void mark_text(const void *mark, int word, PCRE2_SIZE pattern_length) {
    if (!mark) { return; }
    const unsigned length = word ? ((const uint16_t *)mark)[-1] : ((const uint8_t *)mark)[-1];
    if (length > pattern_length) { exit(3); }
    for (unsigned i = 0; i < length; ++i) {
        if (word) { printf("%04X", (unsigned)((const uint16_t *)mark)[i]); }
        else { printf("%02X", (unsigned)((const uint8_t *)mark)[i]); }
    }
}
int main(void) {
    char line[65536];
    while (fgets(line, sizeof(line), stdin)) {
        const size_t size = strlen(line); if (!size || line[size - 1] != '\n') { return 2; } line[size - 1] = 0;
        char *v[14], *cursor = line;
        for (unsigned i = 0; i < 14; ++i) {
            v[i] = cursor; char *sep = strchr(cursor, '|');
            if (i < 13) { if (!sep) { return 2; } *sep = 0; cursor = sep + 1; }
            else if (sep) { return 2; }
        }
        const uint32_t profile = number(v[1]), jit = number(v[2]), defaults = number(v[3]), mask = number(v[4]), partial = number(v[5]);
        if (profile > 3 || (jit != 0 && jit != 1 && jit != 7) || defaults > 63 || mask > 63 || partial > 3) { return 2; }
        const int word = profile >= 2;
        PCRE2_SIZE plen, slen, error_offset = 0;
        void *pattern = units(v[6], word, &plen), *subject = units(v[7], word, &slen);
        const uint32_t start = number(v[8]), limit = number(v[9]), depth = number(v[10]), heap = number(v[11]);
        const uint32_t flags = number(v[12]) | (profile & 1 ? PCRE2_UTF : 0) | policy(defaults & 3), extras = number(v[13]);
        void *compile_context = word ? (void *)pcre2_compile_context_create_16(NULL) : (void *)pcre2_compile_context_create_8(NULL);
        if (!compile_context) { return 3; }
        if (word) {
            pcre2_set_newline_16(compile_context, PCRE2_NEWLINE_LF); pcre2_set_bsr_16(compile_context, PCRE2_BSR_UNICODE);
            pcre2_set_parens_nest_limit_16(compile_context, 512); pcre2_set_max_pattern_length_16(compile_context, 4096);
            pcre2_set_max_varlookbehind_16(compile_context, 255); pcre2_set_max_pattern_compiled_length_16(compile_context, 1048576);
            pcre2_set_compile_extra_options_16(compile_context, extras);
        } else {
            pcre2_set_newline_8(compile_context, PCRE2_NEWLINE_LF); pcre2_set_bsr_8(compile_context, PCRE2_BSR_UNICODE);
            pcre2_set_parens_nest_limit_8(compile_context, 512); pcre2_set_max_pattern_length_8(compile_context, 4096);
            pcre2_set_max_varlookbehind_8(compile_context, 255); pcre2_set_max_pattern_compiled_length_8(compile_context, 1048576);
            pcre2_set_compile_extra_options_8(compile_context, extras);
        }
        int error = 0;
        void *code = word ? (void *)pcre2_compile_16(pattern, plen, flags, &error, &error_offset, compile_context)
                          : (void *)pcre2_compile_8(pattern, plen, flags, &error, &error_offset, compile_context);
        if (word) { pcre2_compile_context_free_16(compile_context); } else { pcre2_compile_context_free_8(compile_context); }
        printf("%s|%u|%u|%u|%u|%u|", v[0], profile, jit, defaults, mask, partial);
        if (!code) { printf("E|%d|%zu||||0\n", error, (size_t)error_offset); free(pattern); free(subject); continue; }
        if (jit) {
            const int result = word ? pcre2_jit_compile_16(code, jit) : pcre2_jit_compile_8(code, jit);
            if (result != 0 && result != PCRE2_ERROR_JIT_BADOPTION && result != PCRE2_ERROR_JIT_UNSUPPORTED) { return 3; }
        }
        uint32_t captures = 0;
        if ((word ? pcre2_pattern_info_16(code, PCRE2_INFO_CAPTURECOUNT, &captures) : pcre2_pattern_info_8(code, PCRE2_INFO_CAPTURECOUNT, &captures)) || captures > 256) { return 3; }
        void *data = word ? (void *)pcre2_match_data_create_from_pattern_16(code, NULL) : (void *)pcre2_match_data_create_from_pattern_8(code, NULL);
        void *context = word ? (void *)pcre2_match_context_create_16(NULL) : (void *)pcre2_match_context_create_8(NULL);
        if (!data || !context) { return 3; }
        if (word) {
            if (limit) { pcre2_set_match_limit_16(context, limit); } if (depth) { pcre2_set_depth_limit_16(context, depth); } if (heap) { pcre2_set_heap_limit_16(context, heap); }
        } else {
            if (limit) { pcre2_set_match_limit_8(context, limit); } if (depth) { pcre2_set_depth_limit_8(context, depth); } if (heap) { pcre2_set_heap_limit_8(context, heap); }
        }
        const uint32_t options = policy(mask | (defaults & ~3u)) | (partial & 1 ? PCRE2_PARTIAL_SOFT : 0) | (partial & 2 ? PCRE2_PARTIAL_HARD : 0);
        const int result = word ? pcre2_match_16(code, subject, slen, start, options, data, context) : pcre2_match_8(code, subject, slen, start, options, data, context);
        if (!result) { return 3; }
        const char kind = result > 0 ? 'M' : result == PCRE2_ERROR_NOMATCH ? 'N' : result == PCRE2_ERROR_PARTIAL ? 'P' : 'X';
        const PCRE2_SIZE *vector = word ? pcre2_get_ovector_pointer_16(data) : pcre2_get_ovector_pointer_8(data);
        printf("%c|%d|0|", kind, result);
        if (kind == 'M' || kind == 'P') { range(vector, 0, slen); } putchar('|');
        if (kind == 'M') { for (uint32_t group = 0; group <= captures; ++group) { if (group) { putchar(','); } range(vector, group, slen); } } putchar('|');
        if (kind == 'M' || kind == 'P' || kind == 'N') { mark_text(word ? (const void *)pcre2_get_mark_16(data) : (const void *)pcre2_get_mark_8(data), word, plen); }
        printf("|%u\n", captures);
        if (word) { pcre2_match_context_free_16(context); pcre2_match_data_free_16(data); pcre2_code_free_16(code); }
        else { pcre2_match_context_free_8(context); pcre2_match_data_free_8(data); pcre2_code_free_8(code); }
        free(pattern); free(subject);
    }
    return ferror(stdin) || ferror(stdout) ? 2 : 0;
}
