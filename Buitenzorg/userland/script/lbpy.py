# Language benchmark, Python version: the kernel's interpreter (script.rs)
# as a ring-3 program, CLRHOST.ELF LBPY.PY (langbench.rs). The interpreter
# has no lists, so only the fib workload runs here.
#   arg(0) = FIB (default 30); output "@lb fib MICROSECONDS CHECKSUM"
def fib(n):
    if n < 2:
        return n
    return fib(n - 1) + fib(n - 2)

n = 30
if argcount() > 0:
    n = int(arg(0))
t0 = ticks()
r = fib(n)
print("@lb fib " + str((ticks() - t0) * 1000) + " " + str(r))
print("@lb done")
