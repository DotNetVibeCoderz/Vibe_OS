/* glibc-only heap tuning that musl does not have */
int mallopt(int param, int value) { (void)param; (void)value; return 1; }
int malloc_trim(unsigned long pad) { (void)pad; return 0; }
