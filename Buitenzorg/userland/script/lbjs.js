// Language benchmark, JavaScript version: the kernel's interpreter
// (script.rs) as a ring-3 program, CLRHOST.ELF LBJS.JS (langbench.rs).
// The interpreter has no arrays, so only the fib workload runs here.
//   arg(0) = FIB (default 30); output "@lb fib MICROSECONDS CHECKSUM"
function fib(n) {
  if (n < 2) { return n; }
  return fib(n - 1) + fib(n - 2);
}
let n = 30;
if (argcount() > 0) { n = int(arg(0)); }
let t0 = ticks();
let r = fib(n);
print("@lb fib " + str((ticks() - t0) * 1000) + " " + str(r));
print("@lb done");
