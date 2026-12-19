# Internet and the web browser

Buitenzorg reaches the internet through its own network stack: DHCP, DNS,
TCP, and TLS for HTTPS. **Peramban** is the built-in web browser; programs
get the same pieces through `Buitenzorg.Net`.

![Peramban showing a Wikipedia article over HTTPS (TLS 1.3), QEMU, live internet](img/peramban.png)

## Peramban

`run mweb [address]`, the **Peramban** icon on the desktop, or **Start >
Kantor > Peramban**. Type an address and press Enter (`example.com` alone
means `http://example.com`); `<` `>` go back and forward, **Muat ulang** (F5)
reloads, **Beranda** opens the start page with a few sites to try, Ctrl+L
jumps to the address bar. Scroll with the wheel, PageUp / PageDown, the arrow
keys or Space. Links are underlined; hovering one shows its address in the
status line. Pictures in pages (PNG, JPEG, GIF, BMP) load after the text.
Local files open too: `/disk/KEBUN.JPG`, or an `.HTM` page on `/disk`.

The browser shows a page's **structure**: headings, paragraphs, lists,
links, images, preformatted text, quotes, rules, and tables one row per line.
There is **no CSS and no JavaScript**, so modern sites that build their
content with scripts show little; text-oriented sites (`text.npr.org`,
`lite.duckduckgo.com`, Wikipedia's mobile pages, documentation) read well.

## Unduhan (downloads)

`run munduh [address]`, or **Start > Utilitas > Unduhan**. Paste an
`http://` or `https://` address and press Enter: the file goes to
`/disk/UNDUHAN` under an 8.3 name made from the address (`laporan-akhir.pdf`
becomes `LAPORANA.PDF`; a name in use gets a number). Each download shows a
progress bar, the amount and the speed; **Jeda** pauses it, **Lanjutkan**
continues where it stopped (the server is asked for the rest with an HTTP
`Range` request), **Hapus** takes it off the list (an unfinished file is
deleted, a finished one stays). Downloads run one after another in the
background, and the list -- with paused ones -- survives a restart
(`/disk/UNDUHAN/DAFTAR.TXT`).

Files of any size work: the body is written to disk in 256 KiB pieces as it
arrives through the new **`FS_APPEND`** syscall, so nothing is held in memory.

## In the Terminal

| Command | |
|---|---|
| `nslookup example.com` | resolve a name (no argument: the DNS server and the cache) |
| `ping example.com` | ping accepts names now |
| `ipconfig`, `netstat` | address, router, connections |

## IPv6 and network cards

Ethernet cards: virtio-net, Intel e1000 / e1000e (I217-I219), Realtek RTL8139
and RTL8169/8168/8111/8101 (the latter untested on hardware), GENET on the
Pi 4.

## Wi-Fi

Two adapters have drivers: the Raspberry Pi 4's CYW43455 and the Intel
Wireless 8260/8265 found in many laptops. WPA2-Personal (scan, join, DHCP,
rejoin after a drop) is verified on both.

| Command | What it does |
|---|---|
| `wifi scan` | networks around, with WPA2 / WPA2/3 / WPA3 / open |
| `wifi connect SSID PASSWORD` | join; saved in `/disk/WIFI.CFG` and joined at every start |
| `wifi roam` | (Intel) scan again and join the strongest access point of the network |
| `wifi hemat on/off` | power save while connected (off by default) |
| `wifi ht on/off` | (Intel) 802.11n/ac rates (off by default) |
| `wifi disconnect`, `wifi forget` | leave / delete the saved network |

Added 2026-12-20 and **not yet tried on hardware**:

- **WPA3-Personal (SAE).** A WPA3-only network is joined with SAE: on the
  Intel adapter by Buitenzorg itself (`sae.rs`: hunting-and-pecking and
  hash-to-element on P-256, checked against the IEEE 802.11 test vectors),
  then the WPA3 4-way handshake with protected management frames. A network
  offering both WPA2 and WPA3 is joined with WPA2, the verified path. SAE
  needs the password at every join, so for a WPA3 network `WIFI.CFG` also
  holds the password (hex-encoded, not encrypted). The Pi 4's stock firmware
  has no SAE; `wifi connect` then says so.
- **Roaming** (Intel). The strongest access point of the network is joined
  first; one that refuses is left out for a minute and the next one is tried.
  After a drop the connection comes back by itself, and with a weak signal
  (below -70 dBm) it moves to an access point at least 8 dB stronger. The
  adapter does not scan while connected, so that choice uses the list from
  the last scan. The Pi's firmware roams on its own.
- **Power save** follows Linux's defaults; **802.11n/ac** uses 20 MHz, one
  stream and a fixed rate that steps down after failures (no aggregation).

IPv6 sits next to IPv4: every card gets a link-local address (fe80::, from
its MAC), and a router advertisement adds a global one (SLAAC). In the
Terminal: `ipconfig` lists the addresses, `ping6 -r` asks the routers for an
advertisement, `ping6 ADDRESS [count]` pings. Programs cannot use IPv6 yet:
there is no UDP/TCP over IPv6 and no DNS AAAA lookup.

## For programs: `Buitenzorg.Net`

```csharp
using Buitenzorg.Net;

var http = new HttpClient();
var r = http.Get("https://example.com/");      // follows redirects, chunked bodies, Content-Length
Console.WriteLine(r.Status + " " + r.Tls);      // 200 TLSv1_3 TLS13_AES_256_GCM_SHA384
string html = r.Text;                           // r.Body (bytes), r.Header("Content-Type")

var c = TcpConnection.Connect("10.0.2.2", 8000);   // plain TCP (names are resolved)
c.Write("hello\n");
var buf = new byte[1024];
int n = c.Read(buf, 0, buf.Length);             // 0 = the other side closed
c.Close();

var server = new TcpServer(8080);               // accept connections
var client = server.Accept(waitMs: 1000);       // null when none came

long ip = Dns.Resolve("example.com");           // -1 when it does not resolve
```

**Downloads to a file** (`HttpClient.Download`):

```csharp
var r = http.Download("https://example.com/big.zip", "/disk/BIG.ZIP",
    (saved, total) => Console.WriteLine(saved + " / " + total),   // total -1 = unknown
    () => stopRequested);                                           // true = stop, keep what came
// r.Saved = bytes in the file, r.Cancelled = stopped early (call again to resume),
// r.Resumed = continued with Range (206); 416 = the file was already complete
```

Files: `Files.WriteAllBytes(path, bytes)` and `Files.AppendAllBytes(path, bytes,
offset, count)` -- the latter is `FS_APPEND` (68): it fills the tail of the
file's last cluster and links new clusters, so a growing file costs only its
new bytes.

`TlsConnection.Connect(host, 443)` gives a TLS stream directly;
`TlsConnection.AddRoot(der)` trusts one more root certificate (for a server
with a private CA). Calls block the calling thread while they wait -- a UI
program fetches on a background `Thread` and hands the result to the UI with
`Dispatcher.Post`, as Peramban does. Off the device (`dotnet X.dll`) the same
classes run on .NET's sockets, so self-tests work on a PC.

**WebSocket** (RFC 6455, `Buitenzorg.Net.WebSocket`):

```csharp
var ws = WebSocket.Connect("wss://echo.example.org/chat");   // ws:// or wss:// (TLS)
ws.Send("halo");                       // text; ws.Send(byte[]) = binary
var m = ws.Receive();                  // null once the connection closed
if (m != null && m.IsText) Console.WriteLine(m.Text);   // m.Data = the bytes
ws.Close();                            // close handshake, code 1000
```

Pings from the server are answered inside `Receive`, fragmented messages are
put back together, and frames of any length (7-, 16- and 64-bit) work. A
server program answers an upgrade with `WebSocket.Accept(connection,
requestHead)` after reading the HTTP head from a `TcpServer` connection --
Peramban's self-test runs an echo server that way.

Syscalls: **`TCP_OP` (64)** -- connect, send, receive, state, close, listen,
accept; handles belong to the process and close when it ends -- and
**`DNS_RESOLVE` (65)**. See [abi.md](abi.md).

## How it works

- **DNS** (`kernel/bzkernel/src/dns.rs`): A records over UDP port 53 to the
  server from the DHCP lease (QEMU's user network: 10.0.2.3), CNAME chains
  followed, answers cached for their TTL (30 s .. 1 h).
- **TCP for programs** (`appnet.rs`): a per-process handle table over the
  kernel's `tcp.rs`; nothing blocks in the kernel -- programs poll, and every
  call runs the network stack first.
- **TLS** runs in the managed runtime's host (`userland/clrhost/src/netapi.rs`):
  **rustls** without `std`, the RustCrypto primitives, **Mozilla's root
  certificates** (webpki-roots) -- the server's certificate chain, name and
  dates are checked against the real-time clock -- and key material from the
  kernel's `RANDOM` syscall. TLS 1.3 and 1.2.
- **HTTP/1.1** (`Buitenzorg.App/Net.cs`): one request per connection,
  redirects (up to 5), chunked and length-delimited bodies, 8 MB at most.
- The browser (`userland/clr-apps/MWeb`): the page engine -- a tolerant
  HTML tokenizer and a flow layout for the system's three fonts -- runs in
  the host (`userland/clrhost/src/htmlpage.rs`) on the device and in C#
  (`Html.cs`, the same rules) off it: RustCLR keeps strings as UTF-8, so
  indexing into a long page from C# rescans it, and a 250 KB Wikipedia
  article took over two minutes to tokenize; in the host it takes ~80 ms.
  The page view draws only the visible part and crops images to it.
  Measured on QEMU (x86, TCG): that article -- DNS 27 ms, TCP + TLS 304 ms,
  248 KB in 0.75 s, parse 78 ms, layout 173 ms.

Boot check: `MILESTONE: DNS OK` (query building, a CNAME + A answer,
NXDOMAIN); the managed suite's **Peramban** self-test serves pages from a
thread of its own over TCP on the machine's address and browses them
(redirect, chunked body, image, link click, back).

## Forms and cookies

HTML forms submit: a submit button (`<input type=submit|image>`, `<button>`)
or Enter in a field sends the form. GET puts the fields in the address
(`?q=kebun+raya`), POST sends them as `application/x-www-form-urlencoded`.
Text fields, `textarea`, checkboxes / radios (`on` when checked without a
`value`), `select` (the selected option, else the first) and hidden fields
go along; the pressed button's `name=value` too. Enter follows HTML's implicit
submission: through the form's first submit button, or -- in a form without
one -- only when it has a single text field. A `submit` event runs first;
`event.preventDefault()` or an inline `onsubmit="return false"` cancels it.
No file uploads (`multipart/form-data`).

Cookies (`Buitenzorg.Net.CookieJar`, RFC 6265 subset): `Set-Cookie` is stored
per host (host-only, or `Domain=` when it covers the host), matched by path,
expires by `Max-Age` / `Expires`, `Secure` ones go only over HTTPS. Peramban
keeps one jar for pages, pictures and downloads and saves the persistent
cookies in `/disk/APPDATA/MWEB/KUKI.TXT`; session cookies end with the app.
Programs set `HttpClient.Cookies = new CookieJar()` (or `CookieJar.Shared`).
No `SameSite` handling and no third-party blocking (pages cannot make
cross-site requests anyway: there is no `fetch`/XHR).

Host names with only an IPv6 address work too: `TcpConnection.Connect` (and so
`HttpClient`) falls back to `Dns.Resolve6` (syscall `DNS_RESOLVE6` 77, DNS
AAAA) when a name has no A record.

## Radio & Podcast

**Radio & Podcast** (`mradio`, Start menu Multimedia) plays internet radio
stations (MP3 or WAV streams over http/https) through the kernel mixer and
follows podcasts by their RSS address. Episodes are downloaded to
`/disk/APPDATA/MRADIO` and stay there for listening offline. The station list
(`STASIUN.TXT`) and subscriptions (`PODCAST.TXT`) live in the same folder.

## Obrolan (IRC chat)

**Obrolan** (`mobrol`, Start menu Kantor) is a chat client for IRC, the open
chat protocol: enter a server, port (6697 or 7000 = TLS), nickname and
channel, then *Sambung*. Commands in the message box: `/join #kanal`,
`/part`, `/nick nama`, `/msg nama teks`, `/me aksi`, `/quit`; other `/WORD`
lines are sent as raw IRC commands. A message that names you shows a
notification. Settings: `/disk/APPDATA/MOBROL/OBROLAN.CFG`.

## Firewall

`firewall` (or `fw`) in the Terminal filters traffic; rules live in
`/disk/FIREWALL.CFG` and the first matching rule wins.

```
firewall on                       # off by default
firewall default in deny          # what happens when no rule matches
firewall allow in tcp 22          # SSH from anywhere
firewall deny out tcp 25          # no outgoing mail
firewall deny out app mweb        # Peramban may not connect anywhere
firewall allow in udp 7070 from 192.168.1.0/24
firewall                          # rules + drop counters
firewall check out tcp 80 1.2.3.4 # what would happen
```

Incoming rules see new TCP connections (SYN) and UDP datagrams; outgoing rules
see TCP connects and UDP sends, and can name a program (`app NAME`).
Loopback and the machine's own address are never filtered. IPv6 traffic
matches rules that name no address. The per-app permission `network`
(`bz perm`) still decides whether a program may use the network at all.

## Web storage

Peramban keeps `localStorage` per site (`scheme://host:port`; pages from
`/disk` share the site "file") in `/disk/APPDATA/MWEB/STORE`, up to 512 KiB a
site, so it survives closing the browser and restarting. `sessionStorage`
lasts while the page is open. `bz new notes-web` is a template that uses it.

## HTTPS package repositories

`bz repo https://host/path` works like an http repository: the index and the
packages are fetched over TLS (certificates checked against the built-in root
store) by the downloader `munduh --fetch`, then verified by their SHA-256 as
before.

## Limits

- No SVG images (logos on many sites show as a gray box).
- CSS and JavaScript are subsets (see below); no HTTP cache.
- No HTTP/2, no compressed bodies (the browser asks for
  `identity`), no proxy.
- TCP has no window scaling or SACK -- fine for pages, slow for large files.
- One connection per request (no keep-alive).
- WebSocket: no extensions (no `permessage-deflate`), no subprotocol choice;
  `Receive` blocks (use a background thread).


## CSS in Peramban

Peramban applies a subset of CSS: `<style>` blocks, up to four `<link rel="stylesheet">` files (fetched
before the page is laid out) and `style="..."` attributes. Selectors: `*`, `tag`, `.class`, `#id`,
compounds such as `p.note`, and descendant / child combinators; rules with pseudo-classes (`:hover`),
attribute selectors or sibling combinators are ignored. Properties: `color`, `background(-color)`,
`border` (a frame around the block), `font-weight`, `font-size` / `font` (mapped onto the three system
fonts), `display: none | block | inline`, `text-align`, and `margin-left` / `padding-left`. There is no
flexbox, grid, floats or positioning, and no JavaScript.

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
