#!/usr/bin/env python3
"""Build Peramban, the browser: the NetSurf engine with QuickJS, curl, mbedTLS,
FreeType and HarfBuzz, and our own front end (userland/browser), against the C library
of userland/posix.

    python scripts/build-browser.py [x86_64|aarch64|riscv64|all] [--jobs N] [--only LIB]

The sources are downloaded once (pinned by SHA-256) into
kernel/target/browser/dl and unpacked into kernel/target/browser/src; nothing
of them is in this repository. The result is
kernel/target/browser/elf/<arch>/PERAMBAN.ELF and kernel/target/browser/res,
which bzimage puts on the images when they are there.

Needs zig (scripts/fetch-doom.*), perl (Git for Windows has one) and
scripts/prepare-posix.sh, which is run first.
"""
import argparse, concurrent.futures, difflib, hashlib, os, re, shutil, struct, subprocess, sys, tarfile, urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace("\\", "/")
OUT = ROOT + "/kernel/target/browser"
SRC = OUT + "/src"
OWN = ROOT + "/userland/browser"
POSIX = ROOT + "/kernel/target/posix"

NETSURF_COMMIT = "93d00ff098eba19c9a655da9a8ceeda3c9a1eae5"
PACKAGES = {
    "netsurf": (f"https://github.com/etonedemid/netsurf-switch/archive/{NETSURF_COMMIT}.tar.gz", "157a196dbdfdb676e0ea7925df972e76c88b889503976cc1effede3405a17143"),
    "zlib": ("https://github.com/madler/zlib/releases/download/v1.4/zlib-1.4.tar.gz", "02dd159783677a749c04adbdd02b55b8a2bcc7e054f51b76b549199a916ad584"),
    "libpng": ("https://download.sourceforge.net/libpng/libpng-1.6.59.tar.gz", "86a3e4b501f7f50e392c4e456ea158893e9a595b1c63eb88c7bb9f6cf8772dad"),
    "jpeg": ("https://github.com/libjpeg-turbo/libjpeg-turbo/releases/download/3.2.2/libjpeg-turbo-3.2.2.tar.gz", "6d47c2b56790451c118a7a5d6a905c7a0f0ca51ba7adeaf5321f576d95ed385a"),
    "webp": ("https://storage.googleapis.com/downloads.webmproject.org/releases/webp/libwebp-1.6.0.tar.gz", "e4ab7009bf0629fd11982d4c2aa83964cf244cffba7347ecd39019a9e38c4564"),
    "brotli": ("https://github.com/google/brotli/archive/refs/tags/v1.2.1.tar.gz", "98d35d11a78dc453aebb7d10c3748f3f73ff78c8267c0dc697b8631f67bf7e8f"),
    "freetype": ("https://download.savannah.gnu.org/releases/freetype/freetype-2.15.0.tar.gz", "9186627467a616d9a9e3e574748ac0c45fa77398e6364edef3041a8ba8d92f64"),
    "mbedtls": ("https://github.com/Mbed-TLS/mbedtls/releases/download/mbedtls-3.6.8/mbedtls-3.6.8.tar.bz2", "bc54b818e87f49c0b3281dd85d24adaede0e63b4e822e3fbd49c005a38b9595b"),
    "curl": ("https://github.com/curl/curl/releases/download/curl-8_24_0/curl-8.24.0.tar.gz", "879678355aba249bff88332d297dae28c606dbd435720faa52d166c2abf15ef4"),
    "expat": ("https://github.com/libexpat/libexpat/releases/download/R_2_11_0/expat-2.11.0.tar.gz", "b3e3fcbb629e4d357a9cc0af5b146b85959bcf1cefe87e529d2c0a9234be737f"),
    "harfbuzz": ("https://github.com/harfbuzz/harfbuzz/releases/download/15.2.0/harfbuzz-15.2.0.tar.xz", "e2ec49090744383cdbe7df808c1cedaafba06a97be8dc4211fe546ba585f12cb"),
    "quickjs": ("https://github.com/quickjs-ng/quickjs/archive/refs/tags/v0.19.0.tar.gz", "99e20b45dc75293abad3a795957de1a5302e16bdbc707c93550aaf20c9891baf"),
}


def read(path):
    with open(path, encoding="utf-8", errors="surrogateescape", newline="") as f:
        return f.read()


