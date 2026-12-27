/* Buitenzorg: in C, userland/posix/src/threads.c */
.text
.global __unmapself
.hidden __unmapself
.hidden __bz_unmapself
.type __unmapself,@function
__unmapself:
	jmp __bz_unmapself
