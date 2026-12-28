using System.Text;

namespace BoyEmu.Core;

[Flags]
public enum GbButton : byte
{
    None   = 0,
    Right  = 1 << 0,
    Left   = 1 << 1,
    Up     = 1 << 2,
    Down   = 1 << 3,
    A      = 1 << 4,
    B      = 1 << 5,
    Select = 1 << 6,
    Start  = 1 << 7,
}

public sealed class Sm83Cpu
{
    public const int LcdW = 160;
    public const int LcdH = 144;

    // 8-bit registers
    public byte A, F, B, C, D, E, H, L;
    public ushort SP, PC;
    public bool IME, Halted;
    public long TotalCycles { get; private set; }
    public long Instructions { get; private set; }
    public int FrameCount { get; private set; }
    public GbButton Pressed { get; set; }

    // 64 KiB unified DMG address space
    public byte[] Mem { get; } = new byte[65536];
    public byte[] Lcd { get; } = new byte[LcdW * LcdH];
    public string RomTitle { get; private set; } = "NONE";

    public ushort AF { get => (ushort)((A << 8) | (F & 0xF0)); set { A = (byte)(value >> 8); F = (byte)(value & 0xF0); } }
    public ushort BC { get => (ushort)((B << 8) | C); set { B = (byte)(value >> 8); C = (byte)(value & 0xFF); } }
    public ushort DE { get => (ushort)((D << 8) | E); set { D = (byte)(value >> 8); E = (byte)(value & 0xFF); } }
    public ushort HL { get => (ushort)((H << 8) | L); set { H = (byte)(value >> 8); L = (byte)(value & 0xFF); } }

    public bool FlagZ { get => (F & 0x80) != 0; set => F = value ? (byte)(F | 0x80) : (byte)(F & ~0x80); }
    public bool FlagN { get => (F & 0x40) != 0; set => F = value ? (byte)(F | 0x40) : (byte)(F & ~0x40); }
    public bool FlagH { get => (F & 0x20) != 0; set => F = value ? (byte)(F | 0x20) : (byte)(F & ~0x20); }
    public bool FlagC { get => (F & 0x10) != 0; set => F = value ? (byte)(F | 0x10) : (byte)(F & ~0x10); }

    public void LoadRom(byte[] rom, string title)
    {
        Array.Clear(Mem, 0, Mem.Length);
        Array.Clear(Lcd, 0, Lcd.Length);
        Array.Copy(rom, 0, Mem, 0, Math.Min(rom.Length, 0x8000));
        RomTitle = title;
        Reset();
    }

    public void Reset()
    {
        // Standard DMG post-boot register state
        A = 0x01; F = 0xB0; B = 0x00; C = 0x13;
        D = 0x00; E = 0xD8; H = 0x01; L = 0x4D;
        SP = 0xFFFE; PC = 0x0100;
        IME = false; Halted = false;
        TotalCycles = 0; Instructions = 0; FrameCount = 0;

        // Clear RAM regions (keep ROM 0x0000..0x7FFF)
        Array.Clear(Mem, 0x8000, 0x8000);
        Mem[0xFF40] = 0x91; // LCDC: LCD On, BG+OBJ On, TileData 0x8000
        Mem[0xFF47] = 0xE4; // BGP: 3,2,1,0
        Mem[0xFF48] = 0xE4; // OBP0
        Mem[0xFF49] = 0xE4; // OBP1
        Mem[0xFF00] = 0xCF; // JOYP released
    }

    public byte Read8(ushort addr)
    {
        if (addr == 0xFF00)
        {
            byte sel = (byte)(Mem[0xFF00] & 0x30);
            byte low = 0x0F;
            if ((sel & 0x10) == 0) // D-pad selected (active low)
            {
                if (Pressed.HasFlag(GbButton.Right)) low &= 0xFE;
                if (Pressed.HasFlag(GbButton.Left))  low &= 0xFD;
                if (Pressed.HasFlag(GbButton.Up))    low &= 0xFB;
                if (Pressed.HasFlag(GbButton.Down))  low &= 0xF7;
            }
            if ((sel & 0x20) == 0) // Action buttons selected (active low)
            {
                if (Pressed.HasFlag(GbButton.A))      low &= 0xFE;
                if (Pressed.HasFlag(GbButton.B))      low &= 0xFD;
                if (Pressed.HasFlag(GbButton.Select)) low &= 0xFB;
                if (Pressed.HasFlag(GbButton.Start))  low &= 0xF7;
            }
            return (byte)(0xC0 | sel | low);
        }
        return Mem[addr];
    }