def write(path, text):
    """Write only what changed: objects are rebuilt by date."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path) and read(path) == text:
        return
    with open(path, "w", encoding="utf-8", errors="surrogateescape", newline="") as f:
        f.write(text)


# Chinese, Japanese and Korean in 4 MB (Apache 2.0)
DROID = "https://raw.githubusercontent.com/aosp-mirror/platform_frameworks_base/android-4.4.4_r2/data/fonts"
FONTS = "https://raw.githubusercontent.com/google/fonts/cc5661d43cd4f9aad5567033a8e15ca28dc35c86/ofl"
# single files that go to /disk/PERAMBAN: fonts as wide as Arial and Times, and Mozilla's root certificates
FILES = {
    "ARIMO.TTF": (FONTS + "/arimo/Arimo%5Bwght%5D.ttf", "e43898b143ec826ac8cb4034816458a7047fbe0836558de2a1f8c6223ae3e0ca"),
    "ARIMOI.TTF": (FONTS + "/arimo/Arimo-Italic%5Bwght%5D.ttf", "a80fc54fd0233c1dfe298577c4d00f5ae81d5bb83510975e473c47e699b7f4ed"),
    "TINOS.TTF": (FONTS + "/tinos/Tinos-Regular.ttf", "60a0e8ef0c04dd5dd69ffe91025fa2ae5836cbd35600a82ba031977557e2cb61"),
    "TINOSB.TTF": (FONTS + "/tinos/Tinos-Bold.ttf", "393269dbab8899f938db19783eca5eac92eb431f7ae0ab45b8349ca895f1a06b"),
    "TINOSI.TTF": (FONTS + "/tinos/Tinos-Italic.ttf", "5942266ed398b155d7dc23e36833e7ec6be988f2439bdbeb8ef1bede808eaa91"),
    "TINOSBI.TTF": (FONTS + "/tinos/Tinos-BoldItalic.ttf", "a5de79f0fe863ea0954757acb3d47b3ccd0a930ce3dd5b97230cd3866790a06e"),
    "SUNDA.TTF": (FONTS + "/notosanssundanese/NotoSansSundanese%5Bwght%5D.ttf", "28282be9cce5a96e6b5baa3cc48044187f65d610879ff29b1dc5fe5ea465df6a"),
    "JAWA.TTF": (FONTS + "/notosansjavanese/NotoSansJavanese%5Bwght%5D.ttf", "0bcb88de05a855aec38471d6317e860fa2a40d1c3ca93f2736b7c34ad9288d90"),
    "BALI.TTF": (FONTS + "/notosansbalinese/NotoSansBalinese%5Bwght%5D.ttf", "ccca9d3492b86930d8e0272d1e06d9e2e11147489b04d9858aa58e766cc30374"),
    "DEWA.TTF": (FONTS + "/notosansdevanagari/NotoSansDevanagari%5Bwdth,wght%5D.ttf", "14ec4af41f27482216d1c2229f417ff9b1425e1babb014e57d1d40d03229853e"),
    "IBRANI.TTF": (FONTS + "/notosanshebrew/NotoSansHebrew%5Bwdth,wght%5D.ttf", "7ef36a2c3593758cdb622e1bdef4f84523e92fbc3ccc667438dd80ff54c2de88"),
    "THAI.TTF": (FONTS + "/notosansthai/NotoSansThai%5Bwdth,wght%5D.ttf", "5a1c559bb539583c8a1fd99d1c5b9491e5e14478c9cd2bd0970d5c3096cc9ef8"),
    "CJK.TTF": (DROID + "/DroidSansFallback.ttf", "05d71b179ef97b82cf1bb91cef290c600a510f77f39b4964359e3ef88378c79d"),
    "CJK.TXT": (DROID + "/NOTICE", "38751245389e1e23f73e6f5384b5cbe7fa972cc4410c5adc9c04b082a0b9561a"),
    "OFL.TXT": (FONTS + "/arimo/OFL.txt", "11cce536cd2f3864d767003af5dcd739e2e15818cf2279b6175edeadd3960992"),
    "cacert.pem": ("https://curl.se/ca/cacert-2026-12-03.pem", "e356a5219f234da64b8589947e3a6f1ed9fc0906358c8d354d804bf3c0ff2f12"),
}


# ---- sources ------------------------------------------------------------------

def download(url, want, path):
    """A file of the net, once, and only as it is expected."""
    if not os.path.exists(path):
        print(f"build-browser: downloading {url}")
        request = urllib.request.Request(url, headers={"User-Agent": "build-browser"})
        with urllib.request.urlopen(request, timeout=300) as r, open(path + ".part", "wb") as f:
            shutil.copyfileobj(r, f)
        os.replace(path + ".part", path)
    got = hashlib.sha256(open(path, "rb").read()).hexdigest()
    if got != want:
        os.remove(path)
        sys.exit(f"build-browser: {url}: SHA-256 is {got}, expected {want}")
    return path


def fetch():
    os.makedirs(OUT + "/dl", exist_ok=True)
    for name, (url, want) in PACKAGES.items():
        done = f"{SRC}/{name}/.complete"
        if os.path.exists(done) and read(done) == want:
            continue
        path = download(url, want, f"{OUT}/dl/{name}-{want[:12]}{'.tar.bz2' if url.endswith('bz2') else '.tar.gz'}")
        shutil.rmtree(f"{SRC}/{name}", ignore_errors=True)
        with tarfile.open(path) as tar:
            for m in tar:
                rel = m.name.split("/", 1)[1] if "/" in m.name else ""
                parts = rel.split("/")
                # test files have names Windows cannot store; links are not needed
                if not m.isfile() or ".." in parts or ":" in rel or "test" in parts or "tests" in parts or "duktape" in parts:
                    continue
                to = f"{SRC}/{name}/{rel}"
                os.makedirs(os.path.dirname(to), exist_ok=True)
                with open(to, "wb") as f:
                    shutil.copyfileobj(tar.extractfile(m), f)
        write(done, want)
        print(f"build-browser: {name} unpacked")


def perl(script, cwd, *args):
    exe = shutil.which("perl") or "C:/Program Files/Git/usr/bin/perl.exe"
    return subprocess.run([exe, script, *args], cwd=cwd, check=True, capture_output=True).stdout


def generate():
    ns = SRC + "/netsurf"
    patches()
    for lib, script, made in (("libparserutils", "build/make-aliases.pl", "src/charset/aliases.inc"), ("libhubbub", "build/make-entities.pl", "src/tokeniser/entities.inc")):
        if not os.path.exists(f"{ns}/{lib}/{made}"):
            perl(script, f"{ns}/{lib}")
    psl = f"{ns}/libnspsl/src/psl.inc"
    if not os.path.exists(psl):
        out = perl("src/genpubsuffix.pl", f"{ns}/libnspsl", "public_suffix_list.dat")
        with open(psl, "wb") as f:
            f.write(out)
    # the JavaScript part of the DOM, as a C array
    js = open(f"{ns}/netsurf/content/handlers/javascript/quickjs/runtime.js", "rb").read()
    write(f"{OUT}/gen/quickjs/runtime.js.inc", "unsigned char runtime_js[] = {" + ",".join(map(str, js)) + ",0};\nunsigned int runtime_js_len = %d;\n" % len(js))
    write(f"{OUT}/gen/testament.h", '#ifndef NETSURF_REVISION_H\n#define NETSURF_REVISION_H\n#define WT_ROOT "."\n#define WT_HOSTNAME "buitenzorg"\n#define WT_REVID "%s"\n'
          '#define WT_COMPILEDATE "2026"\n#define WT_BRANCHPATH "netsurf-switch"\n#define WT_BRANCHISMASTER 1\n#define WT_NO_SVN 1\n#define GIT_WT 1\n#define USERNAME "buitenzorg"\n#define WT_ROOTPATH "."\n#define WT_MODIFIED 0\n#define WT_MODIFICATIONS {}\n#endif\n' % NETSURF_COMMIT[:12])

    # installed, libdom's binding to the parser is dom/bindings/hubbub
    for f in ("hubbub/parser.h", "hubbub/errors.h", "xml/xmlparser.h", "xml/xmlerror.h"):
        write(f"{OUT}/gen/include/dom/bindings/{f}", read(f"{ns}/libdom/bindings/{f}"))

    png = SRC + "/libpng"
    write(png + "/pnglibconf.h", read(png + "/scripts/pnglibconf.h.prebuilt"))

    # libjpeg-turbo's three configuration headers
    jpeg = SRC + "/jpeg/src"
    values = {"JPEG_LIB_VERSION": "62", "VERSION": "3.2.2", "LIBJPEG_TURBO_VERSION_NUMBER": "3002002", "BUILD": "1", "HIDDEN": '__attribute__((visibility("hidden")))',
              "INLINE": "inline __attribute__((always_inline))", "THREAD_LOCAL": "__thread", "CMAKE_PROJECT_NAME": "libjpeg-turbo", "SIZE_T": "8", "SIMD_ARCHITECTURE": "NONE", "COPYRIGHT_YEAR": "2026"}
    on = {"C_ARITH_CODING_SUPPORTED", "D_ARITH_CODING_SUPPORTED", "HAVE_BUILTIN_CTZL"}
    for name in ("jconfig.h", "jconfigint.h", "jversion.h"):
        text = read(f"{jpeg}/{name}.in")
        text = re.sub(r"#cmakedefine (\w+)(.*)", lambda m: f"#define {m[1]} 1" if m[1] in on else f"/* no {m[1]} */", text)
        write(f"{jpeg}/{name}", re.sub(r"@(\w+)@", lambda m: values[m[1]], text))

    # FreeType: with the zlib, libpng and brotli that are here anyway
    options = SRC + "/freetype/include/freetype/config/ftoption.h"
    text = read(options)
    for name in ("SYSTEM_ZLIB", "USE_PNG", "USE_BROTLI"):
        text = text.replace(f"/* #define FT_CONFIG_OPTION_{name} */", f"#define FT_CONFIG_OPTION_{name}")
    write(options, text)
    write(SRC + "/freetype/include/freetype/config/ftmodule.h", "\n".join(f"FT_USE_MODULE( {kind}, {name} )" for kind, name in (
        ("FT_Module_Class", "autofit_module_class"), ("FT_Driver_ClassRec", "tt_driver_class"), ("FT_Driver_ClassRec", "cff_driver_class"), ("FT_Module_Class", "psaux_module_class"),
        ("FT_Module_Class", "psnames_module_class"), ("FT_Module_Class", "pshinter_module_class"), ("FT_Module_Class", "sfnt_module_class"), ("FT_Renderer_Class", "ft_smooth_renderer_class"))) + "\n")

    write(OUT + "/gen/curl/curl_config.h", CURL_CONFIG)
    write(OUT + "/gen/expat/expat_config.h", "#define XML_NS 1\n#define XML_DTD 1\n#define XML_GE 1\n#define XML_CONTEXT_BYTES 1024\n#define BYTEORDER 1234\n#define HAVE_GETRANDOM 1\n#define HAVE_UNISTD_H 1\n#define HAVE_STDINT_H 1\n")


CURL_CONFIG = "/* made by scripts/build-browser.py */\n" + "".join(f"#define {n} 1\n" for n in """
CURL_DISABLE_ALTSVC CURL_DISABLE_NEGOTIATE_AUTH CURL_DISABLE_KERBEROS_AUTH CURL_DISABLE_AWS CURL_DISABLE_HTTPSIG CURL_DISABLE_DICT CURL_DISABLE_DOH
CURL_DISABLE_FTP CURL_DISABLE_GETOPTIONS CURL_DISABLE_GOPHER CURL_DISABLE_IMAP CURL_DISABLE_LDAP CURL_DISABLE_LDAPS CURL_DISABLE_LIBCURL_OPTION
CURL_DISABLE_MQTT CURL_DISABLE_NETRC CURL_DISABLE_POP3 CURL_DISABLE_IPFS CURL_DISABLE_RTSP CURL_DISABLE_SMTP CURL_DISABLE_TELNET CURL_DISABLE_TFTP
CURL_DISABLE_CA_SEARCH CURL_DISABLE_SMB USE_IPV6 HAVE_ARPA_INET_H HAVE_ATOMIC HAVE_ACCEPT4 HAVE_FCHMOD HAVE_FNMATCH HAVE_BASENAME HAVE_BOOL_T
HAVE_CLOCK_GETTIME_MONOTONIC HAVE_DIRENT_H HAVE_OPENDIR HAVE_EXPLICIT_BZERO HAVE_FCNTL HAVE_FCNTL_H HAVE_FCNTL_O_NONBLOCK HAVE_FREEADDRINFO HAVE_FSEEKO
HAVE_DECL_FSEEKO HAVE_GETADDRINFO HAVE_GETADDRINFO_THREADSAFE HAVE_GETEUID HAVE_GETHOSTNAME HAVE_GETPEERNAME HAVE_GETSOCKNAME HAVE_GETTIMEOFDAY
HAVE_GMTIME_R HAVE_SA_FAMILY_T HAVE_IOCTL_FIONBIO HAVE_LIBGEN_H CURL_HAVE_ZLIB HAVE_BROTLI HAVE_LOCALE_H HAVE_LOCALTIME_R HAVE_SUSECONDS_T HAVE_NETDB_H
HAVE_NETINET_IN_H HAVE_NETINET_TCP_H HAVE_NETINET_UDP_H HAVE_NET_IF_H HAVE_PIPE HAVE_PIPE2 HAVE_EVENTFD HAVE_POLL HAVE_REALPATH HAVE_POLL_H
HAVE_POSIX_STRERROR_R HAVE_STRERROR_R HAVE_PWD_H HAVE_RECV HAVE_SCHED_YIELD HAVE_SEND HAVE_SENDMSG HAVE_SETLOCALE HAVE_SIGACTION HAVE_SIGNAL HAVE_SIGSETJMP
HAVE_SOCKADDR_IN6_SIN6_SCOPE_ID HAVE_SOCKET HAVE_SOCKETPAIR HAVE_STDATOMIC_H HAVE_STDBOOL_H HAVE_STRCASECMP HAVE_STRINGS_H HAVE_MEMRCHR
HAVE_STRUCT_SOCKADDR_STORAGE HAVE_STRUCT_TIMEVAL HAVE_SYS_EVENTFD_H HAVE_SYS_IOCTL_H HAVE_SYS_PARAM_H HAVE_SYS_POLL_H HAVE_SYS_RESOURCE_H
HAVE_SYS_SELECT_H HAVE_SYS_TYPES_H HAVE_SYS_UN_H HAVE_TERMIOS_H HAVE_UNISTD_H HAVE_UTIME HAVE_UTIMES HAVE_UTIME_H HAVE_THREADS_POSIX
USE_RESOLV_THREADED USE_MBEDTLS HAVE_MBEDTLS_DES_CRYPT_ECB HAVE_LONGLONG STDC_HEADERS HAVE_ARC4RANDOM_NOT
""".split()) + """#define CURL_OS "Buitenzorg"
#define SIZEOF_INT 4
#define SIZEOF_LONG 8
#define SIZEOF_LONG_LONG 8
#define SIZEOF_OFF_T 8
#define SIZEOF_CURL_OFF_T 8
#define SIZEOF_CURL_SOCKET_T 4
#define SIZEOF_SIZE_T 8
#define SIZEOF_TIME_T 8
#define SIZEOF_SA_FAMILY_T 2
#define CURL_EXTERN_SYMBOL
#define HAVE_FILE_OFFSET_BITS 1
#define _FILE_OFFSET_BITS 64
"""


PATCH = OWN + "/engine.patch"


def original():
    """The files of NetSurf as they were published: name -> bytes."""
    url, want = PACKAGES["netsurf"]
    with tarfile.open(f"{OUT}/dl/netsurf-{want[:12]}.tar.gz") as tar:
        return {m.name.split("/", 1)[1]: tar.extractfile(m).read() for m in tar if m.isfile() and os.path.exists(f"{SRC}/netsurf/{m.name.split('/', 1)[1]}")}


def added():
    """Sources of ours in NetSurf's folders."""
    names = original()
    found = (os.path.relpath(os.path.join(at, f), SRC + "/netsurf").replace(os.sep, "/") for at, _, files in os.walk(SRC + "/netsurf") for f in files if f.endswith((".c", ".h")))
    return sorted(f for f in found if f not in names)


