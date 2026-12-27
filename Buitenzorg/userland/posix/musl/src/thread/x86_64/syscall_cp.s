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
.type __syscall_cp_asm,@function
__syscall_cp_asm:
__cp_begin:
	mov (%rdi),%eax
	test %eax,%eax
	jnz __cp_cancel
	mov %rsi,%rdi
	mov %rdx,%rsi
	mov %rcx,%rdx
	mov %r8,%rcx
	mov %r9,%r8
	mov 8(%rsp),%r9
	push 16(%rsp)
	call __bz_syscall
	add $8,%rsp
	ret
__cp_end:
__cp_cancel:
	jmp __cancel
