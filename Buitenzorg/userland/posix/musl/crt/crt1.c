/* Buitenzorg: the kernel enters a program with an empty stack; arguments,
 * environment and the real stack are made by userland/posix/src/start.c. */
#include <features.h>

#define START "_start"

#include "crt_arch.h"

int main();
weak void _init();
weak void _fini();
hidden void __bz_start(int (*)(), void (*)(), void (*)());

void _start_c(long *p)
{
	(void)p;
	__bz_start(main, _init, _fini);
}
