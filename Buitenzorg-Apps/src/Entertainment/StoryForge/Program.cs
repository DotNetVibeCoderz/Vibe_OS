using Assist;
using Buitenzorg.App;
using StoryForge;

internal sealed class StoryApp : Desk
{
    static int Main(string[] args) => new StoryApp().Start(args);
    protected override string Title => "StoryForge";

    int worldIdx;
    int sceneIdx;
    int hp = 90, energy = 85, gold = 40, lastRoll = 14;
    readonly List<string> inventory = new() { "Lentera Kuningan", "Kompas" };
    readonly List<string> log = new() { "Petualangan dimulai di Rimba Pusaka Nusantara." };

    WorldSetting World => ChronicleEngine.Worlds[worldIdx];
    StoryScene Scene => World.Scenes[sceneIdx];

    void SwitchWorld(int idx)
    {
        worldIdx = idx; sceneIdx = 0; hp = 90; energy = 85; gold = 40;
        inventory.Clear(); inventory.Add("Kompas");
        log.Clear(); log.Add(T($"Memasuki dunia {World.NameId}.", $"Entered world {World.NameEn}."));
    }

    void PickChoice(StoryChoice c)
    {
        lastRoll = 8 + ((hp + energy + gold + sceneIdx * 7) % 13);
        hp = Math.Clamp(hp + c.HpDelta, 10, 100);
        energy = Math.Clamp(energy + c.EnergyDelta, 5, 100);
        gold = Math.Max(0, gold + c.GoldDelta);
        if (!string.IsNullOrEmpty(c.GrantItem) && !inventory.Contains(c.GrantItem)) inventory.Add(c.GrantItem);
        sceneIdx = Math.Clamp(c.NextScene, 0, World.Scenes.Length - 1);
        log.Add($"[D20={lastRoll}] {(English ? c.LabelEn : c.LabelId)} -> {(English ? Scene.TitleEn : Scene.TitleId)}");
    }

    void ExportChronicle()
    {
        string md = ChronicleEngine.ExportChronicle(World, hp, energy, gold, inventory, log, English);
        string file = "/disk/DOCS/STRY" + Guid.NewGuid().ToString("N")[..4] + ".MD";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, md)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string prompt = AI.Local
            ? "Short RPG scene in " + World.NameEn + ": " + Scene.TitleEn
            : $"Act as an imaginative Dungeon Master for '{(English ? World.NameEn : World.NameId)}' at scene '{(English ? Scene.TitleEn : Scene.TitleId)}'. Hero stats: HP {hp}, Gold {gold}, Items: {string.Join(", ", inventory)}. Continue the story in 1 vivid paragraph and propose 2 bold choices. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "AI Dungeon Master", AI.Ask(prompt, 440));
    }

    protected override void Draw()
    {
        var w = World;
        var s = Scene;

        // Left panel: World selector + Hero Stats + Inventory
        Block(20, 77, 330, 448, P.Panel);
        Text(40, 96, T("Dunia & Karakter", "Worlds & Hero"), P.Ink, 18, true);
        int y = 132;
        for (int i = 0; i < ChronicleEngine.Worlds.Length; i++)
        {
            int idx = i;
            var wi = ChronicleEngine.Worlds[i];
            Button(40, y, 290, English ? wi.NameEn : wi.NameId, () => SwitchWorld(idx), i == worldIdx, 32);
            y += 38;
        }

        // Character sheet card
        Block(40, 254, 290, 146, P.Surface);
        Text(54, 264, w.HeroClass + $"  ·  D20: {lastRoll}", P.Gold, 13, true);
        Text(54, 288, $"HP: {hp}/100    {T("Energi", "Energy")}: {energy}/100", P.Accent, 13, true);
        Block(54, 310, 260, 8, P.Line);
        Block(54, 310, Math.Clamp(260 * hp / 100, 4, 260), 8, P.Accent);
        Text(54, 326, $"{T("Koin", "Gold")}: {gold}   ·   {T("Babak", "Turns")}: {log.Count}", P.Cyan, 12, true);
        Lines(54, 348, T("Tas: ", "Bag: ") + string.Join(", ", inventory), 32, 2, P.Ink2, 12);

        Button(40, 412, 290, T("Simpan Kronik (.MD)", "Save Chronicle (.MD)"), ExportChronicle);
        Button(40, 460, 290, AI.Local ? "Local GGUF" : T("Lanjutkan dengan AI DM", "Continue with AI DM"), AskAi, true);

        // Right panel: Active Story Narrative + Branching Choices
        Block(365, 77, 535, 448, P.Panel);
        Text(388, 96, English ? s.TitleEn : s.TitleId, P.Accent, 18, true);
        Block(388, 132, 488, 152, P.Surface);
        Lines(404, 146, English ? s.BodyEn : s.BodyId, 54, 6, P.Ink, 14);

        Text(388, 298, T("Pilih Aksi Selanjutnya:", "Choose Your Next Action:"), P.Gold, 13, true);
        int cy = 322;
        foreach (var ch in s.Choices)
        {
            var choice = ch;
            Button(388, cy, 488, ">> " + (English ? choice.LabelEn : choice.LabelId), () => PickChoice(choice), false, 36);
            cy += 44;
        }

        Text(388, 420, T("Jejak Terakhir:", "Recent Log:"), P.Cyan, 12, true);
        Lines(388, 440, log[^1], 58, 1, P.Ink2, 12);
        Button(388, 472, 488, T("Baca Seluruh Kronik Petualangan", "Read Full Adventure Chronicle"), () =>
            ReadAll(English ? w.NameEn : w.NameId, ChronicleEngine.ExportChronicle(w, hp, energy, gold, inventory, log, English)), false, 34);
    }

    protected override void Verify()
    {
        Check(ChronicleEngine.Worlds.Length == 3, "3 worlds");
        int gBefore = gold;
        PickChoice(Scene.Choices[0]);
        Check(gold > gBefore && inventory.Contains("Peta Kujang"), "choice state transition & item");
        SwitchWorld(2);
        Check(World.NameEn.Contains("Garuda") && sceneIdx == 0, "switch world");
        string md = ChronicleEngine.ExportChronicle(World, hp, energy, gold, inventory, log, true);
        Check(md.Contains("StoryForge") && md.Contains("Adventure Log"), "chronicle markdown");
        Check(AI.Ask("Story", 6).Length > 0, "local ai");
    }
}
