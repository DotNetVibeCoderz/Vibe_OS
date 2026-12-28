using Assist;

internal sealed class Drafts : Desk
{
    static int Main(string[] args) => new Drafts().Start(args);
    protected override string Title => "MailDrafter";
    int kind, tone;
    string recipient = "Rani", sender = "Nia";
    string? topic, purpose, terms, next;
    string Topic => topic ?? T("Lokakarya desain","Design workshop");
    string Purpose => purpose ?? T("Kami mengusulkan sesi praktik untuk tim desain.","We propose a practical session for the design team.");
    string Terms => terms ?? T("Durasi 2 jam untuk 10 peserta.","Two hours for 10 participants.");
    string Next => next ?? T("Mohon konfirmasi jadwal sebelum Jumat.","Please confirm the schedule by Friday.");
    string[] Kinds => new[]{ "Email",T("Surat resmi","Letter"),T("Penawaran","Proposal") };
    string[] Tones => new[]{ "Formal",T("Persuasif","Persuasive"),T("Ringkas","Concise") };
    string Draft()
    {
        string title = kind switch
        {
            0 => T("Subjek","Subject"),
            1 => T("Perihal","Regarding"),
            _ => T("Proposal penawaran","Proposal")
        };
        string hello = tone == 2 ? T("Halo ","Hello ") : T("Yth. ","Dear ");
        string lead = tone switch
        {
            0 => T("Dengan hormat,\n\n","Thank you for your time.\n\n"),
            1 => T("Mari pertimbangkan peluang ini bersama.\n\n","Let’s consider this opportunity together.\n\n"),
            _ => ""
        };
        string details = kind == 2 ? "\n\n"+T("Ruang lingkup dan biaya","Scope and cost")+"\n"+Terms+
            "\n\n"+T("Langkah berikut","Next step")+"\n" : "\n\n"+Terms+"\n\n";
        string close = tone == 2 ? T("Salam","Regards") : T("Hormat saya","Sincerely");
        return $"{title}: {Topic}\n\n{hello}{recipient},\n\n{lead}{Purpose}{details}{Next}\n\n{close},\n{sender}";
    }
    void Ask()
    {
        string prompt = AI.Local ? "Dear "+recipient+", "+Topic : $"Polish the following {Kinds[kind]} in {T("Indonesian","English")} using a {Tones[tone]} tone. Keep every name, figure and date unchanged. No new promises or invented details. Return the draft only.\n"+Draft();
        ReadAll(AI.Local ? "Experimental GGUF" : "AI",AI.Ask(prompt,800));
    }
    protected override void Draw()
    {
        Block(20,77,423,450,P.Panel);
        for (int i = 0; i < 3; i++)
        {
            int n = i;
            Button(39+i*130,95,123,Kinds[i],() => kind = n,kind == i);
            Button(39+i*130,140,123,Tones[i],() => tone = n,tone == i);
        }
        void Row(int y,string label,string value,Action<string> set)
        {
            Button(39,y,123,label,() => Edit(label,value,s =>
            {
                if (string.IsNullOrWhiteSpace(s)) throw new FormatException();
                set(s);
            },false,1200));
            Lines(174,y+7,value,28,1,P.Ink2,13);
        }
        Row(202,T("Penerima","Recipient"),recipient,s => recipient = s);
        Row(250,T("Subjek","Subject"),Topic,s => topic = s);
        Row(298,T("Tujuan","Purpose"),Purpose,s => purpose = s);
        Row(346,T("Rincian","Terms"),Terms,s => terms = s);
        Row(394,T("Tindak lanjut","Next step"),Next,s => next = s);
        Row(442,T("Pengirim","Sender"),sender,s => sender = s);

        Block(457,77,443,450,P.Panel);
        Text(480,99,T("Pratinjau","Preview"),P.Ink,19,true);
        Text(728,105,T("DRAF PRIBADI","PRIVATE DRAFT"),P.Accent,12,true);
        Lines(480,149,Draft(),46,14,P.Ink2,14);
        Button(477,464,185,T("Baca dan salin","Read and copy"),() => ReadAll(Kinds[kind],Draft()),true);
        Button(671,464,208,AI.Local ? "Local GGUF" : T("Kirim draf ke AI","Send draft to AI"),Ask);
    }
    protected override void Verify()
    {
        English = false;
        Check(Draft().StartsWith("Subjek") && Draft().EndsWith(sender),"email");
        kind = 1; Check(Draft().Contains("Perihal"),"letter");
        kind = 2; Check(Draft().Contains("Ruang lingkup"),"proposal");
        int formal = Draft().Length;
        tone = 2; Check(Draft().Length < formal,"concise");
        tone = 1; Check(Draft().Contains("peluang"),"persuasive");
        English = true; Check(Draft().Contains("Scope and cost"),"english");
        topic = "Audit"; terms = "15 seats"; English = false;
        Check(Draft().Contains("15 seats") && Draft().Contains("Audit"),"keep user text");
        Check(AI.Ask("Hello",6).Length > 0,"local");
    }
}
