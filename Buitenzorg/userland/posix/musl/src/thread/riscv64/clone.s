/* Buitenzorg: in C, userland/posix/src/threads.c */
.text
.global __clone
.hidden __clone
.hidden __bz_clone
.type __clone,%function
__clone:
	tail __bz_clone
