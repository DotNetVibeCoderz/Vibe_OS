/* QEMU mps2-an386 (ARM MPS2 FPGA board, AN386 image: Cortex-M4).
   SSRAM1 at 0x00000000 holds the code (4 MB); SSRAM2/3 at 0x20000000 is the
   data RAM (4 MB): the 2 MB heap in .bss, the stack at the top. */
MEMORY
{
  FLASH : ORIGIN = 0x00000000, LENGTH = 4M
  RAM   : ORIGIN = 0x20000000, LENGTH = 4M
}