    public void Write8(ushort addr, byte val)
    {
        if (addr < 0x8000) return; // ROM is read-only
        if (addr == 0xFF46) // OAM DMA transfer
        {
            ushort src = (ushort)(val << 8);
            for (int i = 0; i < 160; i++) Mem[0xFE00 + i] = Mem[src + i];
            return;
        }
        if (addr == 0xFF00)
        {
            Mem[0xFF00] = (byte)((val & 0x30) | (Mem[0xFF00] & 0x0F));
            return;
        }
        Mem[addr] = val;
    }

    private byte Fetch8() => Read8(PC++);
    private ushort Fetch16() { byte lo = Fetch8(); byte hi = Fetch8(); return (ushort)(lo | (hi << 8)); }
    private void Push16(ushort v) { SP--; Write8(SP, (byte)(v >> 8)); SP--; Write8(SP, (byte)(v & 0xFF)); }
    private ushort Pop16() { byte lo = Read8(SP++); byte hi = Read8(SP++); return (ushort)(lo | (hi << 8)); }

    private byte GetReg(int idx) => idx switch
    {
        0 => B, 1 => C, 2 => D, 3 => E, 4 => H, 5 => L, 6 => Read8(HL), _ => A
    };

    private void SetReg(int idx, byte v)
    {
        switch (idx)
        {
            case 0: B = v; break;
            case 1: C = v; break;
            case 2: D = v; break;
            case 3: E = v; break;
            case 4: H = v; break;
            case 5: L = v; break;
            case 6: Write8(HL, v); break;
            default: A = v; break;
        }
    }

    private byte Inc8(byte v)
    {
        byte r = (byte)(v + 1);
        FlagZ = r == 0; FlagN = false; FlagH = (v & 0x0F) == 0x0F;
        return r;
    }

    private byte Dec8(byte v)
    {
        byte r = (byte)(v - 1);
        FlagZ = r == 0; FlagN = true; FlagH = (v & 0x0F) == 0;
        return r;
    }

    private void AluOp(int op, byte v)
    {
        switch (op)
        {
            case 0: // ADD
            {
                int res = A + v;
                FlagZ = (res & 0xFF) == 0; FlagN = false;
                FlagH = ((A & 0xF) + (v & 0xF)) > 0xF; FlagC = res > 0xFF;
                A = (byte)res;
                break;
            }
            case 1: // ADC
            {
                int c = FlagC ? 1 : 0;
                int res = A + v + c;
                FlagZ = (res & 0xFF) == 0; FlagN = false;
                FlagH = ((A & 0xF) + (v & 0xF) + c) > 0xF; FlagC = res > 0xFF;
                A = (byte)res;
                break;
            }
            case 2: // SUB
            {
                int res = A - v;
                FlagZ = (res & 0xFF) == 0; FlagN = true;
                FlagH = (A & 0xF) < (v & 0xF); FlagC = A < v;
                A = (byte)res;
                break;
            }
            case 3: // SBC
            {
                int c = FlagC ? 1 : 0;
                int res = A - v - c;
                FlagZ = (res & 0xFF) == 0; FlagN = true;
                FlagH = (A & 0xF) < ((v & 0xF) + c); FlagC = res < 0;
                A = (byte)res;
                break;
            }
            case 4: // AND
                A &= v; FlagZ = A == 0; FlagN = false; FlagH = true; FlagC = false;
                break;
            case 5: // XOR
                A ^= v; FlagZ = A == 0; FlagN = false; FlagH = false; FlagC = false;
                break;
            case 6: // OR
                A |= v; FlagZ = A == 0; FlagN = false; FlagH = false; FlagC = false;
                break;
            case 7: // CP
                FlagZ = A == v; FlagN = true;
                FlagH = (A & 0xF) < (v & 0xF); FlagC = A < v;
                break;
        }
    }

