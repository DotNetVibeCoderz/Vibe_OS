using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Kontak.Core;

public enum ContactGroup { All, Starred, Work, Family, Community }

public sealed class ContactItem
{
    public int Id;
    public ContactGroup Group;
    public string Name;
    public string Role;
    public string Org;
    public string Phone;
    public string Email;
    public string City;
    public string Birthday;
    public string Notes;
    public int AvatarRgb;
    public bool Starred;

    public string Initials
    {
        get
        {
            var parts = (Name ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1) return parts[0].Substring(0, 1).ToUpperInvariant();
            return (parts[0][0].ToString() + parts[parts.Length - 1][0]).ToUpperInvariant();
        }
    }
}

public sealed class ContactBook
{
    public readonly List<ContactItem> Items = new();
    int _nextId = 1;

    public ContactBook(bool english = false)
    {
        LoadDefault(english);
    }

    public void LoadDefault(bool en)
    {
        Items.Clear();
        _nextId = 1;

        Add(ContactGroup.Work, "Kang Fadhil", en ? "Lead OS Architect" : "Arsitek Utama OS", "Gravicode Studios",
            "+62 812-2501-0101", "fadhil@buitenzorg.os", "Bogor, Jawa Barat", "1990-05-14",
            en ? "Creator of Buitenzorg OS (Ring 0 Rust + Ring 3 .NET 10 JIT)." : "Pencipta Buitenzorg OS (Kernel Rust + Userland .NET 10 JIT).", 0x10B981, true);

        Add(ContactGroup.Work, "Nadia Kusuma", en ? "Principal UI Designer" : "Desainer UI Utama", "Gravicode Studios",
            "+62 813-8820-4412", "nadia@gravicode.id", "Bandung, Jawa Barat", "1994-09-22",
            en ? "Owns Obsidian & Ivory theme systems and Double-Bezel visual language." : "Penanggung jawab tema Obsidian & Terang serta sistem visual Double-Bezel.", 0x38BDF8, true);

        Add(ContactGroup.Work, "Raka Prasetyo", en ? "Kernel & Driver Engineer" : "Insinyur Kernel & Driver", "Gravicode Studios",
            "+62 811-9402-7731", "raka@buitenzorg.os", "Depok, Jawa Barat", "1992-03-08",
            en ? "Maintains e1000 NIC, AC'97 audio driver, and SMP scheduler." : "Pengelola driver jaringan e1000, audio AC'97, dan penjadwal SMP.", 0xF59E0B, false);

        Add(ContactGroup.Community, "Dr. Hendra Wijaya", en ? "STEM Workshop Chair" : "Ketua Lab STEM", "Institut Sains Nusantara",
            "+62 815-7712-9088", "hendra@stem-nusantara.edu", "Yogyakarta, DIY", "1982-11-03",
            en ? "Uses GrafikaMath & PetaPikir across 20 offline lab computers." : "Menggunakan GrafikaMath & PetaPikir di 20 komputer lab luring.", 0xA78BFA, true);

        Add(ContactGroup.Community, "Hosni Rachmani", en ? "Open Source Creator" : "Kreator Open Source", "Adwam Project",
            "+62 818-6601-3345", "hosni@adwam.app", "Jakarta Selatan", "1991-07-19",
            en ? "Original author of Adwam Muslim Daily companion app." : "Kreator asli aplikasi pendamping ibadah harian Adwam.", 0x10B981, false);

        Add(ContactGroup.Family, "Ayu Lestari", en ? "Sister · Architect" : "Adik · Arsitek", "Studio Tropis Bogor",
            "+62 812-3310-5590", "ayu.lestari@tropis.id", "Bogor, Jawa Barat", "1996-01-28",
            en ? "Sunday family dinner coordinator at Kebun Raya." : "Koordinator makan malam keluarga hari Minggu di Kebun Raya.", 0xF43F5E, true);

        Add(ContactGroup.Family, "Budi Santoso", en ? "Uncle · Coffee Roaster" : "Paman · Sangrai Kopi", "Kopi Arabika Salak",
            "+62 817-5040-8821", "budi@kopisalak.id", "Sukabumi, Jawa Barat", "1975-08-12",
            en ? "Supplies single-origin Mount Salak Arabica beans." : "Pemasok biji kopi Arabika Gunung Salak untuk studio.", 0xD97706, false);

        Items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
    }

