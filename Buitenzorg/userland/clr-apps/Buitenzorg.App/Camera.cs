// Buitenzorg.Media.Camera -- USB Video Class (UVC) webcam capture over CAMERA_OP.
//
// Works seamlessly with both uncompressed (YUY2/NV12 -> kernel RGB32) and
// MJPEG (standard JPEG decoded by clrhost ImageDecodeScaled) webcams: callers
// always receive 0x00RRGGBB pixels ready for Blit, plus the raw JPEG bytes when
// the webcam streamed MJPEG natively. Off the device (dotnet on a PC) a live
// animated Kebun test pattern answers so Kamera and self-tests run anywhere.

using System.Runtime.InteropServices;
using Buitenzorg.App;

namespace Buitenzorg.Media;

internal static class CameraNative
{
    [DllImport("buitenzorg")] internal static extern long CameraInfo();
    [DllImport("buitenzorg")] internal static extern string CameraName(int index);
    [DllImport("buitenzorg")] internal static extern int CameraOp(int op, int index, int mode, byte[]? buffer);
}

/// <summary>One attached USB UVC webcam.</summary>
public sealed class CameraDevice
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public string UsbId { get; init; } = "";
    public string Summary { get; init; } = "";
    public override string ToString() => Name.Length > 0 ? Name : ("Kamera #" + Index);
}

/// <summary>Live status word from <c>CAMERA_OP(INFO)</c>.</summary>
public readonly record struct CameraStatus(int Count, bool Active, int Format, int Width, int Height, int Seq);

/// <summary>Single-owner USB webcam capture session.</summary>
public sealed class Camera : IDisposable
{
    public const int FmtRgb32 = 1;
    public const int FmtJpeg = 2;

    static bool _sim;
    bool _streaming;
    int _index;
    uint _simSeq;
    byte[]? _rawBuf;
    int[]? _pixBuf;

    public bool IsStreaming => _streaming;
    public int DeviceIndex => _index;
    public string Error { get; private set; } = "";
    public static bool IsSimulated { get { _ = GetStatus(); return _sim; } }

    static bool Fallback(Exception e)
    {
        if (e is DllNotFoundException || e is EntryPointNotFoundException) { _sim = true; return true; }
        return false;
    }

    /// <summary>Query attached webcam count and active stream geometry.</summary>
    public static CameraStatus GetStatus()
    {
        if (_sim) return new CameraStatus(1, false, FmtRgb32, 320, 240, 0);
        try
        {
            ulong w = (ulong)CameraNative.CameraInfo();
            return new CameraStatus(
                (int)(w & 0xFF),
                ((w >> 8) & 1) != 0,
                (int)((w >> 9) & 0x7),
                (int)((w >> 16) & 0xFFFF),
                (int)((w >> 32) & 0xFFFF),
                (int)((w >> 48) & 0xFFFF));
        }
        catch (Exception e) when (Fallback(e))
        {
            return new CameraStatus(1, false, FmtRgb32, 320, 240, 0);
        }
    }

    /// <summary>List all currently attached USB UVC webcams.</summary>
    public static List<CameraDevice> List()
    {
        var st = GetStatus();
        var list = new List<CameraDevice>();
        if (_sim)
        {
            list.Add(new CameraDevice { Index = 0, Name = "Webcam USB UVC (simulasi)", UsbId = "046D:0825", Summary = "YUY2 320x240 @ 30 fps (simulasi)" });
            return list;
        }
        for (int i = 0; i < st.Count; i++)
        {
            string line = "";
            try { line = CameraNative.CameraName(i) ?? ""; }
            catch (Exception e) when (Fallback(e)) { return List(); }
            var f = line.Split('\t');
            list.Add(new CameraDevice
            {
                Index = i,
                Name = f.Length > 0 && f[0].Length > 0 ? f[0] : ("Kamera USB #" + i),
                UsbId = f.Length > 1 ? f[1] : "",
                Summary = f.Length > 2 ? f[2] : "UVC",
            });
        }
        return list;
    }

    /// <summary>Start streaming from USB camera <paramref name="index"/> (turns hardware LED on).</summary>
    public bool Start(int index = 0, int mode = -1)
    {
        Error = "";
        if (_sim) { _index = index; _streaming = true; return true; }
        try
        {
            int r = CameraNative.CameraOp(1, index, mode, null);
            if (r == 0) { _index = index; _streaming = true; return true; }
            Error = r == -3
                ? "Izin 'camera' belum diberikan ke aplikasi ini."
                : r == -1
                    ? "Tidak ada webcam USB yang terhubung."
                    : "Gagal membuka webcam (sedang dipakai aplikasi lain atau tidak mendukung mode UVC).";
            return false;
        }
        catch (Exception e) when (Fallback(e))
        {
            _index = index; _streaming = true; return true;
        }
    }

    /// <summary>Stop streaming and release hardware ownership (turns hardware LED off).</summary>
    public void Stop()
    {
        if (!_streaming) return;
        _streaming = false;
        if (_sim) return;
        try { CameraNative.CameraOp(2, _index, -1, null); } catch (Exception) { }
    }

