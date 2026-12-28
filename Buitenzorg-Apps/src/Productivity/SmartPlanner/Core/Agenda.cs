using System.Text;

namespace SmartPlanner;

internal sealed record Slot(DateTime Start,DateTime End,string Task);
internal static class Agenda
{
    internal static List<Slot> Plan(DateTime start,string tasks,int focus,int pause)
    {
        if (focus is < 5 or > 120 || pause is < 0 or > 60) throw new FormatException();
        var events = new List<Slot>();
        foreach (string entry in tasks.Split(';',StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = entry.LastIndexOf(':');
            if (colon < 1 || !int.TryParse(entry[(colon+1)..],out int remaining) || remaining is < 1 or > 720) throw new FormatException();
            string name = entry[..colon].Trim();
            if (name.Length is 0 or > 60 || name.Any(char.IsControl)) throw new FormatException();
            while (remaining > 0)
            {
                int duration = Math.Min(focus,remaining);
                if (events.Count >= 120) throw new FormatException();
                events.Add(new(start,start.AddMinutes(duration),name));
                remaining -= duration;
                start = start.AddMinutes(duration+pause);
            }
        }
        if (events.Count == 0) throw new FormatException();
        return events;
    }
    internal static string Calendar(IEnumerable<Slot> events)
    {
        var sb = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Buitenzorg//SmartPlanner//EN\r\n");
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
        foreach (var item in events)
        {
            sb.Append("BEGIN:VEVENT\r\nUID:").Append(Guid.NewGuid().ToString("N")).Append("@smartplanner\r\n")
                .Append("DTSTAMP:").Append(stamp).Append("\r\nDTSTART:").Append(item.Start.ToString("yyyyMMdd'T'HHmmss"))
                .Append("\r\nDTEND:").Append(item.End.ToString("yyyyMMdd'T'HHmmss")).Append("\r\n");
            string summary = "SUMMARY:"+item.Task.Replace("\\","\\\\").Replace(",","\\,").Replace(";","\\;");
            int used = 0;
            foreach (var c in summary)
            {
                int bytes = c <= 127 ? 1 : c <= 2047 ? 2 : char.IsLowSurrogate(c) ? 0 : char.IsHighSurrogate(c) ? 4 : 3;
                if (used+bytes > 75) { sb.Append("\r\n "); used = 1; }
                sb.Append(c); used += bytes;
            }
            sb.Append("\r\nEND:VEVENT\r\n");
        }
        return sb.Append("END:VCALENDAR\r\n").ToString();
    }
}
