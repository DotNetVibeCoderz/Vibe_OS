/* Buitenzorg C runtime (userland/c): termios.h -- how the terminal's keys arrive.
 * ICANON on = whole lines; off = single keys; ISIG off too = Ctrl+C is a key. */
#ifndef BZ_TERMIOS_H
#define BZ_TERMIOS_H
typedef unsigned char cc_t;
typedef unsigned tcflag_t;
#define NCCS 20
struct termios { tcflag_t c_iflag, c_oflag, c_cflag, c_lflag; cc_t c_cc[NCCS]; };
#define ICRNL 0x100
#define IXON 0x400
#define BRKINT 0x2
#define INPCK 0x10
#define ISTRIP 0x20
#define OPOST 0x1
#define ONLCR 0x4
#define CS8 0x30
#define ISIG 0x1
#define ICANON 0x2
#define ECHO 0x8
#define IEXTEN 0x8000
#define VTIME 5
#define VMIN 6
#define TCSANOW 0
#define TCSADRAIN 1
#define TCSAFLUSH 2
int tcgetattr(int fd, struct termios *t);
int tcsetattr(int fd, int when, const struct termios *t);
void cfmakeraw(struct termios *t);
#endif