def patches():
    """What has to be different here in the engine itself (engine.patch)."""
    done, now = SRC + "/netsurf/.patched", hashlib.sha1(open(PATCH, "rb").read()).hexdigest()
    if os.path.exists(done) and read(done) == now:
        return
    for name, data in original().items():
        path = f"{SRC}/netsurf/{name}"
        if open(path, "rb").read() != data:
            with open(path, "wb") as f:
                f.write(data)
    for name in re.findall(r"^--- /dev/null\n\+\+\+ b/(.*)$", read(PATCH), re.M):
        if os.path.exists(f"{SRC}/netsurf/{name}"):
            os.remove(f"{SRC}/netsurf/{name}")
    # not as a part of the repository this folder lies in
    subprocess.run(["git", "apply", "-p1", "--whitespace=nowarn", PATCH], cwd=SRC + "/netsurf", check=True, env=dict(os.environ, GIT_CEILING_DIRECTORIES=SRC))
    write(done, now)


def make_patch():
    """engine.patch from what was changed in kernel/target/browser/src/netsurf."""
    out = []
    for name, old in sorted(original().items()):
        new = open(f"{SRC}/netsurf/{name}", "rb").read()
        if new != old and b"\r\n" in old and b"\0" not in old:   # an editor may have changed the line ends
            new = new.replace(b"\r\n", b"\n").replace(b"\n", b"\r\n")
        elif new != old and b"\r" not in old:
            new = new.replace(b"\r\n", b"\n")
        if new != old:
            lines = [t.decode("latin-1").splitlines(keepends=True) for t in (old, new)]
            out += [l if l.endswith("\n") else l + "\n\\ No newline at end of file\n" for l in difflib.unified_diff(*lines, "a/" + name, "b/" + name)]
    for name in added():
        lines = open(f"{SRC}/netsurf/{name}", encoding="latin-1", newline="\n").read().replace("\r\n", "\n").splitlines(keepends=True)
        out += difflib.unified_diff([], lines, "/dev/null", "b/" + name)
    data = "".join(out).encode("latin-1")
    with open(PATCH, "wb") as f:
        f.write(data)
    write(SRC + "/netsurf/.patched", hashlib.sha1(data).hexdigest())
    print(f"build-browser: {PATCH}: {len(data)} bytes")


