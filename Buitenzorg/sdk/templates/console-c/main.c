/* __APPNAME__ -- a console program for Buitenzorg OS in C.
 * The C runtime (userland/c) has stdio, stdlib, string, math, pthread and
 * sockets; relative paths are under /disk. */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int main(int argc, char **argv)
{
    int n = argc > 1 ? atoi(argv[1]) : 10;
    printf("Halo dari __APPNAME__ (C)\n");
    unsigned long long a = 0, b = 1;
    for (int i = 0; i < n; i++) {
        printf("fib(%d) = %llu\n", i, a);
        unsigned long long c = a + b;
        a = b;
        b = c;
    }
    return 0;
}
