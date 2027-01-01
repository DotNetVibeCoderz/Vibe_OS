/* LANG says which language the desktop speaks, before main() reads the environment */
#include <bz.h>
#include <stdlib.h>
__attribute__((constructor)) static void set_language(void) {
    enum { SETTING = 53, GET = 0, LANGUAGE = 7 };
    setenv("LANG", bz_syscall(SETTING, GET, LANGUAGE, 0) == 1 ? "en_US.UTF-8" : "id_ID.UTF-8", 1);
}
