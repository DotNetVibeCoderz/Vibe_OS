using Buitenzorg.Media;
using System.Text;

namespace MeetingScribe;

internal sealed record Minutes(string[] Decisions,string[] Tasks)
{
    internal static Minutes From(string transcript)
    {
        var decisions = new List<string>();
        var tasks = new List<string>();
        foreach (var raw in transcript.Split(new[]{'\n','.','!','?'}))
        {
            string text = raw.Trim();
            string s = " "+text.ToLowerInvariant()+" ";
            if (new[]{"decided","agreed","decision","sepakat","keputusan","memutuskan"}.Any(w => s.Contains(" "+w)))
                decisions.Add(text);
            if (new[]{"todo","action","tugas","will","akan","deadline","due","tenggat"}.Any(w => s.Contains(" "+w)))
                tasks.Add(text);
        }
        return new(decisions.ToArray(),tasks.ToArray());
    }

    internal string Markdown(bool en,string transcript)
    {
        var sb = new StringBuilder(en ? "# Meeting notes" : "# Notulen rapat");
        sb.AppendLine().AppendLine().AppendLine(en ? "## Decisions" : "## Keputusan");
        foreach (var line in Decisions) sb.AppendLine("- "+line);
        sb.AppendLine().AppendLine(en ? "## Action items" : "## Tindak lanjut");
        foreach (var line in Tasks) sb.AppendLine("- [ ] "+line);
        sb.AppendLine().AppendLine(en ? "## Transcript" : "## Transkrip");
        foreach (var line in transcript.Split('\n')) sb.AppendLine("> "+line);
        return sb.ToString();
    }

    internal static byte[] Audio(byte[] data)
    {
        var info = Wav.Parse(data);
        if (info == null && Compressed.IsMp3(data)) info = Compressed.Decode(data,out data);
        if (info == null || info.Bits != 16 || info.Seconds is < 0.1 or > 55 ||
            info.Rate < 4000 || info.Channels is < 1 or > 2) throw new FormatException();
        var mono = new short[(int)(info.Seconds*16000)];
        for (int i = 0; i < mono.Length; i++)
        {
            int start = info.DataOffset+(int)((long)i*info.Rate/16000)*info.FrameBytes;
            int left = (short)(data[start] | data[start+1]<<8);
            int right = info.Channels == 2 ? (short)(data[start+2] | data[start+3]<<8) : left;
            mono[i] = (short)((left+right)/2);
        }
        return Wav.Build(mono,16000);
    }
}
