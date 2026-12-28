namespace BoyEmu.Core;

public sealed record RomEntry(string FileName, string TitleId, string TitleEn, string DescId, string DescEn, byte[] Data);

public static class BuiltInRoms
{
    private static IReadOnlyList<RomEntry>? _all;
    public static IReadOnlyList<RomEntry> All => _all ??= new[]
    {
        BuildNusantaraDemo(),
        BuildBrickBoy(),
        BuildCpuTest(),
    };

    // Tiny Sharp SM83 Assembler emitting real machine code directly into a 32 KiB cartridge buffer
    private sealed class Sm83Asm
    {
        public readonly byte[] Rom = new byte[0x8000];
        public int Pos;

        public Sm83Asm(int start = 0x0150) { Pos = start; }

        public void Header(string title)
        {
            // Entry point 0x0100: NOP; JP 0x0150
            Rom[0x0100] = 0x00;
            Rom[0x0101] = 0xC3;
            Rom[0x0102] = 0x50;
            Rom[0x0103] = 0x01;
            // ASCII title at 0x0134..0x0143
            for (int i = 0; i < Math.Min(15, title.Length); i++)
                Rom[0x0134 + i] = (byte)title[i];
            // Header checksum at 0x014D
            int x = 0;
            for (int a = 0x0134; a <= 0x014C; a++) x = (x - Rom[a] - 1) & 0xFF;
            Rom[0x014D] = (byte)x;
        }

        public void Emit(params byte[] bs) { foreach (var b in bs) Rom[Pos++] = b; }
        public void Emit16(ushort v) { Rom[Pos++] = (byte)(v & 0xFF); Rom[Pos++] = (byte)(v >> 8); }
        public void Nop() => Emit(0x00);
        public void Halt() => Emit(0x76);
        public void Ret() => Emit(0xC9);
        public void LdA(byte v) => Emit(0x3E, v);
        public void LdB(byte v) => Emit(0x06, v);
        public void LdC(byte v) => Emit(0x0E, v);
        public void LdBC(ushort v) { Emit(0x01); Emit16(v); }
        public void LdDE(ushort v) { Emit(0x11); Emit16(v); }
        public void LdHL(ushort v) { Emit(0x21); Emit16(v); }
        public void LdSP(ushort v) { Emit(0x31); Emit16(v); }
        public void LdhTo(byte a8) => Emit(0xE0, a8);
        public void LdhFrom(byte a8) => Emit(0xF0, a8);
        public void LdAddrA(ushort a16) { Emit(0xEA); Emit16(a16); }
        public void LdAAddr(ushort a16) { Emit(0xFA); Emit16(a16); }
        public void AddA(byte v) => Emit(0xC6, v);
        public void SubA(byte v) => Emit(0xD6, v);
        public void AndA(byte v) => Emit(0xE6, v);
        public void XorA(byte v) => Emit(0xEE, v);
        public void OrA(byte v) => Emit(0xF6, v);
        public void CpA(byte v) => Emit(0xFE, v);
        public void IncA() => Emit(0x3C);
        public void DecA() => Emit(0x3D);
        public void PushAF() => Emit(0xF5);
        public void PopAF() => Emit(0xF1);
        public void Call(ushort a16) { Emit(0xCD); Emit16(a16); }
        public void Jp(ushort a16) { Emit(0xC3); Emit16(a16); }
        public void JpNz(ushort a16) { Emit(0xC2); Emit16(a16); }
        public void JpZ(ushort a16) { Emit(0xCA); Emit16(a16); }
        public void Jr(sbyte rel) => Emit(0x18, (byte)rel);
        public void JrNz(sbyte rel) => Emit(0x20, (byte)rel);
        public void JrZ(sbyte rel) => Emit(0x28, (byte)rel);
        public void JrC(sbyte rel) => Emit(0x38, (byte)rel);
        public void JrNc(sbyte rel) => Emit(0x30, (byte)rel);
        public void SwapA() => Emit(0xCB, 0x37);

