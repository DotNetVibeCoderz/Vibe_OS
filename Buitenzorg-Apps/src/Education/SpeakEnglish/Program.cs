using Assist;
using Buitenzorg.UI;
using Buitenzorg.Media;
using SpeakEnglish;

internal sealed class Practice : Desk
{
    static int Main(string[] args) => new Practice().Start(args);
    protected override string Title => "SpeakEnglish";
    readonly Recorder mic = new();
    readonly MediaPlayer sound = new();
    readonly DispatcherTimer clock = new(100);
    readonly Speech speech = new();
    readonly byte[] part = new byte[38400];
    readonly byte[] pcm = new byte[192000*Speech.MaxSeconds];
    int scenario, count, level;
    string answer = "", correction = "", feedback = "", pronunciation = "", previous = "";
    bool followUp;
    Lesson Lesson => Coach.Lessons[scenario];
    string Question => followUp ? Lesson.FollowUp : Lesson.Question;
    protected override void Init()
    {
        clock.Tick += Pump;
        clock.Start();
    }
    protected override void Finish()
    {
        mic.Stop(); sound.Stop(); clock.Stop();
    }
    void Pump()
    {
        if (mic.Recording)
        {
            int n = Math.Min(pcm.Length-count,mic.Read(part));
            Array.Copy(part,0,pcm,count,n);
            level = Recorder.Level(part,n);
            count += n;
            if (count >= pcm.Length) mic.Stop();
            InvalidateVisual();
        }
        if (sound.State == PlayState.Playing) sound.Pump();
    }

    void Reset(int n,bool next)
    {
        mic.Stop(); sound.Stop();
        scenario = n; followUp = next;
        previous = next ? answer : "";
        answer = correction = feedback = pronunciation = "";
        count = level = 0;
    }
    void Reply(string text)
    {
        if (text.Length > 500) throw new FormatException();
        pronunciation = "";
        correction = Coach.Correct(text);
        answer = text;
        feedback = "";
    }
    void Ask()
    {
        if (answer.Length == 0) throw new FormatException();
        var prompt = AI.Local ? "In English: "+answer : Coach.Prompt(Lesson,Question,answer);
        string output = AI.Ask(prompt,120);
        feedback = (AI.Local ? "GGUF / "+T("eksperimen","experimental") : "AI")+"   "+output;
    }
    void Review()
    {
        if (answer == "") { Notice = T("Ketik jawaban dulu.","Enter an answer first."); return; }
        ReadAll(T("Ulasan","Review"),Question+"\n\n"+answer+"\n\n"+correction+"\n\n"+feedback+"\n\n"+pronunciation);
    }
    void Record()
    {
        if (mic.Recording) { mic.Stop(); return; }
        sound.Stop();
        if (!mic.Start()) { Notice = T("Mikrofon tidak tersedia. Gunakan teks.","Microphone unavailable. Use text."); return; }
        count = level = 0; pronunciation = "";
    }
    byte[] Clip()
    {
        mic.Stop();
        if (count < 19200) throw new FormatException();
        return Speech.ToWave(pcm,count);
    }
    void Play(byte[] wav)
    {
        if (!sound.Load(wav,"English")) throw new FormatException();
        sound.Play();
    }
    void Listen()
    {
        mic.Stop();
        Play(speech.Read(correction.Length == 0 ? Lesson.Example : correction));
    }
    void Analyze(bool readExample)
    {
        var result = speech.Recognize(Clip(),readExample ? Lesson.Example : "");
        Reply(result.Text);
        pronunciation = result.Score < 0 ? "STT" : $"{result.Score:F0}/100";
        if (result.Word.Length > 0) pronunciation += "  /  "+result.Word;
    }