# ---- what is compiled ----------------------------------------------------------

def under(folder, *names):
    return [f"{folder}/{n}" for n in names]


def every(folder, skip=()):
    return sorted(f"{folder}/{f}" for f in os.listdir(folder) if f.endswith(".c") and f not in skip)


def libraries():
    ns, L = SRC + "/netsurf", {}
    jpeg = SRC + "/jpeg/src"
    cmake = read(SRC + "/jpeg/CMakeLists.txt")
    listed = cmake[cmake.index("set(JPEG_SOURCES src/jcapimin.c"):]
    L["zlib"] = (every(SRC + "/zlib"), ["-DHAVE_UNISTD_H", "-DHAVE_STDARG_H", "-D_LARGEFILE64_SOURCE=1"], [SRC + "/zlib"])
    L["png"] = (every(SRC + "/libpng", ("example.c", "pngtest.c")), ["-DPNG_ARM_NEON_OPT=0", "-DPNG_RISCV_RVV_OPT=0"], [SRC + "/libpng", SRC + "/zlib"])
    L["jpeg"] = ([f"{SRC}/jpeg/{f}" for f in re.findall(r"src/[\w/.-]+\.c", listed[:listed.index(")")])] + under(jpeg, "jaricom.c", "jcarith.c", "jdarith.c"), [], [jpeg])
    L["webp"] = (sum((every(f"{SRC}/webp/src/{d}") for d in ("dec", "demux", "dsp", "utils")), []) + every(SRC + "/webp/sharpyuv"), [], [SRC + "/webp"])
    L["brotli"] = (every(SRC + "/brotli/c/common") + every(SRC + "/brotli/c/dec"), [], [SRC + "/brotli/c/include"])
    ft = SRC + "/freetype/src"
    L["freetype"] = (under(ft, *("base/" + n for n in ("ftsystem.c", "ftinit.c", "ftdebug.c", "ftbase.c", "ftbbox.c", "ftglyph.c", "ftbitmap.c", "ftfstype.c", "ftgasp.c", "ftmm.c", "ftstroke.c", "ftsynth.c")),
                               "cff/cff.c", "sfnt/sfnt.c", "truetype/truetype.c", "smooth/smooth.c", "autofit/autofit.c", "cache/ftcache.c", "gzip/ftgzip.c", "lzw/ftlzw.c", "psaux/psaux.c", "pshinter/pshinter.c", "psnames/psnames.c"),
                     ["-DFT2_BUILD_LIBRARY"], [SRC + "/freetype/include", SRC + "/zlib", SRC + "/libpng", SRC + "/brotli/c/include"])
    # joins and places the letters of Arabic, Javanese, Thai, ...
    L["harfbuzz"] = ([SRC + "/harfbuzz/src/harfbuzz.cc"], ["-std=c++17", "-fno-exceptions", "-fno-rtti", "-fno-threadsafe-statics", "-DNDEBUG", *("-DHB_NO_" + x for x in "MT AAT COLOR DRAW PAINT MATH BUFFER_SERIALIZE BUFFER_VERIFY BUFFER_MESSAGE OPEN GETENV SETLOCALE NAME STYLE VERTICAL ATEXIT".split())], [SRC + "/harfbuzz/src"])
    L["mbedtls"] = (every(SRC + "/mbedtls/library"), [f'-DMBEDTLS_USER_CONFIG_FILE="{OWN}/config/mbedtls_user.h"'],
                    [SRC + "/mbedtls/include", SRC + "/mbedtls/library", SRC + "/mbedtls/3rdparty/everest/include", SRC + "/mbedtls/3rdparty/p256-m"])
    curl = SRC + "/curl/lib"
    L["curl"] = (sum((every(f"{curl}{d}", ("dllmain.c",)) for d in ("", "/vauth", "/vdns", "/vquic", "/vssh", "/vtls", "/curlx")), []),
                 ["-DHAVE_CONFIG_H", "-DBUILDING_LIBCURL", "-DCURL_STATICLIB", "-D_GNU_SOURCE"],
                 [OUT + "/gen/curl", SRC + "/curl/include", curl, SRC + "/mbedtls/include", SRC + "/zlib", SRC + "/brotli/c/include"])
    # the command `curl`
    L["curltool"] = (every(SRC + "/curl/src", ("curlinfo.c",)) + every(SRC + "/curl/src/toolx"), ["-DHAVE_CONFIG_H", "-DCURL_STATICLIB", "-D_GNU_SOURCE"],
                     [OUT + "/gen/curl", SRC + "/curl/include", curl, SRC + "/curl/src", SRC + "/zlib", SRC + "/brotli/c/include"])
    L["expat"] = ([f for f in every(SRC + "/expat/lib", ("xmltok_impl.c", "xmltok_ns.c")) if "random_" not in f or f.endswith("random_getrandom.c")], ["-DHAVE_EXPAT_CONFIG_H", "-DXML_STATIC", "-D_GNU_SOURCE"], [SRC + "/expat/lib", OUT + "/gen/expat"])
    L["quickjs"] = (under(SRC + "/quickjs", "quickjs.c", "libregexp.c", "libunicode.c", "dtoa.c"), ["-D_GNU_SOURCE", '-DCONFIG_VERSION="0.19.0"', "-std=gnu11"], [SRC + "/quickjs"])

    std = ["-D_BSD_SOURCE", "-D_DEFAULT_SOURCE", "-std=c99"]
    both = lambda lib: [f"{ns}/{lib}/include", f"{ns}/{lib}/src"]
    walk = lambda lib, *dirs: sum((every(f"{ns}/{lib}/{d}") for d in dirs), [])
    pu, wc = ns + "/libparserutils/include", ns + "/libwapcaplet/include"
    # another build's leftovers and files that are included by others
    L["wapcaplet"] = (walk("libwapcaplet", "src"), std, both("libwapcaplet"))
    L["parserutils"] = (walk("libparserutils", "src", "src/charset", "src/charset/codecs", "src/charset/encodings", "src/input", "src/utils"), std, both("libparserutils"))
    L["hubbub"] = ([f for f in walk("libhubbub", "src", "src/charset", "src/tokeniser", "src/treebuilder", "src/utils") if "autogenerated" not in f], std, both("libhubbub") + [pu])
    L["dom"] = (sorted(f"{d}/{f}".replace("\\", "/") for d, _, files in os.walk(ns + "/libdom/src") for f in files if f.endswith(".c")) + under(ns + "/libdom/bindings", "hubbub/parser.c", "xml/expat_xmlparser.c"), std,
                both("libdom") + [ns + "/libhubbub/include", pu, wc, SRC + "/expat/lib"])
    L["css"] = ([f for f in sorted(f"{d}/{f}".replace("\\", "/") for d, _, files in os.walk(ns + "/libcss/src") for f in files if f.endswith(".c")) if not f.endswith("css_property_parser_gen.c")], std + ["-D_ALIGNED=__attribute__((aligned))"],
                both("libcss") + [pu, wc])
    L["nsgif"] = (walk("libnsgif", "src"), ["-DNSGIF_NAME=nsgif", "-DNSGIF_VERSION=1.0.0", "-std=c99"], both("libnsgif"))
    L["nsbmp"] = (walk("libnsbmp", "src"), std, both("libnsbmp"))
    L["nsutils"] = (walk("libnsutils", "src"), ["-D_GNU_SOURCE", "-std=c99"], both("libnsutils"))
    L["nspsl"] = (walk("libnspsl", "src"), ["-D_GNU_SOURCE", "-std=c99"], both("libnspsl"))
    L["utf8proc"] = ([ns + "/libutf8proc/src/utf8proc.c"], ["-DUTF8PROC_STATIC", "-std=c99"], both("libutf8proc") + [ns + "/libutf8proc/include/libutf8proc"])
    L["svgtiny"] = ([f for f in walk("libsvgtiny", "src") if "autogenerated" not in f], std, both("libsvgtiny") + [ns + "/libdom/include", OUT + "/gen/include", wc])
    fb = ns + "/libnsfb/src"
    L["nsfb"] = (under(fb, "libnsfb.c", "dump.c", "cursor.c", "palette.c", "plot/api.c", "plot/util.c", "plot/generic.c", "plot/32bpp-xrgb8888.c", "plot/32bpp-xbgr8888.c", "plot/16bpp.c", "plot/8bpp.c",
                       "surface/surface.c", "surface/ram.c"), std + ["-D_POSIX_C_SOURCE=200112L"], both("libnsfb"))

    n = ns + "/netsurf"
    files = under(n + "/content", "content.c", "content_factory.c", "fetch.c", "hlcache.c", "llcache.c", "mimesniff.c", "textsearch.c", "urldb.c", "fs_backing_store.c", "no_backing_store.c")
    files += under(n + "/content/fetchers", "data.c", "resource.c", "curl.c") + every(n + "/content/fetchers/about", ("certificate.c",)) + every(n + "/content/fetchers/file")
    files += under(n + "/content/handlers/image", "image.c", "image_cache.c", "bmp.c", "gif.c", "ico.c", "jpeg.c", "png.c", "svg.c", "webp.c")
    files += under(n + "/content/handlers/css", "css.c", "css_fx.c", "dump.c", "internal.c", "hints.c", "select.c")
    files += under(n + "/content/handlers/javascript", "content.c", "fetcher.c", "quickjs/quickjs.c", "quickjs/qjs_dom.c", "quickjs/qjs_native.c", "quickjs/qjs_module.c", "quickjs/qjs_canvas.c", "quickjs/qjs_socket.c")
    files += every(n + "/content/handlers/html") + every(n + "/content/handlers/text")
    files += under(n + "/utils", *(x + ".c" for x in "bloom corestrings file filepath hashmap hashtable idna libdom log messages nscolour nsoption punycode ssl_certs talloc time url useragent utf8 utils".split()))
    files += every(n + "/utils/http") + every(n + "/utils/nsurl")
    files += under(n + "/desktop", *(x + ".c" for x in ("cookie_manager knockout hotlist mouse plot_style print search searchweb scrollbar textarea version system_colour local_history global_history treeview page-info "
                                                       "bitmap browser browser_window browser_history download frames netsurf cw_helper save_complete save_text selection textinput gui_factory save_pdf font_haru").split()))
    files += under(n + "/frontends/framebuffer", "framebuffer.c", "fbfx.c", "bitmap.c", "schedule.c", "findfile.c")
    includes = [OWN + "/config", OUT + "/gen", n, n + "/include", n + "/frontends", n + "/content/handlers"]
    includes += [f"{ns}/{l}/include" for l in "libcss libdom libhubbub libparserutils libwapcaplet libnsgif libnsbmp libnsutils libnspsl libutf8proc libsvgtiny libnsfb".split()]
    includes += [SRC, SRC + "/curl/include", SRC + "/zlib", SRC + "/libpng", jpeg, SRC + "/webp/src", SRC + "/freetype/include", SRC + "/harfbuzz/src", OUT + "/gen/include", SRC + "/mbedtls/include"]
    flags = std + ["-D_POSIX_C_SOURCE=200809L", "-D_XOPEN_SOURCE=700", "-D_GNU_SOURCE", "-Dnsframebuffer", "-Dsmall", "-DFB_USE_FREETYPE", "-DWITH_JPEG", "-DWITH_CURL", "-DWITH_UTF8PROC", "-DWITH_WEBP", "-DWITH_PNG",
                   "-DWITH_BMP", "-DWITH_GIF", "-DWITH_NS_SVG", "-DWITH_NSPSL", "-UWITH_PDF_EXPORT", "-DLIBICONV_PLUG", "-DSTMTEXPR=1", "-DCURL_STATICLIB", "-DUTF8PROC_STATIC",
                   '-DNETSURF_UA_FORMAT_STRING="Mozilla/5.0 (%s) Peramban/1.0 NetSurf/%d.%d"', '-DNETSURF_HOMEPAGE="about:blank"', "-DNETSURF_LOG_LEVEL=" + LOG,
                   '-DNETSURF_BUILTIN_LOG_FILTER="(level:WARNING || cat:jserrors)"', '-DNETSURF_BUILTIN_VERBOSE_FILTER="(level:VERBOSE || cat:jserrors)"',
                   '-DNETSURF_FB_RESPATH="/disk/PERAMBAN"', '-DNETSURF_FB_FONTPATH="/disk/FONTS"', '-DNETSURF_FB_FONT_SANS_SERIF="PJSANS-R.TTF"', '-DNETSURF_FB_FONT_SANS_SERIF_BOLD="PJSANS-B.TTF"',
                   '-DNETSURF_FB_FONT_SANS_SERIF_ITALIC="PJSANS-R.TTF"', '-DNETSURF_FB_FONT_SANS_SERIF_ITALIC_BOLD="PJSANS-B.TTF"', '-DNETSURF_FB_FONT_SERIF="PJSANS-R.TTF"', '-DNETSURF_FB_FONT_SERIF_BOLD="PJSANS-B.TTF"',
                   '-DNETSURF_FB_FONT_MONOSPACE="JBMONO-R.TTF"', '-DNETSURF_FB_FONT_MONOSPACE_BOLD="JBMONO-B.TTF"', '-DNETSURF_FB_FONT_CURSIVE="PJSANS-R.TTF"', '-DNETSURF_FB_FONT_FANTASY="PJSANS-R.TTF"']
    L["netsurf"] = (files, flags, includes)
    if os.path.isdir(OWN + "/src"):
        L["peramban"] = (every(OWN + "/src"), [f for f in flags if f != "-std=c99"] + ["-std=gnu11", "-Wall", "-Wno-unused-function"], [OWN + "/src"] + includes + [ROOT + "/userland/c/include/.."])
    return L


