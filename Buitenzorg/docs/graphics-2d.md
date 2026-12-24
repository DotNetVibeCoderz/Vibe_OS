# 2D graphics in managed apps: System.Drawing and SkiaSharp

A managed C# app (a `.DLL` run by RustCLR) can draw with the two 2D libraries
.NET programs actually use -- **`System.Drawing`** (GDI+ style: `Graphics`,
`Bitmap`, `Pen`, brushes, `GraphicsPath`) and **`SkiaSharp`** (`SKCanvas`,
`SKPaint`, `SKPath`, shaders, filters). You compile against the normal NuGet
packages; on the device RustCLR supplies its own implementations instead of
loading the package DLLs:

| | On a PC (`dotnet X.dll`) | On Buitenzorg (RustCLR) |
| --- | --- | --- |
| `System.Drawing.Common` | GDI+ (Windows) | `RustBCL.Drawing` |
| `SkiaSharp` | `libSkiaSharp` | `RustBCL.Skia` |
| Engine | -- | `rustclr-canvas`: tiny-skia (Skia's raster pipeline, ported to Rust), ttf-parser, PNG/JPEG/BMP/GIF codecs |

The RustCLR loader *claims* the assembly names `System.Drawing.Common`,
`System.Drawing.Primitives`, `System.Drawing` and `SkiaSharp`, so the same
assembly runs in both places and the package DLLs never need to be on `/disk`.
It works on x86-64, ARM64 and RISC-V alike (the engine is part of
`CLRHOST.ELF`).

## Showing a picture in a window

Both libraries draw into a bitmap. Show it with Buitenzorg.UI's
`DrawingContext.DrawImage(bitmap, x, y)` (or `Buitenzorg.App.Window.DrawImage`):
it accepts a `System.Drawing.Bitmap`, an `SKBitmap`, an `SKImage` or an
`SKSurface`. On the device the pixels go to the kernel in one `BLIT` (native
`WinBlitRgba`, which converts premultiplied RGBA to the window's format); off
the device the toolkit reads them through the library's own API.

```csharp
using System.Drawing;
using Buitenzorg.UI;
using SD = System.Drawing;       // Buitenzorg.UI has its own Color/Size/Point/Bitmap

public sealed class Sun : Control
{
    readonly SD.Bitmap _bmp = new SD.Bitmap(300, 200);
    protected override Buitenzorg.UI.Size MeasureOverride(Buitenzorg.UI.Size a) => new(300, 200);
    public override void Render(DrawingContext dc)
    {
        using (var g = Graphics.FromImage(_bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(SD.Color.SkyBlue);
            g.FillEllipse(Brushes.Gold, 110, 50, 80, 80);
            g.DrawString("Halo", new SD.Font("Segoe UI", 16), Brushes.White, 10, 10);
        }
        dc.DrawImage(_bmp, Bounds.X, Bounds.Y);
    }
}
```

```csharp
using SkiaSharp;
var bmp = new SKBitmap(300, 200);
using (var c = new SKCanvas(bmp))
{
    c.Clear(SKColors.SkyBlue);
    using var p = new SKPaint { IsAntialias = true, Color = SKColors.White };   // white: a shader is multiplied by the paint's alpha
    p.Shader = SKShader.CreateRadialGradient(new SKPoint(150, 90), 40, new[] { SKColors.White, SKColors.Gold }, SKShaderTileMode.Clamp);
    c.DrawCircle(150, 90, 40, p);
}
dc.DrawImage(bmp, Bounds.X, Bounds.Y);
```

The project file references the packages as usual (both templates do this):

```xml
<PackageReference Include="System.Drawing.Common" Version="10.0.*" />
<PackageReference Include="SkiaSharp" Version="3.119.*" />
<NoWarn>CA1416</NoWarn>   <!-- System.Drawing is "Windows only" to the analyzer -->
```

## Drawing with the GPU (SkiaSharp)

`GRContext.CreateGl()` gives a context when the machine has a GPU Buitenzorg
drives (see [`graphics-3d.md`](graphics-3d.md)), and null otherwise. A surface
made with it is drawn by the GPU, and `DrawImage` shows it without the picture
passing through the program. So write both ways, as on any other system:

```csharp
var info = new SKImageInfo(300, 200, SKColorType.Bgra8888, SKAlphaType.Premul);
using var gpu = GRContext.CreateGl();                 // null: no GPU here
using var surface = gpu != null ? SKSurface.Create(gpu, true, info) : SKSurface.Create(info);
surface.Canvas.Clear(SKColors.SkyBlue);               // an opaque Clear first
surface.Canvas.DrawRoundRect(20, 20, 260, 160, 16, 16, paint);
dc.DrawImage(surface, Bounds.X, Bounds.Y);
```

* Rectangles, lines, large round shapes and linear gradients become triangles.
  Text, small shapes, strokes and pictures are drawn by the CPU once and kept
  as textures: the next frame only places them, in any colour.
* The surface goes on in memory after something the GPU does not do (blend modes
  other than `SrcOver`, runtime blenders) until the next opaque `Clear`.
* `run APP --nogpu` keeps `GRContext` away; `--gpu` offers it even where 3D is
  drawn by the CPU, for a test. On a PC, `RUSTCLR_GPU=software` does that for
  `rustnet run`.

Whether it is faster depends on the GPU, and that has not been measured on a
real one yet. In QEMU, whose virtual GPU is itself drawn by the PC's CPU
(virgl over llvmpipe), 20 scenes of Taman Main take 343 ms on the CPU path and
349 ms on the GPU path: no gain. `run mtaman --ukur` prints both for each scene
on your machine, and how much of the GPU's picture differs from the CPU's
(`beda`, in percent of the pixels; `GAMBAR SALAH` above 3 %). The Raspberry Pi 4 (V3D) and Intel paths are built but untested
with SkiaSharp.

## Fonts

A font family resolves through the host: on Buitenzorg, sans families
(`Segoe UI`, `Arial`, `Helvetica`, ...) map to Plus Jakarta Sans and monospace
ones (`Consolas`, `Courier New`, ...) to JetBrains Mono, both in
`/disk/FONTS`. An absolute path works too. Bold and italic without a face of
their own are synthesised. On a PC the OS fonts are used.

## Where to start

- **Buitenzorg Studio** -- *Proyek baru* -> C# -> *System.Drawing: kebun berayun*
  or *SkiaSharp: jam bunga* (`cs-drawing`, `cs-skia`). F5 builds them on the
  build server (`bz build-server` on a PC, `bz buildsrv URL` on the device) and
  runs them; F6 debugs them (see [debugging](debugging.md)).
- **MagicAppGen** -- templates `managed-drawing` and `managed-skia` (each with a
  `--selftest` that checks pixels); Jack knows both APIs
  (`GetApiReference("system.drawing")`, `GetApiReference("skia")`).
- **Taman Main** (`mtaman`, Start menu *Hiburan*) -- a complete app: eight mini
  games (2D, 3D, board games), an animation gallery (2D and 3D) and a virtual
  pet, every screen drawn either with SkiaSharp or with System.Drawing (F2 or
  the chip in the corner switches the renderer live). Its self-test (48 checks)
  runs every scene with both renderers.

## Limits

What cannot work on a managed-only runtime throws `PlatformNotSupportedException`
with a message naming the alternative: window and device-context handles
(`Graphics.FromHwnd/FromHdc`, `GetHbitmap`, `CopyFromScreen`).
`Bitmap.LockBits` works (2026-12-16): the bits are copied into unmanaged memory
and back on `UnlockBits` (32 bpp ARGB/PARGB/RGB and 24 bpp). Also since
2026-12-16: `SKPath.Op`/`Simplify`/`SKPathOpBuilder` (on the flattened path),
every path effect, Perlin noise, `SKRuntimeEffect` (SkSL interpreted on the
CPU), `SKDocument.CreatePdf` and exact region iterators. PDF pages are vector
drawings since 2026-12-23: paths, clips, gradients, layers and blend modes stay
what they are, pictures keep their own resolution, and text is embedded with
the glyphs used, so it can be selected and searched. What PDF cannot say
(filters, sweep gradients, noise, SkSL) becomes a picture of the area it covers.
Since 2026-12-19 `SKDocument.CreateXps` (each page a
PNG at 2x on an XPS fixed page; Windows' XPS reader opens it). Not
implemented: surfaces over an OpenGL framebuffer or texture, vector XPS,
multi-frame `Image.SaveAdd`. Every call is an interpreted call, so draw with a
few large primitives rather than per-pixel loops in C#. The full list is in RustCLR's
`docs/limitations.md`.