        /// <summary>Emits a CopyMem subroutine at targetAddr: copies BC bytes from DE to HL.</summary>
        public void EmitCopySub(ushort targetAddr)
        {
            int save = Pos;
            Pos = targetAddr;
            // loop:
            int loop = Pos;
            Emit(0x1A); // LD A, (DE)
            Emit(0x22); // LD (HL+), A
            Emit(0x13); // INC DE
            Emit(0x0B); // DEC BC
            Emit(0x78); // LD A, B
            Emit(0xB1); // OR C
            int rel = loop - (Pos + 2);
            JrNz((sbyte)rel);
            Ret();
            Pos = save;
        }
    }

    // 2bpp Tile encoder: 8 strings of 8 chars ('0'=lightest .. '3'=darkest) -> 16 bytes
    private static void PutTile(byte[] rom, int tileId, string[] rows, int baseAddr = 0x1000)
    {
        int addr = baseAddr + tileId * 16;
        for (int r = 0; r < 8; r++)
        {
            string line = r < rows.Length ? rows[r] : "00000000";
            byte lo = 0, hi = 0;
            for (int c = 0; c < 8; c++)
            {
                int v = c < line.Length ? (line[c] - '0') : 0;
                if ((v & 1) != 0) lo |= (byte)(0x80 >> c);
                if ((v & 2) != 0) hi |= (byte)(0x80 >> c);
            }
            rom[addr + r * 2] = lo;
            rom[addr + r * 2 + 1] = hi;
        }
    }