    public ContactItem Add(ContactGroup grp, string name, string role, string org, string phone, string email,
        string city, string bday, string notes, int rgb, bool starred)
    {
        var c = new ContactItem
        {
            Id = _nextId++, Group = grp, Name = name, Role = role, Org = org, Phone = phone, Email = email,
            City = city, Birthday = bday, Notes = notes, AvatarRgb = rgb, Starred = starred
        };
        Items.Add(c);
        Items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return c;
    }

    public List<ContactItem> Filter(ContactGroup grp, string query)
    {
        string q = (query ?? "").Trim();
        var list = new List<ContactItem>();
        foreach (var c in Items)
        {
            bool match = grp == ContactGroup.All || (grp == ContactGroup.Starred ? c.Starred : c.Group == grp);
            if (!match) continue;
            if (q.Length > 0 &&
                !c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !c.Org.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !c.Email.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !c.City.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(c);
        }
        return list;
    }

    public int CountGroup(ContactGroup grp) => Filter(grp, "").Count;

    public bool DeleteById(int id)
    {
        if (Items.Count <= 1) return false;
        return Items.RemoveAll(x => x.Id == id) > 0;
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "Kontak");
    }

    public string SaveKtk(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "CONTACTS.KTK");
        var sb = new StringBuilder();
        sb.AppendLine("KONTAK_V1");
        foreach (var c in Items)
            sb.AppendLine($"C|{c.Id}|{(int)c.Group}|{c.Name}|{c.Role}|{c.Org}|{c.Phone}|{c.Email}|{c.City}|{c.Birthday}|{c.AvatarRgb:X6}|{(c.Starred ? 1 : 0)}|{c.Notes}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static ContactBook LoadKtk(string path)
    {
        var bk = new ContactBook();
        if (!File.Exists(path)) return bk;
        bk.Items.Clear();
        int maxId = 0;
        foreach (string line in File.ReadAllLines(path))
        {
            var p = line.Split('|');
            if (p[0] == "C" && p.Length >= 13)
            {
                int id = int.Parse(p[1], CultureInfo.InvariantCulture);
                maxId = Math.Max(maxId, id);
                bk.Items.Add(new ContactItem
                {
                    Id = id, Group = (ContactGroup)int.Parse(p[2], CultureInfo.InvariantCulture),
                    Name = p[3], Role = p[4], Org = p[5], Phone = p[6], Email = p[7], City = p[8], Birthday = p[9],
                    AvatarRgb = int.Parse(p[10], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                    Starred = p[11] == "1", Notes = p[12]
                });
            }
        }
        bk._nextId = maxId + 1;
        return bk;
    }

    public string ExportVcard(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "CONTACTS.VCF");
        var sb = new StringBuilder();
        foreach (var c in Items)
        {
            sb.AppendLine("BEGIN:VCARD");
            sb.AppendLine("VERSION:3.0");
            sb.AppendLine($"FN:{c.Name}");
            sb.AppendLine($"ORG:{c.Org}");
            sb.AppendLine($"TITLE:{c.Role}");
            sb.AppendLine($"TEL;TYPE=CELL:{c.Phone}");
            sb.AppendLine($"EMAIL;TYPE=INTERNET:{c.Email}");
            if (!string.IsNullOrEmpty(c.City)) sb.AppendLine($"ADR:;;{c.City};;;;");
            if (!string.IsNullOrEmpty(c.Notes)) sb.AppendLine($"NOTE:{c.Notes}");
            sb.AppendLine("END:VCARD");
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
