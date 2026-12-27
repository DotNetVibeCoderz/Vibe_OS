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
	lw t0,0(a0)
	bnez t0,__cp_cancel
	mv a0,a1
	mv a1,a2
	mv a2,a3
	mv a3,a4
	mv a4,a5
	mv a5,a6
	mv a6,a7
	tail __bz_syscall
__cp_end:
__cp_cancel:
	tail __cancel
