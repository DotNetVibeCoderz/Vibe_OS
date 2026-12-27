using Buitenzorg.App;
using Buitenzorg.UI;

namespace MTanam;

public static class SelfTest
{
    static T Get<T>(Planter a, string name) where T : Control => a.W.FindControl<T>(name) ?? throw new Exception("tidak ada " + name);

    /// <summary>Click a control, scrolled into view first.</summary>
    static void Click(Planter a, Control c)
    {
        c.BringIntoView();
        a.W.UpdateLayout();
        a.W.SimulateClick(c);
    }

    /// <summary>Go through the questions up to `to` with made-up answers.</summary>
    public static void Walk(Planter a, Planter.Step to)
    {
        if (to >= Planter.Step.Disk) a.Go(Planter.Step.Disk);
        if (to < Planter.Step.Account) return;
        (a.UserName, a.Password, a.Again) = ("melati", "kebun raya", "kebun raya");
        a.Go(Planter.Step.Account);
        if (to >= Planter.Step.Review && a.Plan != null) a.Go(Planter.Step.Review);
        if (to >= Planter.Step.Done) a.Go(to);
    }

    const string Two =
        "@disk\thd0\tDisk Windows\t1000215216\tgpt\t\t\n" +
        "@part\t1\t2048\t204800\tesp\tEFI\tFAT32\tSYSTEM\t71303168\t/hd0\tBoot Windows\t\n" +
        "@part\t2\t206848\t32768\treserved\tMSR\t\t\t0\t\t\t\n" +
        "@part\t3\t239616\t629145600\tdata\tBasic data partition\tNTFS\tWindows\t96636764160\t/hd0-2\tWindows\t\n" +
        "@free\t629385216\t370829312\n" +
        "@disk\thd1\tDisk Kosong\t1953525168\tnone\t\t\n@free\t2048\t1953523087\n" +
        "@disk\thd2\tDisk Lama\t100000000\tmbr\t\t\n" +
        "@part\t1\t2048\t20000000\tdata\t\tNTFS\tSatu\t0\t/hd2\t\t\n" +
        "@part\t2\t20002048\t79997952\textended\t\t\t\t0\t\t\t\n" +
        "@part\t5\t20004096\t30000000\tlinux\t\text4\tDua\t0\t\tDebian GNU/Linux 14\t\n" +
        "@part\t6\t50006144\t40000000\tlinux\t\text4\tTiga\t0\t\t\t\n";

