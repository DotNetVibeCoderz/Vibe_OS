/* Buitenzorg: THREAD_TLS (87) sets the base of FS */
.text
.global __set_thread_area
.hidden __set_thread_area
.type __set_thread_area,@function
__set_thread_area:
	mov $87,%eax
	syscall
	ret
