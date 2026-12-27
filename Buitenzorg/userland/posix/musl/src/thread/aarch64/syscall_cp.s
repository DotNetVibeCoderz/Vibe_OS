/* Buitenzorg: a cancellation point: (cancel flag, number, six arguments). The
 * layer below never blocks for good without looking at the flag again, so
 * nothing has to be interrupted between __cp_begin and __cp_end. */
.text
.global __cp_begin
.hidden __cp_begin
.global __cp_end
.hidden __cp_end
.global __cp_cancel
.hidden __cp_cancel
.hidden __cancel
.hidden __bz_syscall
.global __syscall_cp_asm
.hidden __syscall_cp_asm
.type __syscall_cp_asm,%function
__syscall_cp_asm:
__cp_begin:
	ldr w9,[x0]
	cbnz w9,__cp_cancel
	mov x0,x1
	mov x1,x2
	mov x2,x3
	mov x3,x4
	mov x4,x5
	mov x5,x6
	mov x6,x7
	b __bz_syscall
__cp_end:
__cp_cancel:
	b __cancel
