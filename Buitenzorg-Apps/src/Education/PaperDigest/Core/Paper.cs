using MBaca;
using System.Text;

namespace PaperDigest;

internal sealed record Paper(string Title,string Author,string Year,string Source,string[] Pages)
{
    internal static Paper Sample() => new("A small reading experiment","N. Sample","2026","Demo",
        new[]{"Background: Students tested two ways to annotate a page.\nMethods: Twelve volunteers read two short texts.",
              "Results: Readers recalled more examples with notes.\nLimitations: The group was small and the trial lasted one day."});
    internal static Paper Load(byte[] data)
    {
        if (data.Length == 0 || data.Length > 4*1024*1024) throw new FormatException();
        if (PdfReader.IsPdf(data))
        {
            var pdf = PdfReader.Parse(data);
            if (pdf.Error != "" || !pdf.Pages.Any(s => s.Trim().Length > 0)) throw new FormatException();
            return new(pdf.Title,pdf.Author,"","",pdf.Pages.ToArray());
        }
        string text = Encoding.UTF8.GetString(data).Trim();
        if (text.Length == 0 || text.Contains('\0')) throw new FormatException();
        return new(text.Split('\n')[0].Trim().TrimStart('#',' '),"","","",text.Split('\f'));
    }
    static readonly string[][] Labels =
    {
        new[]{"background","introduction","abstract","pendahuluan","latar belakang","abstrak"},
        new[]{"method","materials","metode","metodologi"},
        new[]{"result","finding","hasil","temuan","conclusion","kesimpulan"},
        new[]{"limitation","keterbatasan","batasan"}
    };
    internal static readonly string[] Id = { "Latar belakang","Metode","Temuan","Keterbatasan" };
    internal static readonly string[] En = { "Background","Methods","Findings","Limitations" };

    internal string[] Summary(bool english)
    {
        var result = new string[4];
        int current = -1;
        for (int i = 0; i < Pages.Length; i++)
        {
            foreach (string raw in Pages[i].Split('\n'))
            {
                string line = raw.Trim().TrimStart('#',' ','0','1','2','3','4','5','6','7','8','9','.');
                if (line.Length == 0) continue;
                string lower = line.ToLowerInvariant();
                for (int k = 0; k < Labels.Length; k++)
                {
                    if (!Labels[k].Any(s => lower.StartsWith(s))) continue;
                    current = k;
                    int colon = line.IndexOf(':');
                    if (colon >= 0) line = line[(colon+1)..].Trim();
                    else if (line.Length < 26) line = "";
                    break;
                }
                if (current >= 0 && result[current] == null && line.Length > 0)
                    result[current] = $"[p.{i+1}] "+line[..Math.Min(380,line.Length)];
            }
        }
        return result.Select(s => s ?? (english ? "Section not found" : "Bagian tidak ditemukan")).ToArray();
    }

    internal string Evidence(string query)
    {
        var terms = query.ToLowerInvariant().Split(new[]{' ','?','.',',','!'},StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2 && !new[]{"what","how","apa","the","yang","and","dan","dari","did"}.Contains(w)).Distinct().ToArray();
        if (terms.Length == 0) return "";
        var evidence = new List<(int Rank,int Page,string Text)>();
        for (int i = 0; i < Pages.Length; i++)
        {
            foreach (string raw in Pages[i].Split(new[]{'\n','.','!','?'}))
            {
                string lower = raw.ToLowerInvariant();
                int rank = terms.Count(w => lower.Contains(w));
                if (rank > 0) evidence.Add((rank,i+1,raw.Trim()));
            }
        }
        return string.Join("\n",evidence.OrderByDescending(e => e.Rank).Take(3)
            .Select(e => $"[p.{e.Page}] "+e.Text[..Math.Min(420,e.Text.Length)]));
    }
    internal string Citation(bool bib)
    {
        if (Title.Trim().Length == 0 || Author.Trim().Length == 0 || Year.Length != 4 || !Year.All(char.IsDigit) || Source.Trim().Length == 0)
            throw new FormatException();
        static string Escape(string s) => s.Replace("\\"," ").Replace("{","(").Replace("}",")")
            .Replace("&","\\&").Replace("%","\\%").Replace("_","\\_").Replace("#","\\#").Replace("$","\\$");
        return bib ? "@article{paper"+Year+",\n  author = {"+Escape(Author)+"},\n  title = {"+Escape(Title)+"},\n  year = {"+Year+"},\n  journal = {"+Escape(Source)+"}\n}"
            : $"{Author} ({Year}). {Title}. {Source}.";
    }
}
