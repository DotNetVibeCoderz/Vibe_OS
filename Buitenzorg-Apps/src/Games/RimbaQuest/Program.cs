using Buitenzorg.App;
using Buitenzorg.UI;
using RimbaQuest.Core;
using RimbaQuest.UI;

int w = 1040, h = 680;
bool dark = true, demoQuest = false, selftest = false;
string? lang = null;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--lang" when i + 1 < args.Length: lang = args[++i]; break;
        case "--theme" when i + 1 < args.Length: dark = !args[++i].Equals("light", StringComparison.OrdinalIgnoreCase); break;
        case "--demo-quest": demoQuest = true; break;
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
    var c = new Checks("RimbaQuest");
    var eng = new RimbaEngine();

    // 1. Initial world state
    c.That(eng.HeroX == 2 && eng.HeroY == 7 && eng.TotalCrystals == 3 && eng.Enemies.Count == 5,
        "initial 16x10 world has 3 Pusaka crystals and 5 enemies");

    // 2. Movement & wall collision
    bool movedRight = eng.Move(Dir.Right);
    c.That(movedRight && eng.HeroX == 3 && eng.Steps == 1, "hero moves east cleanly");
    eng.Reset();
    eng.Move(Dir.Left); // (1,7)
    bool blockedTree = eng.Move(Dir.Left); // (0,7) is Tree
    c.That(!blockedTree && eng.HeroX == 1, "forest canopy trees block walking");

    // 3. Demo quest state & combat
    eng.LoadDemoQuest();
    c.That(eng.Level == 3 && eng.CrystalsCollected == 2 && eng.Enemies[2].Hp == 18,
        "demo-quest starts Lv.3 with 2/3 relics at temple courtyard");

    int stoneHpBefore = eng.Enemies[2].Hp;
    eng.CastFireball();
    c.That(eng.Enemies[2].Hp < stoneHpBefore && eng.Defeated >= 3,
        "fireball defeats Stone Guardian and awards XP/Gold");

    // 4. Heal spell restores HP
    int hpBefore = eng.Hp;
    eng.CastHeal();
    c.That(eng.Hp >= hpBefore, "heal spell restores hero HP");

    // 5. Sword slash & save/load .RMQ round-trip
    eng.SwordSlash();
    string saved = eng.SaveState();
    var restored = new RimbaEngine();
    bool loaded = restored.LoadState(saved);
    c.That(loaded && restored.Level == eng.Level && restored.Gold == eng.Gold && restored.CrystalsCollected == eng.CrystalsCollected,
        ".RMQ quest save/load round-trip preserves full state");

    // 6. Skia bitmap render
    using (var bmp = RimbaArt.RenderWorld(eng, 640, 420, true))
        c.That(bmp.Width == 640 && bmp.Height == 420, "Skia tilemap renders 640x420 RGB frame");

    // 7. Bilingual ID/EN toggle
    I18n.Init("id");
    string idTxt = I18n.T("Pedang", "Slash");
    I18n.Toggle();
    string enTxt = I18n.T("Pedang", "Slash");
    c.That(idTxt == "Pedang" && enTxt == "Slash", "bilingual ID/EN toggle works");

    // 8. Headless UI frame render
    var app = new RimbaApp(960, 620, true, true, headless: true);
    app.W.UpdateLayout();
    app.W.RenderFrame();
    c.That(app.W.Bounds.Width == 960, "headless UI frame renders cleanly");

    Console.WriteLine(c.ToString());
    if (c.Ok) Console.WriteLine("MILESTONE: RIMBAQUEST OK");
    Environment.Exit(c.Ok ? 0 : 1);
}

var liveApp = new RimbaApp(w, h, dark, demoQuest, headless: false);
liveApp.W.UpdateLayout();
liveApp.W.RenderFrame();
Console.WriteLine("RIMBAQUEST: FRAME READY");
application.Run(liveApp.W);