    public static Checks Run()
    {
        var c = new Checks("Pasang");
        bool device = Shell.IsAvailable;
        Disks.Simulated = Two;
        var disks = Disks.Parse(Two);
        const long need = 420L << 20;

        // ---- plans
        var w = new DiskPlan(disks[0], true, need);
        c.That(w.UseFreeSpace() == "" && !w.Destroys && w.Problem() == "", "beside Windows nothing is lost");
        c.That(w.Text() == "create=hd0 629385216 370829312 esp Buitenzorg OS\ntarget=hd0 629385216\n", "only the free space is used: " + w.Text().Replace('\n', '|'));
        c.That(w.Changes().Exists(x => !x.Lost && x.Text.Contains("Windows")), "and it says that Windows stays");
        c.That(w.UseWholeDisk() == "" && w.Destroys && w.NewTable, "the whole disk erases");
        c.That(w.Text().StartsWith("table=hd0\ncreate=hd0 2048 2048 bios Boot BIOS\ncreate=hd0 4096 ") && w.Text().EndsWith("target=hd0 4096\n"), "a new table, the BIOS stages' place, Buitenzorg");
        c.That(w.Changes()[0].Lost && w.Changes()[0].Text.Contains("Windows"), "it names what goes: " + w.Changes()[0].Text);
        var old = new DiskPlan(disks[0], false, need);
        c.That(old.UseFreeSpace() == "" && old.Text().Contains(" 2048 bios Boot BIOS\n") && old.Problem() == "", "a BIOS on a GPT disk gets the small partition too");
        w.Reset();
        c.That(w.Text() == "" && w.Problem() == Words.NoTarget, "reset: the disk as it is");
        c.That(w.Install(w.Parts.Find(p => p.P.Slot == 3)!, long.MaxValue) == "" && w.Text().StartsWith("delete=hd0 3\ncreate=hd0 239616 "), "Windows replaced: delete, then create: " + w.Text().Replace('\n', '|'));
        c.That(w.Target!.P.End > 999000000, "together with the free space behind it");
        var data = new DiskPlan(disks[1], true, need);
        var gap = data.Room()!;
        c.That(data.Install(gap, 200000000) == "" && data.Room() is { } rest && data.Add(rest.P.Start, rest.P.Sectors, "data", "Data") != null, "Buitenzorg and a data partition by hand");
        data.ResizeNew(data.Target!, 1);
        c.That(data.Problem() != "", "too small is said");
        data.ResizeNew(data.Target!, data.Needed);
        c.That(data.Problem() == "" && data.Text().Contains("format=hd1 "), "the least size goes, the data partition is formatted");
        var mbr = new DiskPlan(disks[2], false, need);
        c.That(mbr.Delete(mbr.Parts.Find(p => p.P.Slot == 2)!) == Words.ExtendedFirst, "an extended partition is not deleted with others inside");
        mbr.Delete(mbr.Parts.Find(p => p.P.Slot == 5)!);
        mbr.Delete(mbr.Parts.Find(p => p.P.Slot == 6)!);
        c.That(mbr.Delete(mbr.Parts.Find(p => p.P.Slot == 2)!) == "" && mbr.Text() == "delete=hd2 6\ndelete=hd2 5\ndelete=hd2 2\n", "logical partitions go from the last on");
        c.That(mbr.UseFreeSpace().Length > 0 && mbr.Target == null, "no room: it says what to do");
        c.That(Disks.SizeText(1500000000000) == "1,5 TB" && Disks.SizeText(120034123776) == "120 GB", "sizes as on the box");
        var st = Disks.ParseStatus("@pasang\tjalan\tsalin\t430\t100\t200\tCLRHOST.ELF\n@catatan\tJuga di menu boot: Windows\n");
        c.That(st is { State: "jalan", Step: "salin", PerMille: 430, Total: 200, Text: "CLRHOST.ELF" } && st.Notes.Count == 1, "the kernel's progress is read");

        // ---- the pages
        Words.English = false;
        var a = new Planter(headless: true);
        a.W.RenderFrame();
        Click(a, Get<Choice>(a, "en"));
        c.That(Words.Next == "Continue" && Get<Button>(a, "next").Content as string == "Continue", "English at once");
        Click(a, Get<Choice>(a, "id"));
        Click(a, Get<Button>(a, "next"));
        c.That(a.At == Planter.Step.Disk, "to the disks");
        if (!device)
        {
            c.That(a.Chosen == Planter.Way.Beside && Get<Button>(a, "next").IsEnabled, "what loses nothing is proposed");
            Click(a, Get<Choice>(a, "whole"));
            c.That(a.Chosen == Planter.Way.Whole && a.Plan!.Destroys, "the whole disk");
            Click(a, Get<Choice>(a, "byhand"));
            c.That(a.Chosen == Planter.Way.ByHand && !Get<Button>(a, "next").IsEnabled, "by hand: first choose a place");
            var bar = Get<DiskBar>(a, "bar");
            var places = bar.Layout();
            c.That(places.Count == 4 && places[^1].Where.Right == bar.Bounds.Right && places.TrueForAll(p => p.Where.Width >= 24), "every partition can be hit");
            bar.BringIntoView();
            a.W.UpdateLayout();
            places = bar.Layout();
            a.W.SimulateClickAt(places[^1].Where.Center.X, places[^1].Where.Center.Y);
            Click(a, Get<Button>(a, "here"));
            c.That(a.Plan!.Target != null && Get<Button>(a, "next").IsEnabled, "installed into the free ground");
            a.W.RenderFrame();
            Click(a, Get<Button>(a, "next"));
        }
        else a.Go(Planter.Step.Account);
        c.That(a.At == Planter.Step.Account && !Get<Button>(a, "next").IsEnabled, "an account is needed");
        a.W.SimulateKeys("Melati");
        c.That(!Get<Button>(a, "next").IsEnabled, "capital letters are not");
        Get<TextBox>(a, "user").Text = "melati";
        Get<TextBox>(a, "password").Text = "kebun raya";
        Get<TextBox>(a, "again").Text = "kebun";
        c.That(!Get<Button>(a, "next").IsEnabled, "the passwords differ");
        Get<TextBox>(a, "again").Text = "kebun raya";
        c.That(Get<Button>(a, "next").IsEnabled, "a good account");
        a.W.RenderFrame();
        if (!device)
        {
            Get<ComboBox>(a, "theme").SelectedIndex = 1; // dark
            Click(a, Get<Button>(a, "next"));
            a.W.RenderFrame();
            c.That(a.At == Planter.Step.Review && Get<Button>(a, "go").Content as string == Words.Go(false), "one more look");
            c.That(a.PlanText().Contains("\nuser=melati\npassword=kebun raya\n") && a.PlanText().Contains("\ntheme=dark\n") && a.PlanText().Contains("loader=1\n"), "the plan holds account, theme and loader");
            var loaderBox = Get<CheckBox>(a, "loader");
            Click(a, loaderBox);
            c.That(!a.InstallLoader && a.PlanText().Contains("loader=0\n"), "loader toggle updates plan");
            Click(a, loaderBox);
            c.That(a.InstallLoader && a.PlanText().Contains("loader=1\n"), "loader toggle restores plan");
            c.That(Words.Slides.Length == 10 && Array.Exists(Words.Slides, s => s.Picture == "KARYA") && Array.Exists(Words.Slides, s => s.Picture == "KOMPAS") && Array.Exists(Words.Slides, s => s.Picture == "TENUN" && s.Text.Contains("Blood")), "10 showcase slides incl. KARYA, KOMPAS and Blood");
            Click(a, Get<Button>(a, "go"));
            c.That(a.At == Planter.Step.Install && a.Password == "", "it begins, and forgets the password");
            a.W.SimulateCloseRequest();
            c.That(!a.W.IsClosed, "window cannot close during install");
            a.Scene.GoSlide(1);
            int afterNext = a.Scene.CurrentSlide;
            a.Scene.GoSlide(1);
            c.That(a.Scene.CurrentSlide != afterNext, "manual slide navigation advances showcase");
            for (int i = 0; i < 60 && a.At == Planter.Step.Install; i++) { a.Beat(); if (i % 10 == 0) a.W.RenderFrame(); }
            a.W.RenderFrame();
            c.That(a.At == Planter.Step.Done && a.Scene.Stem.Grown == 1, "and it flowers");
        }
        // small screens
        foreach (var (sw, sh) in new[] { (800, 600), (1920, 1080), (480, 800) })
        {
            a.W.Resize(sw, sh);
            for (int s = 0; s <= 3; s++)
            {
                if (s == 3 && a.Plan == null) break;
                a.Go((Planter.Step)s);
                a.W.UpdateLayout();
                a.W.RenderFrame();
                foreach (var b in a.W.Descendants()) if (b is Button { IsVisible: true } x && x.Name == "next") c.That(x.Bounds.Right <= sw && x.Bounds.Bottom <= sh - Stem.Height + 8, "step " + s + " fits " + sw + "x" + sh + ": " + x.Bounds.Bottom);
            }
        }
        if (!device)
        {
            a.Go(Planter.Step.Done);
            a.W.SimulateCloseRequest();
            c.That(a.W.IsClosed, "window may close once done");
        }
        Disks.Simulated = null;
        return c;
    }
}