    private void AddHL(ushort v)
    {
        int res = HL + v;
        FlagN = false;
        FlagH = ((HL & 0x0FFF) + (v & 0x0FFF)) > 0x0FFF;
        FlagC = res > 0xFFFF;
        HL = (ushort)res;
    }

    public int Step()
    {
        if (Halted) { TotalCycles += 4; return 4; }
        byte op = Fetch8();
        Instructions++;
        int cyc = 4;

        // 8-bit register-to-register loads (0x40..0x7F, except 0x76 HALT)
        if (op == 0x76) { Halted = true; TotalCycles += 4; return 4; }
        if (op >= 0x40 && op <= 0x7F)
        {
            int dst = (op >> 3) & 7, src = op & 7;
            SetReg(dst, GetReg(src));
            cyc = (dst == 6 || src == 6) ? 8 : 4;
            TotalCycles += cyc;
            return cyc;
        }

        // 8-bit ALU register ops (0x80..0xBF)
        if (op >= 0x80 && op <= 0xBF)
        {
            int alu = (op >> 3) & 7, src = op & 7;
            AluOp(alu, GetReg(src));
            cyc = src == 6 ? 8 : 4;
            TotalCycles += cyc;
            return cyc;
        }

        switch (op)
        {
            case 0x00: cyc = 4; break; // NOP
            case 0x01: BC = Fetch16(); cyc = 12; break;
            case 0x02: Write8(BC, A); cyc = 8; break;
            case 0x03: BC++; cyc = 8; break;
            case 0x04: B = Inc8(B); break;
            case 0x05: B = Dec8(B); break;
            case 0x06: B = Fetch8(); cyc = 8; break;
            case 0x07: { bool c = (A & 0x80) != 0; A = (byte)((A << 1) | (c ? 1 : 0)); F = (byte)(c ? 0x10 : 0); break; }
            case 0x09: AddHL(BC); cyc = 8; break;
            case 0x0A: A = Read8(BC); cyc = 8; break;
            case 0x0B: BC--; cyc = 8; break;
            case 0x0C: C = Inc8(C); break;
            case 0x0D: C = Dec8(C); break;
            case 0x0E: C = Fetch8(); cyc = 8; break;
            case 0x0F: { bool c = (A & 1) != 0; A = (byte)((A >> 1) | (c ? 0x80 : 0)); F = (byte)(c ? 0x10 : 0); break; }

            case 0x11: DE = Fetch16(); cyc = 12; break;
            case 0x12: Write8(DE, A); cyc = 8; break;
            case 0x13: DE++; cyc = 8; break;
            case 0x14: D = Inc8(D); break;
            case 0x15: D = Dec8(D); break;
            case 0x16: D = Fetch8(); cyc = 8; break;
            case 0x18: { sbyte r = (sbyte)Fetch8(); PC = (ushort)(PC + r); cyc = 12; break; }
            case 0x19: AddHL(DE); cyc = 8; break;
            case 0x1A: A = Read8(DE); cyc = 8; break;
            case 0x1B: DE--; cyc = 8; break;
            case 0x1C: E = Inc8(E); break;
            case 0x1D: E = Dec8(E); break;
            case 0x1E: E = Fetch8(); cyc = 8; break;

            case 0x20: { sbyte r = (sbyte)Fetch8(); if (!FlagZ) { PC = (ushort)(PC + r); cyc = 12; } else cyc = 8; break; }
            case 0x21: HL = Fetch16(); cyc = 12; break;
            case 0x22: Write8(HL, A); HL++; cyc = 8; break;
            case 0x23: HL++; cyc = 8; break;
            case 0x24: H = Inc8(H); break;
            case 0x25: H = Dec8(H); break;
            case 0x26: H = Fetch8(); cyc = 8; break;
            case 0x28: { sbyte r = (sbyte)Fetch8(); if (FlagZ) { PC = (ushort)(PC + r); cyc = 12; } else cyc = 8; break; }
            case 0x29: AddHL(HL); cyc = 8; break;
            case 0x2A: A = Read8(HL); HL++; cyc = 8; break;
            case 0x2B: HL--; cyc = 8; break;
            case 0x2C: L = Inc8(L); break;
            case 0x2D: L = Dec8(L); break;
            case 0x2E: L = Fetch8(); cyc = 8; break;
            case 0x2F: A = (byte)~A; FlagN = true; FlagH = true; break;

            case 0x30: { sbyte r = (sbyte)Fetch8(); if (!FlagC) { PC = (ushort)(PC + r); cyc = 12; } else cyc = 8; break; }
            case 0x31: SP = Fetch16(); cyc = 12; break;
            case 0x32: Write8(HL, A); HL--; cyc = 8; break;
            case 0x33: SP++; cyc = 8; break;
            case 0x34: Write8(HL, Inc8(Read8(HL))); cyc = 12; break;
            case 0x35: Write8(HL, Dec8(Read8(HL))); cyc = 12; break;
            case 0x36: Write8(HL, Fetch8()); cyc = 12; break;
            case 0x37: FlagN = false; FlagH = false; FlagC = true; break;
            case 0x38: { sbyte r = (sbyte)Fetch8(); if (FlagC) { PC = (ushort)(PC + r); cyc = 12; } else cyc = 8; break; }
            case 0x39: AddHL(SP); cyc = 8; break;
            case 0x3A: A = Read8(HL); HL--; cyc = 8; break;
            case 0x3B: SP--; cyc = 8; break;
            case 0x3C: A = Inc8(A); break;
            case 0x3D: A = Dec8(A); break;
            case 0x3E: A = Fetch8(); cyc = 8; break;
            case 0x3F: FlagN = false; FlagH = false; FlagC = !FlagC; break;

            case 0xC0: if (!FlagZ) { PC = Pop16(); cyc = 20; } else cyc = 8; break;
            case 0xC1: BC = Pop16(); cyc = 12; break;
            case 0xC2: { ushort a = Fetch16(); if (!FlagZ) { PC = a; cyc = 16; } else cyc = 12; break; }
            case 0xC3: PC = Fetch16(); cyc = 16; break;
            case 0xC4: { ushort a = Fetch16(); if (!FlagZ) { Push16(PC); PC = a; cyc = 24; } else cyc = 12; break; }
            case 0xC5: Push16(BC); cyc = 16; break;
            case 0xC6: AluOp(0, Fetch8()); cyc = 8; break;
            case 0xC8: if (FlagZ) { PC = Pop16(); cyc = 20; } else cyc = 8; break;
            case 0xC9: PC = Pop16(); cyc = 16; break;
            case 0xCA: { ushort a = Fetch16(); if (FlagZ) { PC = a; cyc = 16; } else cyc = 12; break; }
            case 0xCB: cyc = ExecCb(Fetch8()); break;
            case 0xCC: { ushort a = Fetch16(); if (FlagZ) { Push16(PC); PC = a; cyc = 24; } else cyc = 12; break; }
            case 0xCD: { ushort a = Fetch16(); Push16(PC); PC = a; cyc = 24; break; }
            case 0xCE: AluOp(1, Fetch8()); cyc = 8; break;

            case 0xD0: if (!FlagC) { PC = Pop16(); cyc = 20; } else cyc = 8; break;
            case 0xD1: DE = Pop16(); cyc = 12; break;
            case 0xD2: { ushort a = Fetch16(); if (!FlagC) { PC = a; cyc = 16; } else cyc = 12; break; }
            case 0xD4: { ushort a = Fetch16(); if (!FlagC) { Push16(PC); PC = a; cyc = 24; } else cyc = 12; break; }
            case 0xD5: Push16(DE); cyc = 16; break;
            case 0xD6: AluOp(2, Fetch8()); cyc = 8; break;
            case 0xD8: if (FlagC) { PC = Pop16(); cyc = 20; } else cyc = 8; break;
            case 0xD9: PC = Pop16(); IME = true; cyc = 16; break;
            case 0xDA: { ushort a = Fetch16(); if (FlagC) { PC = a; cyc = 16; } else cyc = 12; break; }
            case 0xDC: { ushort a = Fetch16(); if (FlagC) { Push16(PC); PC = a; cyc = 24; } else cyc = 12; break; }
            case 0xDE: AluOp(3, Fetch8()); cyc = 8; break;

            case 0xE0: Write8((ushort)(0xFF00 + Fetch8()), A); cyc = 12; break;
            case 0xE1: HL = Pop16(); cyc = 12; break;
            case 0xE2: Write8((ushort)(0xFF00 + C), A); cyc = 8; break;
            case 0xE5: Push16(HL); cyc = 16; break;
            case 0xE6: AluOp(4, Fetch8()); cyc = 8; break;
            case 0xE9: PC = HL; cyc = 4; break;
            case 0xEA: Write8(Fetch16(), A); cyc = 16; break;
            case 0xEE: AluOp(5, Fetch8()); cyc = 8; break;

            case 0xF0: A = Read8((ushort)(0xFF00 + Fetch8())); cyc = 12; break;
            case 0xF1: AF = Pop16(); cyc = 12; break;
            case 0xF2: A = Read8((ushort)(0xFF00 + C)); cyc = 8; break;
            case 0xF3: IME = false; cyc = 4; break;
            case 0xF5: Push16(AF); cyc = 16; break;
            case 0xF6: AluOp(6, Fetch8()); cyc = 8; break;
            case 0xFA: A = Read8(Fetch16()); cyc = 16; break;
            case 0xFB: IME = true; cyc = 4; break;
            case 0xFE: AluOp(7, Fetch8()); cyc = 8; break;

            default: cyc = 4; break;
        }
        TotalCycles += cyc;
        return cyc;
    }

