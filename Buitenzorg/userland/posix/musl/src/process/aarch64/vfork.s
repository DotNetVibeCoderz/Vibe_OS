/* Buitenzorg: no processes of this kind */
.text
.global vfork
.type vfork,%function
vfork:
	mov x0,#-38
	b __syscall_ret
.hidden __syscall_ret
