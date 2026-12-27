using System.Collections.Generic;

namespace Kontak.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]     = ("Kontak — Buku Alamat & vCard 3.0", "Kontak — Address Book & vCard 3.0"),
        ["grp.all"]       = ("Semua Kontak", "All Contacts"),
        ["grp.starred"]   = ("Favorit", "Favorites"),
        ["grp.work"]      = ("Kerja", "Work"),
        ["grp.family"]    = ("Keluarga", "Family"),
        ["grp.community"] = ("Komunitas", "Community"),
        ["btn.add"]       = ("+ Tambah Kontak", "+ New Contact"),
        ["btn.save_new"]  = ("Simpan Kontak", "Save Contact"),
        ["btn.cancel"]    = ("Batal", "Cancel"),
        ["btn.star"]      = ("Favorit", "Favorite"),
        ["btn.delete"]    = ("Hapus", "Delete"),
        ["btn.vcf"]       = ("Ekspor vCard", "Export vCard"),
        ["btn.save"]      = ("Simpan .KTK", "Save .KTK"),
        ["theme.dark"]    = ("Gelap", "Dark"),
        ["theme.light"]   = ("Terang", "Light"),
        ["sec.groups"]    = ("GRUP KONTAK", "CONTACT GROUPS"),
        ["sec.summary"]   = ("RINGKASAN BUKU", "DIRECTORY STATS"),
        ["sec.new"]       = ("TAMBAH KONTAK BARU", "ADD NEW CONTACT"),
        ["lbl.search"]    = ("Cari nama, email, kota...", "Search name, email, city..."),
        ["lbl.phone"]     = ("TELEPON", "PHONE"),
        ["lbl.email"]     = ("EMAIL", "EMAIL"),
        ["lbl.org"]       = ("ORGANISASI & PERAN", "ORGANIZATION & ROLE"),
        ["lbl.city"]      = ("LOKASI & ULANG TAHUN", "LOCATION & BIRTHDAY"),
        ["lbl.notes"]     = ("CATATAN", "NOTES"),
        ["lbl.name"]      = ("Nama Lengkap:", "Full Name:"),
        ["lbl.phone_in"]  = ("Nomor Telepon:", "Phone Number:"),
        ["lbl.email_in"]  = ("Alamat Email:", "Email Address:"),
        ["lbl.org_in"]    = ("Organisasi:", "Organization:"),
        ["lbl.empty"]     = ("Tidak ada kontak di grup ini.", "No contacts in this group."),
        ["toast.saved"]   = ("Kontak tersimpan:", "Contacts saved:"),
        ["toast.vcf"]     = ("vCard 3.0 diekspor:", "vCard 3.0 exported:"),
        ["toast.added"]   = ("Kontak baru ditambahkan!", "New contact added!"),
        ["status.tail"]   = ("Buku Alamat Luring .KTK & RFC 2426 vCard 3.0 (.VCF)", "Offline .KTK Address Book & RFC 2426 vCard 3.0 (.VCF)"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
