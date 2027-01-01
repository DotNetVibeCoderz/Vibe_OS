/* Buitenzorg's POSIX layer: from the kernel's entry to main. Runs on the small
 * stack the kernel gave, without thread-local storage: the program's arguments
 * (PROC_ARGS: the shell's words, or a line split at spaces, "double quotes" group words), an environment,
 * the auxiliary vector musl reads, and a stack of 8 MiB that gets its memory
 * when it is touched. */
#include "bzposix.h"
#include <elf.h>
#include <string.h>

extern const Elf64_Ehdr __ehdr_start HID;
int __libc_start_main(int (*)(), int, char **, void (*)(), void (*)(), void (*)());

uint64_t bz_stack_size = 8u << 20;
const char *bz_program = "program";

#define MAX_ARGS 256
static char args[16384];
static long vector[1 + MAX_ARGS + 1 + 16 + 2 * 16];
static unsigned char entropy[16];

static char *environment[] = {
    "HOME=/disk", "TMPDIR=/ram", "PATH=/bin:/disk", "LANG=C.UTF-8", "TERM=xterm-256color", "COLORTERM=truecolor",
    "USER=buitenzorg", "SSL_CERT_FILE=/etc/ssl/certs/ca-certificates.crt", 0,
};

HID int bz_usual_environment(const char *entry)
{
    for (int i = 0; environment[i]; i++) if (!strcmp(environment[i], entry)) return 1;
    return 0;
}

struct begin {
    int (*main)();
    void (*init)(), (*fini)();
    long *vector;
};

HID void __bz_on_stack(struct begin *b)
{
    __libc_start_main(b->main, (int)b->vector[0], (char **)(b->vector + 1), b->init, b->fini, 0);
    __builtin_unreachable();
}

/* bz_switch(argument, stack top) */
HID void bz_switch(struct begin *b, uint64_t top) __attribute__((__noreturn__));
#if defined(__x86_64__)
__asm__(".text\n.hidden bz_switch\n.global bz_switch\n.type bz_switch,@function\nbz_switch:\n"
        "  mov %rsi, %rsp\n  xor %ebp, %ebp\n  call __bz_on_stack\n  ud2\n");
#elif defined(__aarch64__)
__asm__(".text\n.hidden bz_switch\n.global bz_switch\n.type bz_switch,%function\nbz_switch:\n"
        "  mov sp, x1\n  mov x29, #0\n  mov x30, #0\n  bl __bz_on_stack\n  brk #0\n");
#else
__asm__(".text\n.hidden bz_switch\n.global bz_switch\n.type bz_switch,%function\nbz_switch:\n"
        "  mv sp, a1\n  li s0, 0\n  call __bz_on_stack\n  ebreak\n");
#endif

HID void __bz_start(int (*main)(), void (*init)(), void (*fini)())
{
    static struct begin b;
    uint64_t n = bz_syscall(BZ_PROC_ARGS, (uint64_t)args, sizeof args - 1, 1);
    if (BZ_IS_ERROR(n) || n >= sizeof args) n = 0;
    args[n] = 0;
    long *v = vector;
    long argc = 0;
    v[1 + argc++] = (long)bz_program;
    char *p = args;
    if (n && !args[n - 1]) /* the shell's words */
        for (; p < args + n && argc < MAX_ARGS; p += strlen(p) + 1) v[1 + argc++] = (long)p;
    else while (*p && argc < MAX_ARGS) {
        while (*p == ' ') p++;
        if (!*p) break;
        char *to = p;
        v[1 + argc++] = (long)to;
        int quoted = 0;
        for (; *p && (quoted || *p != ' '); p++) {
            if (*p == '"') quoted = !quoted;
            else *to++ = *p;
        }
        if (*p) p++;
        *to = 0;
    }
    v[0] = argc;
    long *e = v + 1 + argc + 1;
    for (int i = 0; environment[i]; i++) *e++ = (long)environment[i];
    *e++ = 0;
    if (BZ_IS_ERROR(bz_syscall(BZN_RANDOM, (uint64_t)entropy, sizeof entropy, 0))) entropy[0] = 1;
    const Elf64_Ehdr *h = &__ehdr_start;
    long aux[][2] = {
        { AT_PHDR, (long)h + (long)h->e_phoff }, { AT_PHENT, h->e_phentsize }, { AT_PHNUM, h->e_phnum },
        { AT_PAGESZ, 4096 }, { AT_RANDOM, (long)entropy }, { AT_ENTRY, (long)h->e_entry }, { AT_CLKTCK, 100 },
        { AT_EXECFN, (long)bz_program }, { AT_UID, 0 }, { AT_EUID, 0 }, { AT_GID, 0 }, { AT_EGID, 0 }, { AT_SECURE, 0 }, { 0, 0 },
    };
    for (unsigned i = 0; i < sizeof aux / sizeof aux[0]; i++) { *e++ = aux[i][0]; *e++ = aux[i][1]; }
    /* read + write, a page when it is touched */
    uint64_t stack = bz_syscall(BZ_MMAP, bz_stack_size, 1 | 2 | 8, 0);
    if (BZ_IS_ERROR(stack)) {
        bz_write("start: no memory for the stack\n", 31);
        bz_syscall(BZ_EXIT, 127, 0, 0);
    }
    b = (struct begin){ main, init, fini, v };
    bz_switch(&b, stack + bz_stack_size - 64);
}