    private int ExecCb(byte op)
    {
        int reg = op & 7;
        byte v = GetReg(reg);
        int group = op >> 6;
        int bit = (op >> 3) & 7;
        if (group == 0)
        {
            byte r = v;
            switch (bit)
            {
                case 0: { bool c = (v & 0x80) != 0; r = (byte)((v << 1) | (c ? 1 : 0)); FlagC = c; break; }
                case 1: { bool c = (v & 1) != 0; r = (byte)((v >> 1) | (c ? 0x80 : 0)); FlagC = c; break; }
                case 2: { bool c = (v & 0x80) != 0; r = (byte)((v << 1) | (FlagC ? 1 : 0)); FlagC = c; break; }
                case 3: { bool c = (v & 1) != 0; r = (byte)((v >> 1) | (FlagC ? 0x80 : 0)); FlagC = c; break; }
                case 4: FlagC = (v & 0x80) != 0; r = (byte)(v << 1); break;
                case 5: FlagC = (v & 1) != 0; r = (byte)((v >> 1) | (v & 0x80)); break;
                case 6: r = (byte)(((v & 0x0F) << 4) | ((v & 0xF0) >> 4)); FlagC = false; break;
                case 7: FlagC = (v & 1) != 0; r = (byte)(v >> 1); break;
            }
            FlagZ = r == 0; FlagN = false; FlagH = false;
            SetReg(reg, r);
        }
        else if (group == 1) // BIT b, r
        {
            FlagZ = (v & (1 << bit)) == 0; FlagN = false; FlagH = true;
        }
        else if (group == 2) // RES b, r
        {
            SetReg(reg, (byte)(v & ~(1 << bit)));
        }
        else // SET b, r
        {
            SetReg(reg, (byte)(v | (1 << bit)));
        }
        return reg == 6 ? 16 : 8;
    }