    // Crisp 5x7 font encoded in 2bpp tiles 1..44
    private static readonly Dictionary<char, string[]> GlyphRows = new()
    {
        [' '] = new[] { "00000000","00000000","00000000","00000000","00000000","00000000","00000000","00000000" },
        ['A'] = new[] { "00333000","03303300","03303300","03333300","03303300","03303300","03303300","00000000" },
        ['B'] = new[] { "03333000","03303300","03303300","03333000","03303300","03303300","03333000","00000000" },
        ['C'] = new[] { "00333300","03300000","03300000","03300000","03300000","03300000","00333300","00000000" },
        ['D'] = new[] { "03333000","03303300","03303300","03303300","03303300","03303300","03333000","00000000" },
        ['E'] = new[] { "03333300","03300000","03300000","03333000","03300000","03300000","03333300","00000000" },
        ['F'] = new[] { "03333300","03300000","03300000","03333000","03300000","03300000","03300000","00000000" },
        ['G'] = new[] { "00333300","03300000","03300000","03303300","03303300","03303300","00333300","00000000" },
        ['H'] = new[] { "03303300","03303300","03303300","03333300","03303300","03303300","03303300","00000000" },
        ['I'] = new[] { "00333000","00030000","00030000","00030000","00030000","00030000","00333000","00000000" },
        ['J'] = new[] { "00033300","00003300","00003300","00003300","03303300","03303300","00333000","00000000" },
        ['K'] = new[] { "03303300","03303300","03333000","03330000","03303300","03303300","03303300","00000000" },
        ['L'] = new[] { "03300000","03300000","03300000","03300000","03300000","03300000","03333300","00000000" },
        ['M'] = new[] { "03303300","03333300","03333300","03303300","03303300","03303300","03303300","00000000" },
        ['N'] = new[] { "03303300","03333300","03333300","03303300","03303300","03303300","03303300","00000000" },
        ['O'] = new[] { "00333000","03303300","03303300","03303300","03303300","03303300","00333000","00000000" },
        ['P'] = new[] { "03333000","03303300","03303300","03333000","03300000","03300000","03300000","00000000" },
        ['Q'] = new[] { "00333000","03303300","03303300","03303300","03303300","03333300","00333300","00000000" },
        ['R'] = new[] { "03333000","03303300","03303300","03333000","03303300","03303300","03303300","00000000" },
        ['S'] = new[] { "00333300","03300000","03300000","00333000","00003300","00003300","03333000","00000000" },
        ['T'] = new[] { "03333300","00030000","00030000","00030000","00030000","00030000","00030000","00000000" },
        ['U'] = new[] { "03303300","03303300","03303300","03303300","03303300","03303300","00333000","00000000" },
        ['V'] = new[] { "03303300","03303300","03303300","03303300","03303300","00333000","00030000","00000000" },
        ['W'] = new[] { "03303300","03303300","03303300","03303300","03333300","03333300","03303300","00000000" },
        ['X'] = new[] { "03303300","03303300","00333000","00030000","00333000","03303300","03303300","00000000" },
        ['Y'] = new[] { "03303300","03303300","03303300","00333000","00030000","00030000","00030000","00000000" },
        ['Z'] = new[] { "03333300","00003300","00033000","00330000","03300000","03300000","03333300","00000000" },
        ['0'] = new[] { "00333000","03303300","03303300","03303300","03303300","03303300","00333000","00000000" },
        ['1'] = new[] { "00033000","00333000","00033000","00033000","00033000","00033000","00333300","00000000" },
        ['2'] = new[] { "00333000","03303300","00003300","00033000","00330000","03300000","03333300","00000000" },
        ['3'] = new[] { "03333000","00003300","00003300","00333000","00003300","00003300","03333000","00000000" },
        ['4'] = new[] { "03303300","03303300","03303300","03333300","00003300","00003300","00003300","00000000" },
        ['5'] = new[] { "03333300","03300000","03333000","00003300","00003300","03303300","00333000","00000000" },
        ['6'] = new[] { "00333000","03300000","03333000","03303300","03303300","03303300","00333000","00000000" },
        ['7'] = new[] { "03333300","00003300","00033000","00033000","00330000","00330000","00330000","00000000" },
        ['8'] = new[] { "00333000","03303300","03303300","00333000","03303300","03303300","00333000","00000000" },
        ['9'] = new[] { "00333000","03303300","03303300","00333300","00003300","00003300","00333000","00000000" },
        [':'] = new[] { "00000000","00033000","00033000","00000000","00033000","00033000","00000000","00000000" },
        ['!'] = new[] { "00033000","00033000","00033000","00033000","00033000","00000000","00033000","00000000" },
        ['%'] = new[] { "03300300","03303000","00030000","00300000","03003300","00003300","00000000","00000000" },
        ['$'] = new[] { "00030000","00333300","03300000","00333000","00003300","03333000","00030000","00000000" },
        ['='] = new[] { "00000000","00000000","03333300","00000000","03333300","00000000","00000000","00000000" },
        ['/'] = new[] { "00000300","00003300","00033000","00330000","03300000","03000000","00000000","00000000" },
        ['-'] = new[] { "00000000","00000000","00000000","03333300","00000000","00000000","00000000","00000000" },
    };

