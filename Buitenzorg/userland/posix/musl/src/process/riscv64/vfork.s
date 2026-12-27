/* Buitenzorg: no processes of this kind */
.text
.global vfork
.type vfork,%function
vfork:
	li a0,-38
	tail __syscall_ret
.hidden __syscall_ret