    /// <summary>Read the latest frame into <paramref name="pixels"/> (<c>0x00RRGGBB</c>, row-major).
    /// Returns true when a frame is available (even if same sequence as last call; inspect <paramref name="seq"/>).</summary>
    public bool ReadFrame(out int width, out int height, out int[] pixels, out byte[]? rawJpeg, out uint seq)
    {
        width = height = 0;
        pixels = Array.Empty<int>();
        rawJpeg = null;
        seq = 0;
        if (!_streaming) return false;

        if (_sim)
        {
            width = 320; height = 240;
            seq = ++_simSeq;
            if (_pixBuf == null || _pixBuf.Length != width * height) _pixBuf = new int[width * height];
            RenderSimulated(_pixBuf, width, height, (int)seq);
            pixels = _pixBuf;
            return true;
        }

        _rawBuf ??= new byte[1024 * 1024 + 16];
        int n;
        try { n = CameraNative.CameraOp(3, _index, -1, _rawBuf); }
        catch (Exception e) when (Fallback(e)) { return ReadFrame(out width, out height, out pixels, out rawJpeg, out seq); }
        if (n < 16) return false;
        if (_rawBuf[0] != (byte)'B' || _rawBuf[1] != (byte)'Z' || _rawBuf[2] != (byte)'C' || _rawBuf[3] != (byte)'M')
            return false;

        int fmt = _rawBuf[4] | (_rawBuf[5] << 8) | (_rawBuf[6] << 16) | (_rawBuf[7] << 24);
        width = _rawBuf[8] | (_rawBuf[9] << 8);
        height = _rawBuf[10] | (_rawBuf[11] << 8);
        seq = (uint)(_rawBuf[12] | (_rawBuf[13] << 8) | (_rawBuf[14] << 16) | (_rawBuf[15] << 24));
        if (width <= 0 || height <= 0 || width > 1920 || height > 1080) return false;

        int payloadLen = n - 16;
        if (_pixBuf == null || _pixBuf.Length != width * height) _pixBuf = new int[width * height];

        if (fmt == FmtRgb32)
        {
            if (payloadLen < width * height * 4) return false;
            int count = width * height;
            for (int i = 0; i < count; i++)
            {
                int o = 16 + i * 4;
                _pixBuf[i] = _rawBuf[o] | (_rawBuf[o + 1] << 8) | (_rawBuf[o + 2] << 16);
            }
            pixels = _pixBuf;
            return true;
        }
        if (fmt == FmtJpeg)
        {
            var jpg = new byte[payloadLen];
            Buffer.BlockCopy(_rawBuf, 16, jpg, 0, payloadLen);
            rawJpeg = jpg;
            int rc = ImageNative.ImageDecodeScaled(jpg, 0, _pixBuf, width, height, 0, 0, width, height, 0x101815, 0x101815);
            if (rc < 0) return false;
            pixels = _pixBuf;
            return true;
        }
        return false;
    }

    /// <summary>Encode <c>0x00RRGGBB</c> pixels into a standard 24-bit uncompressed BMP file.</summary>
    public static byte[] EncodeBmp24(int[] pixels, int w, int h)
    {
        int stride = (w * 3 + 3) & ~3;
        int imgSize = stride * h;
        int fileSize = 54 + imgSize;
        var o = new byte[fileSize];
        o[0] = (byte)'B'; o[1] = (byte)'M';
        W32(o, 2, fileSize);
        W32(o, 10, 54);
        W32(o, 14, 40);
        W32(o, 18, w);
        W32(o, 22, h);
        o[26] = 1; o[28] = 24;
        W32(o, 34, imgSize);
        for (int y = 0; y < h; y++)
        {
            int dstRow = 54 + (h - 1 - y) * stride;
            int srcRow = y * w;
            for (int x = 0; x < w; x++)
            {
                int px = pixels[srcRow + x];
                int d = dstRow + x * 3;
                o[d] = (byte)(px & 0xFF);
                o[d + 1] = (byte)((px >> 8) & 0xFF);
                o[d + 2] = (byte)((px >> 16) & 0xFF);
            }
        }
        return o;
    }

    static void W32(byte[] o, int at, int v)
    {
        o[at] = (byte)v; o[at + 1] = (byte)(v >> 8); o[at + 2] = (byte)(v >> 16); o[at + 3] = (byte)(v >> 24);
    }

    static void RenderSimulated(int[] dst, int w, int h, int tick)
    {
        // Kebun gradient sky + color test bars + animated floating lens focus dot
        int cx = w / 2 + (int)(Math.Sin(tick * 0.12) * 58);
        int cy = h / 2 + (int)(Math.Cos(tick * 0.09) * 32);
        int[] bars = { 0xE8EEF2, 0xE6C24C, 0x4EC3C7, 0x4EAB68, 0xC65A9E, 0xD94B4B, 0x3D6EC9 };
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            bool inBars = y >= h - 32;
            int skyR = 18 + y * 24 / h;
            int skyG = 46 + y * 58 / h;
            int skyB = 34 + y * 36 / h;
            int baseCol = (skyR << 16) | (skyG << 8) | skyB;
            for (int x = 0; x < w; x++)
            {
                int col = inBars ? bars[(x * bars.Length) / w] : baseCol;
                int dx = x - cx, dy = y - cy;
                int d2 = dx * dx + dy * dy;
                if (d2 < 36 * 36 && d2 > 31 * 31) col = 0x7CC4A4;
                else if (d2 < 8 * 8) col = 0xF5D90A;
                dst[row + x] = col;
            }
        }
    }

    public void Dispose() => Stop();
}