    /// <summary>Runs one 70,224-cycle DMG frame (154 scanlines LY=0..153) and renders the 160x144 PPU LCD.</summary>
    public void RunFrame()
    {
        for (int ly = 0; ly < 154; ly++)
        {
            Mem[0xFF44] = (byte)ly;
            int budget = 456;
            while (budget > 0)
            {
                if (Halted) { TotalCycles += budget; break; }
                budget -= Step();
            }
            if (ly == 144)
            {
                // VBlank tick — wake HALTed frame-sync loops
                Mem[0xFF0F] |= 0x01;
                if (Halted) Halted = false;
            }
        }
        FrameCount++;
        RenderPpu();
    }

    public void RenderPpu()
    {
        byte lcdc = Mem[0xFF40];
        if ((lcdc & 0x80) == 0) { Array.Clear(Lcd, 0, Lcd.Length); return; }

        byte scy = Mem[0xFF42];
        byte scx = Mem[0xFF43];
        byte bgp = Mem[0xFF47];
        ushort mapBase = (lcdc & 0x08) != 0 ? (ushort)0x9C00 : (ushort)0x9800;
        bool unsignedTiles = (lcdc & 0x10) != 0;

        // 1. Background layer (32x32 tilemap with SCX/SCY scroll)
        for (int y = 0; y < LcdH; y++)
        {
            int py = (y + scy) & 0xFF;
            int ty = py >> 3;
            int fineY = py & 7;
            int rowOff = y * LcdW;
            for (int x = 0; x < LcdW; x++)
            {
                int px = (x + scx) & 0xFF;
                int tx = px >> 3;
                int fineX = px & 7;
                byte tileId = Mem[mapBase + ty * 32 + tx];
                int tileAddr = unsignedTiles
                    ? 0x8000 + tileId * 16
                    : 0x9000 + ((sbyte)tileId) * 16;
                byte lo = Mem[tileAddr + fineY * 2];
                byte hi = Mem[tileAddr + fineY * 2 + 1];
                int bit = 7 - fineX;
                int colorIdx = (((hi >> bit) & 1) << 1) | ((lo >> bit) & 1);
                Lcd[rowOff + x] = (byte)((bgp >> (colorIdx * 2)) & 3);
            }
        }

        // 2. OAM Sprites (40 sprites, 8x8)
        if ((lcdc & 0x02) != 0)
        {
            for (int i = 39; i >= 0; i--)
            {
                int o = 0xFE00 + i * 4;
                int sy = Mem[o] - 16;
                int sx = Mem[o + 1] - 8;
                byte tile = Mem[o + 2];
                byte flags = Mem[o + 3];
                if (sy <= -8 || sy >= LcdH || sx <= -8 || sx >= LcdW) continue;
                bool flipX = (flags & 0x20) != 0;
                bool flipY = (flags & 0x40) != 0;
                byte pal = (flags & 0x10) != 0 ? Mem[0xFF49] : Mem[0xFF48];

                for (int r = 0; r < 8; r++)
                {
                    int py = sy + r;
                    if (py < 0 || py >= LcdH) continue;
                    int tr = flipY ? 7 - r : r;
                    byte lo = Mem[0x8000 + tile * 16 + tr * 2];
                    byte hi = Mem[0x8000 + tile * 16 + tr * 2 + 1];
                    for (int c = 0; c < 8; c++)
                    {
                        int px = sx + c;
                        if (px < 0 || px >= LcdW) continue;
                        int tc = flipX ? c : 7 - c;
                        int ci = (((hi >> tc) & 1) << 1) | ((lo >> tc) & 1);
                        if (ci == 0) continue; // shade 0 is transparent for sprites
                        Lcd[py * LcdW + px] = (byte)((pal >> (ci * 2)) & 3);
                    }
                }
            }
        }
    }