# ---- compiling ------------------------------------------------------------------

def zig():
    base = ROOT + "/kernel/target/doom/zig/zig"
    return base + ".exe" if os.path.exists(base + ".exe") else base


LOG = os.environ.get("BROWSER_LOG", "WARNING")  # INFO or DEBUG: more for PERAMBAN.ELF -v
CPU = {"x86_64": "-mcpu=x86_64", "aarch64": "-mcpu=generic", "riscv64": "-mcpu=baseline_rv64"}
ENV = dict(os.environ, ZIG_LIB_DIR=POSIX + "/zig-lib")
COMMON = ["-O2", "-fno-sanitize=all", "-fno-stack-protector", "-ffunction-sections", "-fdata-sections", "-fno-strict-aliasing"]


def newest(depfile, dates):
    """The latest date of what an object was made from, None = not known."""
    try:
        text = read(depfile)
    except OSError:
        return None
    text = text.replace("\\\n", " ").replace("\\\r\n", " ")
    text = text[text.index(": ") + 2:]
    latest = 0
    for f in re.findall(r"(?:\\ |\S)+", text):
        f = f.replace("\\ ", " ")
        if f not in dates:
            try:
                dates[f] = os.path.getmtime(f)
            except OSError:
                dates[f] = None
        if dates[f] is None:
            return None
        latest = max(latest, dates[f])
    return latest


