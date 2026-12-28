using Buitenzorg.App;

namespace SecondBrain;

internal sealed record Note(string Path,string Text)
{
    internal string Name => Path.Split('/').Last();
    internal readonly HashSet<string> Terms = Library.Terms(Path.Split('/').Last()+" "+Text);
}

internal static class Library
{
    static string Root(string w) => w switch
    {
        "plants" or "tanaman" or "pohon" or "plant" => "plant",
        "garden" or "gardening" or "kebun" or "taman" => "garden",
        "air" or "irigasi" or "water" or "watering" or "irrigation" or "siram" => "water",
        "cost" or "budget" or "biaya" or "anggaran" => "budget",
        "meeting" or "minutes" or "rapat" or "notulen" => "meeting",
        "task" or "tasks" or "tugas" or "todo" => "task",
        "learning" or "study" or "belajar" or "pelajaran" => "study",
        "report" or "laporan" => "report",
        _ => w
    };
    internal static HashSet<string> Terms(string text)
    {
        var set = new HashSet<string>();
        foreach (var word in text.ToLowerInvariant().Split(new[]{' ','\n','\r','\t','/','.',',',':','?',';','-','_','!','#','(',')'}))
            if (word.Length > 2 && word is not ("the" or "txt" or "disk" or "docs" or "and" or "dan" or "yang" or "untuk" or "ini" or "with"))
                set.Add(Root(word));
        return set;
    }
    internal static List<Note> Load(string folder)
    {
        if (!folder.StartsWith("/disk/") || folder.Contains("..") || folder.TrimEnd('/') == "/disk") throw new FormatException();
        var result = new List<Note>();
        int remaining = 512000, visited = 0;
        void Visit(string path,int level)
        {
            if (level > 6 || ++visited > 128) return;
            foreach (var file in Files.List(path))
            {
                if (result.Count >= 100 || remaining <= 0) return;
                string name = file.Name.ToLowerInvariant();
                if (name.StartsWith('.') || name is "appdata" or "apps" or "system") continue;
                if (file.IsDirectory) { Visit(file.Path,level+1); continue; }
                if (!name.EndsWith(".md") && !name.EndsWith(".txt")) continue;
                long size = Files.Size(file.Path);
                if (size is <= 0 or > 64000 || size > remaining) continue;
                string text = Files.ReadAllText(file.Path) ?? "";
                if (text.Trim().Length > 0) result.Add(new(file.Path,text));
                remaining -= (int)size;
            }
        }
        Visit(folder,0);
        return result;
    }

    internal static List<Note> Find(List<Note> notes,string query)
    {
        var words = Terms(query);
        if (words.Count == 0) return query.Trim() == "" ? notes.ToList() : new();
        return notes.Select(n => (Doc:n,Score:n.Terms.Count(words.Contains)/Math.Sqrt(n.Terms.Count+1)))
            .Where(t => t.Score > 0).OrderByDescending(t => t.Score).Select(t => t.Doc).ToList();
    }
    internal static string Passage(Note note,string query)
    {
        var words = Terms(query);
        string best = note.Text.Split('\n').OrderByDescending(line => Terms(line).Count(words.Contains)).First();
        return best[..Math.Min(320,best.Length)];
    }
    internal static string Context(List<Note> matches,string query) => string.Join("\n\n",matches.Take(4)
        .Select(n => $"[{n.Name}] "+Passage(n,query)));
}