    private static Dictionary<char, byte> InstallCommonTiles(byte[] rom)
    {
        var charMap = new Dictionary<char, byte>();
        byte idx = 0;
        PutTile(rom, idx, GlyphRows[' ']);
        charMap[' '] = idx++;
        foreach (var kv in GlyphRows)
        {
            if (kv.Key == ' ') continue;
            PutTile(rom, idx, kv.Value);
            charMap[kv.Key] = idx++;
        }
        // Decorative & Sprite tiles (starting at 48)
        PutTile(rom, 48, new[] { "00011000","00122100","01222310","12223331","22233332","22333333","33333333","33333333" }); // Mountain Peak
        PutTile(rom, 49, new[] { "22222222","21122211","10011100","22222222","22112222","11001122","22222222","33222233" }); // Ocean Waves
        PutTile(rom, 50, new[] { "00033000","00322300","00333300","03222230","03333330","32222223","33333333","33333333" }); // Candi Temple
        PutTile(rom, 51, new[] { "00000000","00111000","01000110","10000001","11111111","00000000","00000000","00000000" }); // Cloud
        PutTile(rom, 52, new[] { "11111111","12222223","12111123","12111123","12222223","13333333","33333333","00000000" }); // Brick
        PutTile(rom, 53, new[] { "32222223","32111123","32122123","32122123","32111123","32222223","33333333","33333333" }); // Wall Block
        PutTile(rom, 54, new[] { "00033000","03033030","33333333","03322330","00322300","00033000","00300300","00000000" }); // Garuda Bird Sprite
        PutTile(rom, 55, new[] { "00030000","00030000","03323300","00030000","00030000","00000000","00000000","00000000" }); // Star Sprite
        PutTile(rom, 56, new[] { "00000000","00000000","11111111","22222222","33333333","33333333","00000000","00000000" }); // Paddle Sprite
        PutTile(rom, 57, new[] { "00333300","03211230","32111223","32122223","32222323","03223330","00333300","00000000" }); // Ball Sprite
        PutTile(rom, 58, new[] { "11111111","11111111","00000000","00000000","00000000","00000000","00000000","00000000" }); // Divider line
        return charMap;
    }

