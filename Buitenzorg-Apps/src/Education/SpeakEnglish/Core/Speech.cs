using Buitenzorg.AI;
using Buitenzorg.Media;
using Buitenzorg.Security;
using System.Text;

namespace SpeakEnglish;

internal sealed class Speech
{
    internal string Region = "";
    internal string ManualKey = "";
    internal bool Vault;
    internal const string VaultName = "ai/azure-speech";
    internal const int MaxSeconds = 15;
    internal record Result(string Text,double Score,string Word);

    internal static Result Parse(string json)
    {
        var body = Json.Parse(json);
        var text = Json.Str(body,"DisplayText") ?? Json.Str(body,"NBest",0,"Display") ?? "";
        double score = Json.Num(body,-1,"NBest",0,"PronScore");
        if (text.Length == 0 || Json.Str(body,"RecognitionStatus") != "Success" || score > 100) throw new FormatException();
        string weak = "";
        double worst = 80;
        if (Json.At(body,"NBest",0,"Words") is List<object?> words)
        {
            foreach (var item in words)
            {
                double accuracy = Json.Num(item,100,"AccuracyScore");
                if (accuracy < worst) { worst = accuracy; weak = Json.Str(item,"Word") ?? ""; }
            }
        }
        return new Result(text,score,weak);
    }

    internal static byte[] ToWave(byte[] pcm,int count)
    {
        if (count < 12 || count > pcm.Length || count > 192000*MaxSeconds) throw new FormatException();
        // The OS captures 48 kHz stereo PCM16. Average six samples per 16 kHz mono frame.
        var samples = new short[count/12];
        for (int i = 0; i < samples.Length; i++)
        {
            int sum = 0;
            for (int j = i*12; j < i*12+12; j += 2) sum += (short)(pcm[j] | pcm[j+1]<<8);
            samples[i] = (short)(sum/6);
        }
        return Wav.Build(samples,16000);
    }

    internal static string Assessment(string reference) => Convert.ToBase64String(Encoding.UTF8.GetBytes(
        Json.Write(Json.Obj("ReferenceText",reference,"GradingSystem","HundredMark","Granularity","Word","Dimension","Comprehensive"))));

    internal static string Ssml(string text)
    {
        string safe = text.Replace("&","&amp;").Replace("<","&lt;").Replace(">","&gt;");
        return "<speak version='1.0' xml:lang='en-US'><voice name='en-US-JennyNeural'>"+safe+"</voice></speak>";
    }

    byte[] Request(bool read,byte[] data,string extra)
    {
        if (Region.Length is < 3 or > 40 || !Region.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9')) throw new FormatException();
        string key = (Vault ? SecretVault.Get(VaultName) : ManualKey) ?? "";
        if (key.Length == 0 || key.Any(char.IsControl)) throw new InvalidOperationException();
        var client = new Buitenzorg.Net.HttpClient { MaxRedirects = 0, MaxBody = 2*1024*1024, TimeoutMs = 20000 };
        var url = "https://"+Region+(read ? ".tts.speech.microsoft.com/cognitiveservices/v1" :
            ".stt.speech.microsoft.com/speech/recognition/conversation/cognitiveservices/v1?language=en-US&format=detailed");
        var response = client.Send("POST",url,read ? "application/ssml+xml" : "audio/wav; codecs=audio/pcm; samplerate=16000",
            data,"Ocp-Apim-Subscription-Key: "+key+"\r\n"+extra);
        if (!response.Ok) throw new IOException();
        return response.Body;
    }

    internal byte[] Read(string text) => Request(true,Encoding.UTF8.GetBytes(Ssml(text)),
        "X-Microsoft-OutputFormat: riff-16khz-16bit-mono-pcm\r\n");
    internal Result Recognize(byte[] wav,string reference) => Parse(Encoding.UTF8.GetString(Request(false,wav,
        reference == "" ? "" : "Pronunciation-Assessment: "+Assessment(reference)+"\r\n")));
}