    protected override void Draw()
    {
        Block(20,76,203,451,P.Panel);
        Text(40,98,T("Skenario","Scenarios"),P.Ink,17,true);
        for (int i = 0; i < Coach.Lessons.Length; i++)
        {
            int n = i;
            var item = Coach.Lessons[i];
            Button(36,142+48*i,171,T(item.Id,item.En),() => Reset(n,false),n == scenario,39);
        }
        Text(38,373,T("Latihan suara","Voice practice"),P.Accent,14,true);
        Lines(38,401,T("Baca kalimat contoh lalu pilih Nilai untuk memeriksa pelafalan.","Read the example aloud and choose Score to review pronunciation."),22,6,P.Ink2,13);

        Block(238,76,662,150,P.Panel);
        Text(260,93,followUp ? "02  /  FOLLOW-UP" : "01  /  "+Lesson.En.ToUpperInvariant(),P.Accent,12,true);
        Text(260,118,Question,P.Ink,21,true);
        Text(260,156,followUp ? previous[..Math.Min(previous.Length,62)] : Lesson.Example,P.Ink2,15);
        Text(260,186,followUp ? T("Jelaskan dengan detail.","Add a specific detail.") : Lesson.Tip,P.Gold,13,true);
        Button(714,178,162,followUp ? T("Mulai lagi","Restart") : T("Pertanyaan lanjut","Follow-up"),() => Reset(scenario,!followUp));

        Block(238,238,662,156,P.Panel);
        Button(258,254,147,T("Ketik jawaban","Type answer"),() => Edit("Your answer",answer,Reply,false,500),true);
        Button(414,254,112,T("Contoh","Example"),() => Reply(Lesson.Example));
        Button(535,254,163,AI.Local ? "Local GGUF" : T("Kirim ke AI","Send to AI"),Ask);
        Button(707,254,170,T("Lihat ulasan","Full review"),Review);
        if (answer.Length == 0) Text(262,311,T("Ketik kalimat untuk melihat koreksi dasar secara lokal.","Type a sentence for a basic offline correction."),P.Ink2);
        else
        {
            Lines(262,300,answer,72,1,P.Ink2);
            Lines(262,323,correction,72,1,P.Accent);
            Lines(262,346,feedback.Length == 0 ? Lesson.FollowUp : feedback,76,2,P.Ink,13);
        }

        Block(238,405,662,122,P.Panel);
        Button(258,418,109,mic.Recording ? "Stop" : T("Rekam","Record"),Record,mic.Recording);
        Button(376,418,111,T("Putar","Replay"),() => Play(Clip()));
        Text(502,425,$"{count/192000.0:F1} / 15 s",P.Ink2);
        Block(610,429,246,9,P.Line);
        if (level > 0) Block(610,429,Math.Max(1,246*level/100),9,P.Cyan);
        if (speech.Region.Length == 0)
            Text(260,475,T("Atur Azure Speech untuk transkripsi, pelafalan dan suara contoh.","Set up Azure Speech for transcripts, scoring and spoken examples."),P.Ink2);
        else
        {
            Text(260,468,"AZURE",P.Gold,12,true);
            Button(328,461,117,T("Kirim suara","Send voice"),() => Analyze(false));
            if (!followUp) Button(453,461,105,T("Kirim + nilai","Send + score"),() => Analyze(true));
            Button(566,461,111,T("Baca teks","Read text"),Listen);
            Text(688,469,pronunciation[..Math.Min(22,pronunciation.Length)],P.Accent,13,true);
            Text(260,501,T("Tombol Azure mengirim suara atau teks ke layanan awan.","Azure actions send audio or text to the cloud."),P.Gold,12);
        }
    }

    protected override void ExtraSettings()
    {
        Block(20,310,880,176,P.Panel);
        Text(42,331,"Azure Speech   /   en-US",P.Ink,18,true);
        Button(42,374,189,speech.Region == "" ? "Region" : speech.Region,() => Edit("Region",speech.Region,s => speech.Region = s,false,24));
        Button(241,374,183,T("Brankas OS","OS vault"),() => speech.Vault = true,speech.Vault);
        Button(434,374,158,speech.ManualKey == "" ? "API key" : "API key  ****",() => Edit("Azure Speech","",s =>
            { speech.Vault = false; speech.ManualKey = s; },true,256),!speech.Vault);
        Text(42,432,T("Nama rahasia","Secret name")+"   /   "+Speech.VaultName,P.Ink2);
        Text(42,455,T("Kosongkan region untuk menonaktifkan suara awan.","Clear the region to disable cloud speech."),P.Ink2);
    }

    protected override void Verify()
    {
        Check(Coach.Correct("i is ready") == "I am ready.","verb");
        Check(Coach.Correct("I island hop") == "I island hop.","word boundary");
        Check(Coach.Correct("I can to help") == "I can help.","modal");
        Reply("i want book a seat");
        Check(correction == "I want to book a seat.","infinitive");
        Reset(2,true); Check(previous != "" && answer == "" && Question == Lesson.FollowUp,"turn");
        Reset(2,false); Check(previous == "" && count == 0,"reset");
        var info = Wav.Parse(Speech.ToWave(new byte[19200],19200));
        Check(info != null && info.Rate == 16000 && info.Channels == 1 && info.DataLength == 3200,"pcm");
        Check(Speech.Ssml("A < B & C").Contains("A &lt; B &amp; C"),"escape");
        Check(Speech.Assessment("Test").Length > 32,"assessment");
        var score = Speech.Parse("{\"RecognitionStatus\":\"Success\",\"DisplayText\":\"I can.\",\"NBest\":[{\"PronScore\":72,\"Words\":[{\"Word\":\"can\",\"AccuracyScore\":60}]}]}");
        Check(score.Word == "can" && score.Score == 72,"score");
        bool invalid = false;
        try { Speech.Parse("{}"); } catch (FormatException) { invalid = true; }
        Check(invalid,"missing transcript");
        Check(AI.Ask("Once upon a time",6).Length > 0,"local generation");
        Reply("I can help"); Review(); InvalidateVisual(); W.RenderFrame();
        Check(W.LastFrameOps > 20,"review");
    }
}
