namespace SpeakEnglish;

internal record Lesson(string Id,string En,string Question,string Example,string FollowUp,string Tip);

internal static class Coach
{
    internal static readonly Lesson[] Lessons =
    {
        new("Wawancara","Interview","What makes you a good teammate?",
            "I listen carefully and help my team solve problems.","Can you give me a recent example?","Stress TEAM and HELP."),
        new("Pekerjaan","Work","What did you finish yesterday?",
            "I finished the report and shared it with my manager.","What will you do next?","Finish the final sound in shared."),
        new("Perjalanan","Travel","How can I help you with your flight?",
            "I would like to book a window seat.","When would you like to fly?","Link would and like."),
        new("IELTS","IELTS","How has your hometown changed?",
            "The city has grown because more people work here.","How has this affected local transport?","Pause briefly before because.")
    };
    static readonly (string From,string To)[] Fixes =
    {
        ("i is","I am"), ("i has","I have"), ("i am agree","I agree"), ("i likes","I like"),
        ("she have","she has"), ("he have","he has"), ("we was","we were"), ("they is","they are"),
        ("i didn't went","I didn't go"), ("i want book","I want to book"), ("i work yesterday","I worked yesterday"),
        ("i finish yesterday","I finished yesterday"), ("i goed","I went"), ("i can to","I can")
    };
    internal static string Correct(string input)
    {
        string line = " "+input.Trim()+" ";
        foreach (var pair in Fixes)
        {
            int start = line.IndexOf(" "+pair.From,StringComparison.OrdinalIgnoreCase);
            if (start < 0) continue;
            int end = start+1+pair.From.Length;
            if (!char.IsLetter(line[end])) line = line[..(start+1)]+pair.To+line[end..];
        }
        string s = line.Trim();
        if (s.Length == 0) throw new FormatException();
        return char.ToUpperInvariant(s[0])+s[1..]+(".!?".Contains(s[^1]) ? "" : ".");
    }

    internal static string Prompt(Lesson lesson,string question,string input)
        => $"English {lesson.En} practice. Question: {question} Learner: {input}\nGive a correction, one short reason and one follow-up in English. Suggest a tentative CEFR band A1-C2 only with enough evidence.";
}