    public string Disassemble(ushort addr, out int size)
    {
        byte op = Mem[addr];
        byte d8 = Mem[(ushort)(addr + 1)];
        ushort d16 = (ushort)(Mem[(ushort)(addr + 1)] | (Mem[(ushort)(addr + 2)] << 8));
        size = 1;
        string[] r8 = { "B", "C", "D", "E", "H", "L", "(HL)", "A" };
        if (op == 0x76) return "HALT";
        if (op >= 0x40 && op <= 0x7F) return $"LD {r8[(op >> 3) & 7]}, {r8[op & 7]}";
        if (op >= 0x80 && op <= 0xBF)
        {
            string[] ops = { "ADD", "ADC", "SUB", "SBC", "AND", "XOR", "OR", "CP" };
            return $"{ops[(op >> 3) & 7]} A, {r8[op & 7]}";
        }
        switch (op)
        {
            case 0x00: return "NOP";
            case 0x01: size = 3; return $"LD BC, ${d16:X4}";
            case 0x11: size = 3; return $"LD DE, ${d16:X4}";
            case 0x21: size = 3; return $"LD HL, ${d16:X4}";
            case 0x31: size = 3; return $"LD SP, ${d16:X4}";
            case 0x06: size = 2; return $"LD B, ${d8:X2}";
            case 0x0E: size = 2; return $"LD C, ${d8:X2}";
            case 0x16: size = 2; return $"LD D, ${d8:X2}";
            case 0x1E: size = 2; return $"LD E, ${d8:X2}";
            case 0x26: size = 2; return $"LD H, ${d8:X2}";
            case 0x2E: size = 2; return $"LD L, ${d8:X2}";
            case 0x36: size = 2; return $"LD (HL), ${d8:X2}";
            case 0x3E: size = 2; return $"LD A, ${d8:X2}";
            case 0x18: size = 2; return $"JR {(sbyte)d8:+#;-#;0}";
            case 0x20: size = 2; return $"JR NZ, {(sbyte)d8:+#;-#;0}";
            case 0x28: size = 2; return $"JR Z, {(sbyte)d8:+#;-#;0}";
            case 0x30: size = 2; return $"JR NC, {(sbyte)d8:+#;-#;0}";
            case 0x38: size = 2; return $"JR C, {(sbyte)d8:+#;-#;0}";
            case 0x22: return "LD (HL+), A";
            case 0x2A: return "LD A, (HL+)";
            case 0xC3: size = 3; return $"JP ${d16:X4}";
            case 0xCD: size = 3; return $"CALL ${d16:X4}";
            case 0xC9: return "RET";
            case 0xE0: size = 2; return $"LDH (${d8:X2}), A";
            case 0xF0: size = 2; return $"LDH A, (${d8:X2})";
            case 0xEA: size = 3; return $"LD (${d16:X4}), A";
            case 0xFA: size = 3; return $"LD A, (${d16:X4})";
            case 0xFE: size = 2; return $"CP ${d8:X2}";
            case 0xCB: size = 2; return $"CB ${d8:X2}";
            default: return $"DB ${op:X2}";
        }
    }