def compile_all(arch, libs, jobs):
    dates, todo, objects = {}, [], {}
    for lib, (files, flags, includes) in libs.items():
        args = [zig(), "c++" if files and files[0].endswith(".cc") else "cc", "-target", arch + "-linux-musl", CPU[arch], *COMMON, *([] if "-Wall" in flags else ["-w"]), *flags, *("-I" + i for i in includes)]
        stamp = hashlib.sha1("\0".join(args).encode()).hexdigest()[:10]
        folder = f"{OUT}/obj/{arch}/{lib}"
        os.makedirs(folder, exist_ok=True)
        objects[lib] = []
        for f in files:
            name = re.sub(r"[^\w.-]", "_", os.path.relpath(f, SRC if f.startswith(SRC) else OWN).replace("\\", "/"))[:-2]
            obj = f"{folder}/{name}-{stamp}.o"
            objects[lib].append(obj)
            if os.path.exists(obj):
                latest = newest(obj + ".d", dates)
                if latest is not None and latest <= os.path.getmtime(obj):
                    continue
            todo.append((f, obj, args))

    def one(item):
        f, obj, args = item
        r = subprocess.run([*args, "-MD", "-MF", obj + ".d", "-c", f, "-o", obj], capture_output=True, text=True, encoding="utf-8", errors="replace", env=ENV)
        return f, r.returncode, r.stderr

    bad = 0
    with concurrent.futures.ThreadPoolExecutor(jobs) as pool:
        for i, (f, code, err) in enumerate(pool.map(one, todo)):
            if code or (err.strip() and f.startswith(OWN)):
                print(f"{'FAILED ' if code else ''}{f}\n{err[:3000]}")
            bad += code != 0
            if (i + 1) % 200 == 0:
                print(f"build-browser: {arch} {i + 1} / {len(todo)}", flush=True)
    print(f"build-browser: {arch}: {len(todo)} files compiled, {bad} failed", flush=True)
    return None if bad else objects


