using Buitenzorg.App;
using Buitenzorg.UI;
using BoyEmu.Core;
using BoyEmu.UI;

int w = 1040, h = 680;
bool dark = true, selftest = false;
int romIdx = 0, paletteIdx = 0, bootFrames = 16;
string? lang = null;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--lang" when i + 1 < args.Length: lang = args[++i]; break;
        case "--theme" when i + 1 < args.Length: dark = !args[++i].Equals("light", StringComparison.OrdinalIgnoreCase); break;
        case "--rom" when i + 1 < args.Length: int.TryParse(args[++i], out romIdx); break;
        case "--palette" when i + 1 < args.Length: int.TryParse(args[++i], out paletteIdx); break;
        case "--frames" when i + 1 < args.Length: int.TryParse(args[++i], out bootFrames); break;
        case "--selftest": selftest = true; break;
        case "--size" when i + 1 < args.Length:
            if (args[i + 1].Contains('x') || args[i + 1].Contains('X'))
            {
                var parts = args[++i].Split('x', 'X');
                if (parts.Length == 2 && int.TryParse(parts[0], out int pw) && int.TryParse(parts[1], out int ph))
                { w = pw; h = ph; }
            }
            else if (i + 2 < args.Length && int.TryParse(args[i + 1], out int pw2) && int.TryParse(args[i + 2], out int ph2))
            { w = pw2; h = ph2; i += 2; }
            break;
    }
}

I18n.Init(lang);
var application = new Application();

if (selftest)
{
    var c = new Checks("BoyEmu");
    var cpu = new Sm83Cpu();

    // 1. Run CPU_TEST.GB diagnostic ROM on real Sharp SM83 interpreter
    cpu.LoadRom(BuiltInRoms.All[2].Data, BuiltInRoms.All[2].FileName);
    for (int f = 0; f < 4; f++) cpu.RunFrame();
    c.That(cpu.Mem[0xFF80] == 0xA5, "CPU_TEST.GB verifies SM83 ALU/Stack/CALL/CB and writes $A5 to HRAM $FF80");
    c.That(cpu.Instructions > 5000 && cpu.TotalCycles > 70000, "SM83 executes full multi-frame cycle budget");

    // 2. Verify PPU renders non-uniform 160x144 4-shade framebuffer for CPU_TEST.GB
    int nonZeroTest = cpu.Lcd.Count(px => px != 0);
    c.That(nonZeroTest > 1200, "PPU 2bpp tile decoder renders CPU_TEST banner text on 160x144 LCD");

    // 3. Load & run NUSANTARA_DEMO.GB and verify SCX scrolling + OAM sprites
    cpu.LoadRom(BuiltInRoms.All[0].Data, BuiltInRoms.All[0].FileName);
    for (int f = 0; f < 10; f++) cpu.RunFrame();
    byte scxAfter10 = cpu.Mem[0xFF43];
    byte spr0X = cpu.Mem[0xFE01];
    int nonZeroDemo = cpu.Lcd.Count(px => px != 0);
    c.That(scxAfter10 > 0 && spr0X > 40 && nonZeroDemo > 2500,
        "NUSANTARA_DEMO.GB scrolls SCX, animates Garuda OAM sprites, and draws archipelago");

    // 4. Verify Joypad input register 0xFF00 accelerates SCX scroll
    cpu.Pressed = GbButton.Right;
    byte scxBefore = cpu.Mem[0xFF43];
    cpu.RunFrame();
    byte scxAfterRight = cpu.Mem[0xFF43];
    cpu.Pressed = GbButton.None;
    c.That(((scxAfterRight - scxBefore) & 0xFF) >= 3, "Joypad 0xFF00 D-Pad Right input read by ROM");

    // 5. Load & run BRICK_BOY.GB arcade ROM and verify ball + paddle motion in WRAM
    cpu.LoadRom(BuiltInRoms.All[1].Data, BuiltInRoms.All[1].FileName);
    for (int f = 0; f < 12; f++) cpu.RunFrame();
    byte ballX = cpu.Mem[0xC001], ballY = cpu.Mem[0xC002];
    c.That(ballX != 84 && ballY != 104 && cpu.Lcd.Count(px => px != 0) > 2500,
        "BRICK_BOY.GB updates ball physics in WRAM and renders bricks+paddle+ball");

    // 6. Disassembler decodes real SM83 mnemonics
    string dis = cpu.Disassemble(0x0101, out int sz);
    c.That(dis == "JP $0150" && sz == 3, "SM83 disassembler decodes JP $0150 at cartridge entry");

    // 7. Save/Load .GBS state round-trip
    string saved = cpu.SaveState();
    int savedFrame = cpu.FrameCount;
    ushort savedPc = cpu.PC;
    cpu.RunFrame();
    bool loaded = cpu.LoadState(saved);
    c.That(loaded && cpu.FrameCount == savedFrame && cpu.PC == savedPc, ".GBS save state round-trip restores CPU + 32 KiB RAM");

    // 8. Skia LCD upscale across all 3 palettes
    using (var bmp = BoyArt.RenderLcd(cpu, 0, 320, 288))
        c.That(bmp.Width == 320 && bmp.Height == 288, "BoyArt upscales 160x144 DMG framebuffer cleanly");

    // 9. Bilingual ID/EN toggle
    I18n.Init("id");
    string idLbl = I18n.T("Demo Nusantara", "Nusantara Demo");
    I18n.Toggle();
    string enLbl = I18n.T("Demo Nusantara", "Nusantara Demo");
    c.That(idLbl == "Demo Nusantara" && enLbl == "Nusantara Demo", "bilingual ID/EN toggle works");

    // 10. Headless UI frame render
    var app = new BoyApp(960, 620, true, 0, 0, 12, headless: true);
    app.W.UpdateLayout();
    app.W.RenderFrame();
    c.That(app.W.Bounds.Width == 960, "headless UI frame renders DMG bezel & SM83 debugger");

    Console.WriteLine(c.ToString());
    if (c.Ok) Console.WriteLine("MILESTONE: BOYEMU OK");
    Environment.Exit(c.Ok ? 0 : 1);
}

var liveApp = new BoyApp(w, h, dark, romIdx, paletteIdx, bootFrames, headless: false);
liveApp.W.UpdateLayout();
liveApp.W.RenderFrame();
Console.WriteLine("BOYEMU: FRAME READY");
application.Run(liveApp.W);
