/* Buitenzorg: no processes of this kind */
.text
.global vfork
.type vfork,@function
vfork:
	mov $-38,%rdi
	jmp __syscall_ret
.hidden __syscall_ret