    public string SaveState()
    {
        var sb = new StringBuilder();
        sb.AppendLine("GBS1");
        sb.AppendLine($"{AF:X4}|{BC:X4}|{DE:X4}|{HL:X4}|{SP:X4}|{PC:X4}|{(Halted ? 1 : 0)}|{TotalCycles}|{FrameCount}");
        // Save RAM 0x8000..0xFFFF (32 KiB) as Base64
        byte[] ram = new byte[0x8000];
        Array.Copy(Mem, 0x8000, ram, 0, 0x8000);
        sb.AppendLine(Convert.ToBase64String(ram));
        return sb.ToString();
    }

    public bool LoadState(string state)
    {
        if (string.IsNullOrWhiteSpace(state)) return false;
        var lines = state.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 3 || lines[0] != "GBS1") return false;
        try
        {
            var r = lines[1].Split('|');
            AF = Convert.ToUInt16(r[0], 16);
            BC = Convert.ToUInt16(r[1], 16);
            DE = Convert.ToUInt16(r[2], 16);
            HL = Convert.ToUInt16(r[3], 16);
            SP = Convert.ToUInt16(r[4], 16);
            PC = Convert.ToUInt16(r[5], 16);
            Halted = r[6] == "1";
            TotalCycles = long.Parse(r[7]);
            FrameCount = int.Parse(r[8]);
            byte[] ram = Convert.FromBase64String(lines[2]);
            Array.Copy(ram, 0, Mem, 0x8000, Math.Min(ram.Length, 0x8000));
            RenderPpu();
            return true;
        }
        catch { return false; }
    }
}
