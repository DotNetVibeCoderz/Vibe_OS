# Remote desktop, services and startup apps

Buitenzorg's screen can be reached from another computer over **VNC** or
**RDP** (Remote Desktop). Every network service and every I/O interface can
be switched on or off, from **Pengaturan > Layanan** or the terminal. You can
also choose **apps that start after you reach the desktop**. None of this
slows the boot: the servers and the startup apps start only after the first
desktop frame.

## Remote desktop

Both servers run in one ring-3 system process, `remote`
(`CLRHOST.ELF --remote vnc=PORT rdp=PORT`). The kernel starts it 2.5 s after
the first desktop frame, and only when a server is switched on. It reads the
screen and injects input through the system-only syscall `SCREEN_OP` (83).
The compositor copies a frame for it only while a server asked for one in the
last 5 seconds, so a desktop that nobody watches costs nothing extra. A
notification appears when somebody connects.

### VNC

```
vnc password "my-secret"     # stored in the secret vault (remote/vnc)
vnc on                       # port 5900 (vnc port N to change it)
```

- RFB 3.8, also 3.3 and 3.7. VNC authentication only: the protocol uses the
  password's first 8 characters. VNC refuses to start until a password is
  set.
- Raw encoding in 32-, 16- or 8-bit pixel formats, chosen by the viewer.
  DesktopSize and Cursor pseudo-encodings are supported.
- A wrong password waits 500 ms before the server closes the connection.
- **VNC is not encrypted.** Use it on a network you trust, or through an SSH
  tunnel: `ssh -L 5900:localhost:5900 administrator@DEVICE` (Buitenzorg's SSH
  server has no port forwarding yet, so for now that means a trusted network).

### RDP

```
rdp on                       # port 3389
```

- TLS only (PROTOCOL_SSL). The certificate is self-signed P-256 (CN=Buitenzorg
  OS), made the first time RDP starts and kept in the vault
  (`remote/rdp-tls`). Its SHA-256 prefix is in the log
  (`[remote] RDP certificate SHA-256 starts ...`), so you can compare it with
  what your client shows.
- **No NLA (CredSSP).** You log in with a Buitenzorg account. The client
  sends the name and password inside the TLS session, and the server checks
  them like the login screen does. Clients that insist on NLA must be told
  not to use it:
  - FreeRDP: `xfreerdp /v:DEVICE /u:administrator /p:PASSWORD /sec:tls /cert:ignore`
  - Windows `mstsc`: put the credentials in the `.rdp` file or in Credential
    Manager (`cmdkey /generic:TERMSRV/DEVICE /user:administrator /pass:...`),
    and add `enablecredsspsupport:i:0` to the `.rdp` file.
- Screen updates are uncompressed fast-path bitmaps in 64x32 tiles, and only
  changed tiles are sent. Keyboard input arrives as scancodes, Unicode
  events or mouse events (with the wheel).
- Not implemented: clipboard, audio, drive or printer redirection, resizing
  the session, bitmap compression.

![The Buitenzorg desktop in the outside RDP client aardwolf, with the "somebody connected" notification](img/remote-rdp-client.png)

### Terminal

```
remote                  # the state of both servers
vnc on|off|status|port N|password "..."
rdp on|off|status|port N
```

The settings are kept in `/disk/REMOTE.CFG`. Passwords and the key are never
stored there; they live in the encrypted vault.

## Services

```
layanan                 # all services and their state (also: services)
layanan on ssh          # ssh, vnc, rdp, deploy, firewall
layanan off rdp
```

Pengaturan > Layanan shows the same five switches. Each one acts at once and
is remembered for the next boot.

![Pengaturan > Layanan](img/settings-services.png)

## I/O interfaces

```
antarmuka               # list (also: iface)
antarmuka off mikrofon
antarmuka on usb-disk
```

| Interface | Off means |
|---|---|
| `jaringan` | every frame to and from the network card is dropped (the loopback to this machine keeps working) |
| `wifi` | the Wi-Fi adapter does not join a network at startup, and its frames are dropped |
| `speaker` | apps get "denied" when they play a sound |
| `mikrofon` | recording is refused |
| `usb-disk` | USB disks are not mounted; mounted ones are unmounted |
| `serial` | input from the serial console is ignored |

The state is kept in `/disk/IO.CFG`. An interface that is off is refused where
it enters the system, so an app cannot get around it.

## Startup apps

```
startup                 # list (also: mulai)
startup add mcalc
startup remove mcalc
```

Or tick **Jalankan setelah masuk desktop** for an app on Pengaturan >
Aplikasi. That page lists installed packages; system apps such as
Kalkulator (`mcalc`) are added with `startup add`. The apps start in order, 800 ms apart, from 2.5 s after the first
desktop frame (at most 12). The list is kept in `/disk/STARTUP.CFG`. Nothing
starts on the self-test boot.

![The Aplikasi page with the startup box](img/settings-startup.png)

## Why the boot stays fast

The normal boot gets only what the first frame needs. Everything else waits
until the first frame is on screen:

- `boot_background` handles USB, network, sound and the wallpaper;
- `startup::tick` in the desktop loop handles the remote server and the
  startup apps.

Reading the three small config files costs one FAT lookup each. Check it with
the `[fastboot]` smoke step (the first frame must arrive within 8000 ms of
kernel start) or the `[boot] first desktop frame` log line.

## Tests

The self-test boot runs three tests:

- **`IO SWITCHES OK`:** switches every interface off and back on.
- **`STARTUP APPS OK`:** adds, saves, reads back and removes an entry.
- **`REMOTE DESKTOP OK`:** checks screen capture and input injection, then
  starts the servers on test ports with a temporary account. It connects with
  the built-in VNC client (wrong password first, then the right one, in
  16-bit colour) and the built-in RDP client (TLS, wrong password first,
  then the right one). Both clients must receive the whole screen and send
  input.

The user's VNC password is put back afterwards.

Two outside clients were tried on a normal boot under QEMU, with the ports
forwarded to the PC:

- `vncdotool` (VNC);
- `aardwolf` (RDP, TLS without NLA, logged in with a Buitenzorg account).

Both showed the desktop, a wrong password was refused, and text typed in
them reached the Terminal. That test found two RDP details the built-in
client did not need:

- the order of the server data blocks;
- the logon notification.

Both are fixed. TigerVNC, RealVNC, FreeRDP and Windows `mstsc` have not been
tried, nor has real hardware.
