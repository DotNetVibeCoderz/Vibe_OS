namespace TeleprompterPro.Core;

public record Segment(string Name, string Text);

public sealed class Script
{
    public readonly List<Segment> Parts = new();
    public Script(string script)
    {
        string title = "01";
        var words = new List<string>();
        void Flush()
        {
            if (words.Count == 0) return;
            Parts.Add(new Segment(title,string.Join(" ",words)));
            words.Clear();
        }
        foreach (string line in script.Replace("\r","").Split('\n'))
        {
            if (line.StartsWith("# ")) { Flush(); title = line[2..].Trim(); }
            else if (line.Trim().Length > 0) words.Add(line.Trim());
        }
        Flush();
        if (Parts.Count is 0 or > 100 || Parts.Any(p => p.Name.Length is 0 or > 40)) throw new FormatException();
    }

    public static Script Example(bool en) => new(en ?
        "# Opening\nGood morning from Bogor. Today we follow the first train into the city and meet the people who keep it moving.\n# Report\nThe platform is already busy. Our reporter joins us from the main entrance with an update.\n# Closing\nThank you for joining us. See you tomorrow morning." :
        "# Pembukaan\nSelamat pagi dari Bogor. Hari ini kita mengikuti kereta pertama ke kota dan bertemu para petugas di balik perjalanan ini.\n# Liputan\nPeron sudah ramai. Reporter kami siap menyampaikan kabar terbaru dari pintu utama stasiun.\n# Penutup\nTerima kasih telah bersama kami. Sampai jumpa besok pagi.");

    public List<(int Id,string Text)> Wrap(int columns)
    {
        var result = new List<(int,string)>();
        for (int i = 0; i < Parts.Count; i++)
        {
            string line = "";
            foreach (string word in Parts[i].Text.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length+word.Length+1 > columns)
                {
                    result.Add((i,line));
                    line = "";
                }
                int offset = 0;
                while (word.Length-offset > columns)
                {
                    result.Add((i,word.Substring(offset,columns)));
                    offset += columns;
                }
                line += (line.Length == 0 ? "" : " ")+word[offset..];
            }
            if (line.Length > 0) result.Add((i,line));
        }
        return result;
    }
}