def without_debug(elf):
    """The program and its symbol table (crash reports name functions with it),
    without the debug information. (`zig objcopy` gives up on RISC-V.)"""
    shoff, = struct.unpack_from("<Q", elf, 40)
    size, count, names = struct.unpack_from("<HHH", elf, 58)
    heads = [list(struct.unpack_from("<IIQQQQIIQQ", elf, shoff + i * size)) for i in range(count)]
    at = heads[names][4]
    called = {h[0]: elf[at + h[0]:elf.index(b"\0", at + h[0])].decode() for h in heads}
    name = lambda h: called[h[0]]
    end = 64 + struct.unpack_from("<H", elf, 56)[0] * struct.unpack_from("<H", elf, 54)[0]
    for h in heads:
        if h[2] & 2 and h[1] != 8:  # in memory, with bytes in the file
            end = max(end, h[4] + h[5])
    out, new, kept = bytearray(elf[:end]), {}, []
    for i, h in enumerate(heads):
        if i and not h[2] & 2 and name(h) not in (".symtab", ".strtab", ".shstrtab"):
            continue
        new[i] = len(kept)
        kept.append((i, h))
    # Symbols: the sections have other numbers now, and the labels RISC-V code
    # needs until it is linked (`.L...`, 900,000 of them) go.
    symbols, strings, local = bytearray(24), bytearray(1), 1
    tab = next((h for _, h in kept if name(h) == ".symtab"), None)
    if tab:
        base = heads[tab[6]][4]
        for at in range(tab[4] + 24, tab[4] + tab[5], 24):
            text, info, other, s, value, length = struct.unpack_from("<IBBHQQ", elf, at)
            word = elf[base + text:elf.index(b"\0", base + text)]
            if info & 15 > 2 or not word or word.startswith((b".L", b"$")):
                continue
            symbols += struct.pack("<IBBHQQ", len(strings), info, other, new.get(s, 0) if s < 0xFF00 else s, value, length)
            strings += word + b"\0"
            local += info < 16
    for i, h in kept:
        if i and not h[2] & 2:
            data = {".symtab": symbols, ".strtab": strings}.get(name(h)) or elf[h[4]:h[4] + h[5]]
            if name(h) == ".symtab":
                h[7] = local
            h[5] = len(data)
            out += bytes(-len(out) % 16)
            h[4] = len(out)
            out += data
        h[6] = new.get(h[6], 0)
        if h[2] & 0x40:
            h[7] = new.get(h[7], 0)
    out += bytes(-len(out) % 16)
    struct.pack_into("<Q", out, 40, len(out))
    struct.pack_into("<HHH", out, 58, size, len(kept), new[names])
    for _, h in kept:
        out += struct.pack("<IIQQQQIIQQ", *h)
    return bytes(out)