    private static void WriteBgText(byte[] rom, Dictionary<char, byte> cmap, int tx, int ty, string text, int mapBase = 0x1800)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = char.ToUpperInvariant(text[i]);
            byte t = cmap.TryGetValue(c, out var id) ? id : (byte)0;
            rom[mapBase + ty * 32 + ((tx + i) & 31)] = t;
        }
    }

    private static RomEntry BuildNusantaraDemo()
    {
        var a = new Sm83Asm(0x0150);
        a.Header("NUSANTARA DEMO");
        var cmap = InstallCommonTiles(a.Rom);

        // Paint 32x32 scrolling archipelago scene in ROM 0x1800
        WriteBgText(a.Rom, cmap, 3, 2, "BUITENZORG OS");
        WriteBgText(a.Rom, cmap, 2, 4, "BOYEMU SM83 DMG");
        for (int x = 0; x < 32; x++) a.Rom[0x1800 + 6 * 32 + x] = 58;
        // Clouds
        int[] cloudX = { 2, 9, 16, 24, 29 };
        foreach (int cx in cloudX) a.Rom[0x1800 + 8 * 32 + cx] = 51;
        // Mountains + Candi horizon
        for (int x = 0; x < 32; x++)
        {
            if (x % 5 == 1 || x % 5 == 2) a.Rom[0x1800 + 11 * 32 + x] = 48;
            if (x % 7 == 4) a.Rom[0x1800 + 11 * 32 + x] = 50;
            a.Rom[0x1800 + 12 * 32 + x] = 48;
            a.Rom[0x1800 + 13 * 32 + x] = 49;
            a.Rom[0x1800 + 14 * 32 + x] = 49;
        }
        WriteBgText(a.Rom, cmap, 1, 16, "D-PAD: SCROLL SEA");

        // Subroutine CopyMem at 0x0260
        a.EmitCopySub(0x0260);

        // Program at 0x0150:
        a.LdSP(0xFFFE);
        // Copy 1024 bytes of 2bpp tiles (0x1000 -> 0x8000)
        a.LdDE(0x1000); a.LdHL(0x8000); a.LdBC(0x0400); a.Call(0x0260);
        // Copy 1024 bytes of BG map (0x1800 -> 0x9800)
        a.LdDE(0x1800); a.LdHL(0x9800); a.LdBC(0x0400); a.Call(0x0260);

        // Enable LCD + BG + OBJ
        a.LdA(0x93); a.LdhTo(0x40);
        a.LdA(0xE4); a.LdhTo(0x47); a.LdhTo(0x48);

        // Place 4 OAM sprites (2 soaring Garuda + 2 stars)
        // Sprite 0: Y=80, X=40, Tile=54
        a.LdA(80); a.LdAddrA(0xFE00); a.LdA(40); a.LdAddrA(0xFE01); a.LdA(54); a.LdAddrA(0xFE02); a.LdA(0); a.LdAddrA(0xFE03);
        // Sprite 1: Y=72, X=110, Tile=54
        a.LdA(72); a.LdAddrA(0xFE04); a.LdA(110); a.LdAddrA(0xFE05); a.LdA(54); a.LdAddrA(0xFE06); a.LdA(0); a.LdAddrA(0xFE07);
        // Sprite 2: Y=56, X=74, Tile=55
        a.LdA(56); a.LdAddrA(0xFE08); a.LdA(74); a.LdAddrA(0xFE09); a.LdA(55); a.LdAddrA(0xFE0A); a.LdA(0); a.LdAddrA(0xFE0B);
        // Sprite 3: Y=64, X=140, Tile=55
        a.LdA(64); a.LdAddrA(0xFE0C); a.LdA(140); a.LdAddrA(0xFE0D); a.LdA(55); a.LdAddrA(0xFE0E); a.LdA(0); a.LdAddrA(0xFE0F);

        // Main VBlank animation loop:
        ushort mainLoop = (ushort)a.Pos;
        a.Halt();
        // Increment SCX ($FF43) by 1 each frame
        a.LdhFrom(0x43);
        a.IncA();
        a.LdhTo(0x43);
        // Move Sprite 0 X right (+1)
        a.LdAAddr(0xFE01); a.IncA(); a.LdAddrA(0xFE01);
        // Move Sprite 1 X left (-1)
        a.LdAAddr(0xFE05); a.DecA(); a.LdAddrA(0xFE05);
        // Check Joypad D-Pad ($FF00): select D-pad (0x20)
        a.LdA(0x20); a.LdhTo(0x00); a.LdhFrom(0x00);
        a.AndA(0x01); // Right pressed (active low = 0)
        a.JpNz(mainLoop);
        // Extra boost scroll when Right held
        a.LdhFrom(0x43); a.AddA(2); a.LdhTo(0x43);
        a.Jp(mainLoop);

        return new RomEntry("NUSANTARA_DEMO.GB", "Demo Nusantara", "Nusantara Demo",
            "Demo grafis 2bpp kepulauan Nusantara + animasi sprite Garuda OAM.",
            "2bpp Nusantara archipelago graphics demo with animated Garuda OAM sprites.",
            a.Rom);
    }

    private static RomEntry BuildBrickBoy()
    {
        var a = new Sm83Asm(0x0150);
        a.Header("BRICK BOY");
        var cmap = InstallCommonTiles(a.Rom);

        // Draw Brick Boy arena on BG map (20x18 visible tiles)
        WriteBgText(a.Rom, cmap, 1, 1, "BRICK BOY  LVL:01");
        for (int x = 0; x < 20; x++) a.Rom[0x1800 + 2 * 32 + x] = 53;
        for (int y = 3; y < 18; y++)
        {
            a.Rom[0x1800 + y * 32 + 0] = 53;
            a.Rom[0x1800 + y * 32 + 19] = 53;
        }
        // 4 vibrant rows of bricks
        for (int y = 4; y <= 7; y++)
            for (int x = 2; x <= 17; x++)
                if (!((x == 9 || x == 10) && y == 6))
                    a.Rom[0x1800 + y * 32 + x] = 52;

        a.EmitCopySub(0x0280);

        a.LdSP(0xFFFE);
        a.LdDE(0x1000); a.LdHL(0x8000); a.LdBC(0x0400); a.Call(0x0280);
        a.LdDE(0x1800); a.LdHL(0x9800); a.LdBC(0x0400); a.Call(0x0280);
        a.LdA(0x93); a.LdhTo(0x40);
        a.LdA(0xE4); a.LdhTo(0x47); a.LdhTo(0x48);

        // WRAM game state: C000=PaddleX, C001=BallX, C002=BallY, C003=VX(+1/-1), C004=VY(+1/-1)
        a.LdA(76);  a.LdAddrA(0xC000);
        a.LdA(84);  a.LdAddrA(0xC001);
        a.LdA(104); a.LdAddrA(0xC002);
        a.LdA(1);   a.LdAddrA(0xC003);
        a.LdA(0xFF);a.LdAddrA(0xC004); // -1

        // Fixed OAM Y & Tiles for 3-segment paddle (Y=144 -> screen y=128) + Ball
        a.LdA(144); a.LdAddrA(0xFE00); a.LdA(56); a.LdAddrA(0xFE02);
        a.LdA(144); a.LdAddrA(0xFE04); a.LdA(56); a.LdAddrA(0xFE06);
        a.LdA(144); a.LdAddrA(0xFE08); a.LdA(56); a.LdAddrA(0xFE0A);
        a.LdA(57);  a.LdAddrA(0xFE0E);

        ushort loop = (ushort)a.Pos;
        a.Halt();

        // Update Ball X = BallX + VX
        a.LdAAddr(0xC003); a.Emit(0x47); // LD B, A
        a.LdAAddr(0xC001); a.Emit(0x80); // ADD A, B
        a.LdAddrA(0xC001);
        // Bounce X at left=18 or right=148
        a.CpA(18); a.JrNc(5); a.LdA(1); a.LdAddrA(0xC003);
        a.LdAAddr(0xC001); a.CpA(148); a.JrC(5); a.LdA(0xFF); a.LdAddrA(0xC003);

        // Update Ball Y = BallY + VY
        a.LdAAddr(0xC004); a.Emit(0x47);
        a.LdAAddr(0xC002); a.Emit(0x80);
        a.LdAddrA(0xC002);
        // Bounce Y at top=76 or paddle=136
        a.CpA(76); a.JrNc(5); a.LdA(1); a.LdAddrA(0xC004);
        a.LdAAddr(0xC002); a.CpA(136); a.JrC(5); a.LdA(0xFF); a.LdAddrA(0xC004);

        // Auto-track paddle gently toward BallX (unless user holds Left/Right)
        a.LdA(0x20); a.LdhTo(0x00); a.LdhFrom(0x00); a.Emit(0x4F); // LD C, A
        a.LdAAddr(0xC000);
        // If Left held (bit 1 == 0) move left
        a.Emit(0xCB); a.Emit(0x49); // BIT 1, C
        a.JrNz(3); a.SubA(2); a.Jr(10);
        // If Right held (bit 0 == 0) move right
        a.Emit(0xCB); a.Emit(0x41); // BIT 0, C
        a.JrNz(3); a.AddA(2); a.Jr(3);
        // Else nudge toward ball
        a.LdAAddr(0xC001); a.SubA(8);
        a.LdAddrA(0xC000);

        // Sync Paddle 3 OAM sprites X
        a.LdAddrA(0xFE01); a.AddA(8); a.LdAddrA(0xFE05); a.AddA(8); a.LdAddrA(0xFE09);
        // Sync Ball OAM sprite Y & X
        a.LdAAddr(0xC002); a.LdAddrA(0xFE0C);
        a.LdAAddr(0xC001); a.LdAddrA(0xFE0D);
        a.Jp(loop);

        return new RomEntry("BRICK_BOY.GB", "Brick Boy Arcade", "Brick Boy Arcade",
            "Permainan pantul bata klasik berjalan penuh dengan kode mesin Sharp SM83.",
            "Classic brick-breaker game running natively in Sharp SM83 machine code.",
            a.Rom);
    }

    private static RomEntry BuildCpuTest()
    {
        var a = new Sm83Asm(0x0150);
        a.Header("SM83 CPU TEST");
        var cmap = InstallCommonTiles(a.Rom);

        // Pre-bake pass banner in ROM 0x1C00 and header in ROM 0x1800
        WriteBgText(a.Rom, cmap, 2, 2, "SHARP SM83 TEST");
        for (int x = 1; x < 19; x++) a.Rom[0x1800 + 3 * 32 + x] = 58;
        WriteBgText(a.Rom, cmap, 2, 5, "ALU 8-BIT  : RUN");
        WriteBgText(a.Rom, cmap, 2, 7, "STACK/CALL : RUN");
        WriteBgText(a.Rom, cmap, 2, 9, "PREFIX CB  : RUN");

        // Pass map at 0x1C00
        Array.Copy(a.Rom, 0x1800, a.Rom, 0x1C00, 0x0400);
        WriteBgText(a.Rom, cmap, 2, 5, "ALU 8-BIT  : OK!", 0x1C00);
        WriteBgText(a.Rom, cmap, 2, 7, "STACK/CALL : OK!", 0x1C00);
        WriteBgText(a.Rom, cmap, 2, 9, "PREFIX CB  : OK!", 0x1C00);
        WriteBgText(a.Rom, cmap, 2, 12, "HRAM $FF80 = $A5", 0x1C00);
        WriteBgText(a.Rom, cmap, 2, 14, "SM83 PASS 100%!", 0x1C00);

        a.EmitCopySub(0x0260);

        // Helper subroutine at 0x0290: ADD A, 5; RET
        int savePos = a.Pos;
        a.Pos = 0x0290;
        a.AddA(0x05);
        a.Ret();
        a.Pos = savePos;

        // Fail trap at 0x02A0
        savePos = a.Pos;
        a.Pos = 0x02A0;
        a.LdA(0xEE); a.LdhTo(0x80);
        a.Halt(); a.Jp(0x02A0);
        a.Pos = savePos;

        // Main Test Suite at 0x0150
        a.LdSP(0xFFFE);
        a.LdDE(0x1000); a.LdHL(0x8000); a.LdBC(0x0400); a.Call(0x0260);
        a.LdDE(0x1800); a.LdHL(0x9800); a.LdBC(0x0400); a.Call(0x0260);
        a.LdA(0x91); a.LdhTo(0x40);
        a.LdA(0xE4); a.LdhTo(0x47);

        // ALU tests: 0x19 + 0x27 = 0x40; - 0x10 = 0x30; ^ 0xFF = 0xCF; & 0x0F = 0x0F; | 0xA0 = 0xAF
        a.LdA(0x19); a.AddA(0x27); a.CpA(0x40); a.JpNz(0x02A0);
        a.SubA(0x10); a.CpA(0x30); a.JpNz(0x02A0);
        a.XorA(0xFF); a.CpA(0xCF); a.JpNz(0x02A0);
        a.AndA(0x0F); a.CpA(0x0F); a.JpNz(0x02A0);
        a.OrA(0xA0);  a.CpA(0xAF); a.JpNz(0x02A0);

        // Stack + CALL/RET test: PUSH AF; LD A, 0; POP AF; CALL +5 -> 0xB4
        a.PushAF(); a.LdA(0x00); a.PopAF(); a.CpA(0xAF); a.JpNz(0x02A0);
        a.Call(0x0290); a.CpA(0xB4); a.JpNz(0x02A0);

        // CB Prefix SWAP A: 0xB4 -> 0x4B
        a.SwapA(); a.CpA(0x4B); a.JpNz(0x02A0);

        // ALL PASSED! Write signature 0xA5 to HRAM 0xFF80 and copy Pass Screen to VRAM
        a.LdA(0xA5); a.LdhTo(0x80);
        a.LdDE(0x1C00); a.LdHL(0x9800); a.LdBC(0x0400); a.Call(0x0260);
        ushort done = (ushort)a.Pos;
        a.Halt();
        a.Jp(done);

        return new RomEntry("CPU_TEST.GB", "Uji CPU SM83", "SM83 CPU Test",
            "ROM diagnostik ALU, Stack, CALL/RET, dan opcode CB pada prosesor SM83.",
            "Diagnostic ROM testing ALU, Stack, CALL/RET, and CB opcodes on the SM83 CPU.",
            a.Rom);
    }
}