def link(arch, objects):
    """PERAMBAN.ELF, and CURL.ELF from the libraries it shares with it."""
    rest = [l for l in objects if l not in ("peramban", "netsurf", "curltool")]
    return (program(arch, objects, "PERAMBAN.ELF", ["peramban", "netsurf", *rest], f"{OUT}/obj/{arch}/link.txt")
            and program(arch, objects, "CURL.ELF", ["curltool", "curl", "mbedtls", "zlib", "brotli"], f"{OUT}/obj/{arch}/link-curl.txt"))


def program(arch, objects, name, order, listing):
    folder = f"{OUT}/elf/{arch}"
    os.makedirs(folder, exist_ok=True)
    with open(listing, "w", encoding="utf-8") as f:
        for lib in order:
            f.write("".join(f'"{o}"\n' for o in objects.get(lib, [])))
    out = f"{folder}/{name}"
    r = subprocess.run([zig(), "cc", "-target", arch + "-linux-musl", CPU[arch], "-static", "-fno-pie", "-Wl,--image-base=0x400000", "-Wl,--gc-sections", "-g0",
                        "@" + listing, f"{POSIX}/{arch}/libbz.a", "-lm", "-o", out + ".tmp"], capture_output=True, text=True, encoding="utf-8", errors="replace", env=ENV)
    if r.returncode:
        lines = r.stderr.splitlines()
        print("\n".join(sorted(set(l for l in lines if "undefined symbol" in l or "duplicate" in l))[:80]) or r.stderr[:4000])
        return False
    with open(out + ".tmp", "rb") as f:
        elf = without_debug(f.read())
    with open(out, "wb") as f:
        f.write(elf)
    os.remove(out + ".tmp")
    print(f"build-browser: {out} ({os.path.getsize(out)} bytes)")
    return True


def resources():
    """The style sheets and messages of the engine, and our own pages."""
    res = OUT + "/res"
    shutil.rmtree(res, ignore_errors=True)
    os.makedirs(res)
    n = SRC + "/netsurf/netsurf/resources"
    for f in ("default.css", "internal.css", "quirks.css", "adblock.css"):
        shutil.copy(f"{n}/{f}", f"{res}/{f}")
    for name, (url, want) in FILES.items():
        shutil.copy(download(url, want, f"{OUT}/dl/{want[:12]}-{name}"), f"{res}/{name}")
    ours = dict(l.split(":", 1) for l in read(OWN + "/messages.id").splitlines() if ":" in l and l[0] != "#")
    keep = []
    for line in read(n + "/FatMessages").splitlines():
        m = re.match(r"en\.(all|fb)\.([^:]+):(.*)", line)
        if m:
            keep.append(f"{m[2]}:{ours.pop(m[2], m[3])}")
    keep += [f"{k}:{v}" for k, v in ours.items()]
    write(res + "/Messages", "\n".join(keep) + "\n")
    if os.path.isdir(OWN + "/res"):
        shutil.copytree(OWN + "/res", res, dirs_exist_ok=True)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("arch", nargs="?", default="all")
    p.add_argument("--jobs", type=int, default=min(6, os.cpu_count() or 2))
    p.add_argument("--only", help="compile one library")
    p.add_argument("--curl", action="store_true", help="only CURL.ELF, the command `curl`")
    p.add_argument("--make-patch", action="store_true", help="write engine.patch from the changed sources and stop")
    a = p.parse_args()
    if not os.path.exists(zig()):
        sys.exit("build-browser: zig not found (run scripts/fetch-doom.* first)")
    fetch()
    if a.make_patch:
        return make_patch()
    generate()
    libs = libraries()
    if a.only:
        libs = {k: v for k, v in libs.items() if k in a.only.split(",")}
    if a.curl:
        libs = {k: libs[k] for k in ("curltool", "curl", "mbedtls", "zlib", "brotli")}
    ok = True
    for arch in ("x86_64", "aarch64", "riscv64") if a.arch == "all" else (a.arch,):
        objects = compile_all(arch, libs, a.jobs)
        ok = objects is not None and (a.only is not None or a.curl or link(arch, objects)) and ok
        if a.curl and objects:
            ok = program(arch, objects, "CURL.ELF", list(libs), f"{OUT}/obj/{arch}/link-curl.txt") and ok
    if not a.only and not a.curl:
        resources()
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
