// Which AI services a Buitenzorg machine may use, and their keys.
//
// - The settings (name, kind, endpoint, model, label) are plain text in
//   /disk/AIPROV.CFG: every program may read it, only system programs write
//   it (Pengaturan > AI).
// - The API keys are in the OS secret vault (kernel vault.rs, syscall
//   SECRET_OP): encrypted on the disk, written only by system programs,
//   handed only to programs with the `ai.cloud` permission, never logged.
//   Settings shows a key masked (********abcd) and never reads it back.
// - Off the device the vault is a dictionary in memory (tests fill it).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Buitenzorg.App;

namespace Buitenzorg.Security
{
    public static class SecretVault
    {
        [DllImport("buitenzorg")] static extern string SecretGet(string name);
        [DllImport("buitenzorg")] static extern string SecretMasked(string name);
        [DllImport("buitenzorg")] static extern string SecretList();
        [DllImport("buitenzorg")] static extern int SecretSet(string name, string value);
        [DllImport("buitenzorg")] static extern int SecretDelete(string name);

        static int _state; // 0 unknown, 1 device, 2 simulated
        static readonly Dictionary<string, string> Sim = new Dictionary<string, string>();

        public static bool IsSimulated
        {
            get
            {
                if (_state == 0)
                {
                    try { SecretList(); _state = 1; }
                    catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _state = 2; }
                }
                return _state == 2;
            }
        }

        /// <summary>The value, or null (missing, or this program may not see it).</summary>
        public static string? Get(string name)
        {
            if (IsSimulated) return Sim.TryGetValue(name, out var v) ? v : null;
            string s = SecretGet(name);
            return s.Length == 0 ? null : s;
        }

        /// <summary>"********abcd" (null when missing) -- what a settings page shows.</summary>
        public static string? Masked(string name)
        {
            if (IsSimulated)
            {
                if (!Sim.TryGetValue(name, out var v)) return null;
                int keep = v.Length > 8 ? 4 : 0;
                return new string('*', Math.Min(v.Length, 12) - keep) + v.Substring(v.Length - keep);
            }
            string s = SecretMasked(name);
            return s.Length == 0 ? null : s;
        }

        public static List<string> Names()
        {
            if (IsSimulated) return Sim.Keys.ToList();
            return SecretList().Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        /// <summary>Store a value (system programs only); false when refused.</summary>
        public static bool Set(string name, string value)
        {
            if (IsSimulated) { Sim[name] = value; return true; }
            return SecretSet(name, value) == 0;
        }

        public static bool Delete(string name)
        {
            if (IsSimulated) return Sim.Remove(name);
            return SecretDelete(name) == 0;
        }
    }
}

namespace Buitenzorg.AI
{
    using Buitenzorg.Security;

    /// <summary>What a provider can do.</summary>
    [Flags]
    public enum AiCapability { None = 0, Chat = 1, Image = 2, Decision = 4, Caption = 8, Audio = 16 }

    /// <summary>One configured AI service.</summary>
    public sealed class AiProvider
    {
        /// <summary>Short id: letters, digits, '-'.</summary>
        public string Name { get; set; } = "";
        /// <summary>lokal, lokal-gambar, openai, anthropic, replicate-chat, replicate-image, replicate-caption, mai-image, ms-decision.</summary>
        public string Kind { get; set; } = "";
        public string Endpoint { get; set; } = "";
        public string Model { get; set; } = "";
        public string Label { get; set; } = "";
        /// <summary>The vault entry with the key (several Replicate providers share one).</summary>
        public string KeyName { get; set; } = "";
        /// <summary>Extra settings as key=value;key=value (anthropic: workspace=ID).</summary>
        public string Options { get; set; } = "";

        public string? Option(string key)
        {
            foreach (var part in Options.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && part.Substring(0, eq).Trim() == key) return part.Substring(eq + 1).Trim();
            }
            return null;
        }

        public bool IsLocal => Kind == "lokal" || Kind == "lokal-gambar" || Kind == "lokal-musik";
        public string SecretName => "ai/" + (KeyName.Length > 0 ? KeyName : Name);
        public bool HasKey => IsLocal || SecretVault.Masked(SecretName) != null;
        public string? MaskedKey => IsLocal ? null : SecretVault.Masked(SecretName);

        public AiCapability Capabilities => Kind switch
        {
            "lokal" or "openai" or "anthropic" or "replicate-chat" => AiCapability.Chat,
            "lokal-gambar" or "replicate-image" or "mai-image" => AiCapability.Image,
            "ms-decision" => AiCapability.Decision,
            "replicate-caption" => AiCapability.Caption,
            "lokal-musik" or "elevenlabs-speech" or "elevenlabs-sfx" or "elevenlabs-music" or "replicate-music" => AiCapability.Audio,
            _ => AiCapability.None,
        };

        /// <summary>Where it runs, for a badge: "di perangkat" or the service's host.</summary>
        /// <summary>Audio providers: what they make.</summary>
        public AudioKind AudioKind => Kind == "elevenlabs-speech" ? AudioKind.Speech : Kind == "elevenlabs-sfx" ? AudioKind.SoundEffect : AudioKind.Music;

        public string Where => IsLocal ? "di perangkat" : Kind.StartsWith("elevenlabs") ? "api.elevenlabs.io" : Kind.StartsWith("replicate") ? "api.replicate.com" : Kind == "anthropic" && Endpoint.Length == 0 ? "api.anthropic.com" : HostOf(Endpoint);

        /// <summary>The service, not the account: an Azure resource name is part of the host
        /// (NAME.openai.azure.com) and should not end up on screen or in screenshots.</summary>
        static string HostOf(string e)
        {
            var u = Buitenzorg.Net.Url.Parse(e);
            if (u == null) return e;
            if (u.Host.EndsWith(".openai.azure.com")) return "Azure OpenAI";
            if (u.Host.EndsWith(".azure.com")) return "Azure AI Foundry";
            return u.Host;
        }

        internal string Line() => string.Join("\t", Name, Kind, Endpoint, Model, Label, KeyName, Options);
        internal static AiProvider? FromLine(string line)
        {
            var f = line.Split('\t');
            if (f.Length < 5 || f[0].Length == 0 || f[0].StartsWith("#")) return null;
            return new AiProvider { Name = f[0], Kind = f[1], Endpoint = f[2], Model = f[3], Label = f[4], KeyName = f.Length > 5 ? f[5] : "", Options = f.Length > 6 ? f[6] : "" };
        }

        public override string ToString() => Label.Length > 0 ? Label : Name;
    }

    /// <summary>The configured AI services and clients for them.</summary>
    public static class AiProviders
    {
        public const string ConfigFile = "/disk/AIPROV.CFG";

        /// <summary>Kinds with a word for people.</summary>
        public static readonly (string Kind, string Text)[] Kinds =
        {
            ("openai", "OpenAI / Azure OpenAI / DeepSeek (chat)"),
            ("anthropic", "Anthropic Claude (chat)"),
            ("replicate-chat", "Replicate: model bahasa"),
            ("replicate-image", "Replicate: teks ke gambar"),
            ("replicate-caption", "Replicate: gambar ke teks"),
            ("mai-image", "Azure MAI-Image (teks ke gambar)"),
            ("ms-decision", "Microsoft Decision (keputusan)"),
            ("elevenlabs-speech", "ElevenLabs: teks ke suara"),
            ("elevenlabs-sfx", "ElevenLabs: efek suara"),
            ("elevenlabs-music", "ElevenLabs: musik"),
            ("replicate-music", "Replicate: musik (MusicGen)"),
        };

        /// <summary>Always there: the on-device model and generator.</summary>
        public static readonly AiProvider LocalChat = new AiProvider { Name = "lokal", Kind = "lokal", Model = "stories260K", Label = "Model lokal (stories)" };
        public static readonly AiProvider LocalImage = new AiProvider { Name = "lokal-gambar", Kind = "lokal-gambar", Model = "genart", Label = "Generator lokal (genart)" };
        public static readonly AiProvider LocalMusic = new AiProvider { Name = "lokal-musik", Kind = "lokal-musik", Model = "melodi", Label = "Musik lokal (melodi)" };

        /// <summary>Every provider: the two local ones, then /disk/AIPROV.CFG in file order.</summary>
        public static List<AiProvider> All()
        {
            var list = new List<AiProvider> { LocalChat, LocalImage, LocalMusic };
            string text = "";
            try { text = Files.ReadAllText(ConfigFile); } catch (Exception) { }
            foreach (var line in text.Split('\n'))
                if (AiProvider.FromLine(line.TrimEnd('\r')) is AiProvider p && list.All(x => x.Name != p.Name)) list.Add(p);
            return list;
        }

        public static List<AiProvider> With(AiCapability cap) => All().Where(p => (p.Capabilities & cap) != 0).ToList();

        public static AiProvider? Find(string name) => All().FirstOrDefault(p => p.Name == name);

        /// <summary>Add or replace a provider in /disk/AIPROV.CFG (system programs).</summary>
        public static bool Save(AiProvider p)
        {
            if (p.IsLocal || !ValidName(p.Name)) return false;
            var keep = All().Where(x => !x.IsLocal && x.Name != p.Name).ToList();
            keep.Add(p);
            return Write(keep);
        }

        public static bool Remove(string name, bool deleteKey = true)
        {
            var p = Find(name);
            if (p == null || p.IsLocal) return false;
            var keep = All().Where(x => !x.IsLocal && x.Name != name).ToList();
            if (deleteKey && keep.All(x => x.SecretName != p.SecretName)) SecretVault.Delete(p.SecretName);
            return Write(keep);
        }

        static bool Write(List<AiProvider> list)
        {
            var sb = new StringBuilder();
            sb.Append("# AI providers (Pengaturan > AI). Keys are in the secret vault, not here.\n");
            foreach (var p in list) sb.Append(p.Line()).Append('\n');
            return Files.WriteAllText(ConfigFile, sb.ToString());
        }

        public static bool ValidName(string n) => n.Length > 0 && n.Length <= 32 && n.All(c => char.IsLetterOrDigit(c) || c == '-');

        /// <summary>Store a provider's key in the vault (system programs).</summary>
        public static bool SetKey(AiProvider p, string key) => !p.IsLocal && key.Trim().Length > 0 && SecretVault.Set(p.SecretName, key.Trim());

        static string Key(AiProvider p) =>
            SecretVault.Get(p.SecretName) ?? throw new AiException("kunci API untuk '" + p + "' belum diisi (Pengaturan > AI), atau program ini tidak punya izin ai.cloud");

        public static IChatClient CreateChatClient(AiProvider p) => p.Kind switch
        {
            "lokal" => new LocalChatClient(),
            "openai" => new OpenAIChatClient(p.Endpoint, Key(p), p.Model, p.Name),
            "anthropic" => new AnthropicChatClient(Key(p), p.Model, p.Endpoint, p.Option("workspace")),
            "replicate-chat" => new ReplicateChatClient(Key(p), p.Model.Length > 0 ? p.Model : "meta/meta-llama-3-8b-instruct"),
            _ => throw new AiException("'" + p + "' bukan model obrolan"),
        };

        public static IImageGenerator CreateImageGenerator(AiProvider p) => p.Kind switch
        {
            "lokal-gambar" => new LocalImageGenerator(),
            "mai-image" => new MaiImageGenerator(p.Endpoint, Key(p), p.Model),
            "replicate-image" => new ReplicateImageGenerator(Key(p), p.Model.Length > 0 ? p.Model : "black-forest-labs/flux-schnell"),
            _ => throw new AiException("'" + p + "' bukan generator gambar"),
        };

        public static IDecisionClient CreateDecisionClient(AiProvider p) => p.Kind == "ms-decision"
            ? new MicrosoftDecisionClient(p.Endpoint, Key(p), p.Model)
            : throw new AiException("'" + p + "' bukan model keputusan");

        public static IAudioGenerator CreateAudioGenerator(AiProvider p) => p.Kind switch
        {
            "lokal-musik" => new LocalMusicGenerator(),
            "elevenlabs-speech" => new ElevenLabsAudioGenerator(Key(p), AudioKind.Speech, p.Model, p.Option("voice")),
            "elevenlabs-sfx" => new ElevenLabsAudioGenerator(Key(p), AudioKind.SoundEffect, p.Model),
            "elevenlabs-music" => new ElevenLabsAudioGenerator(Key(p), AudioKind.Music, p.Model),
            "replicate-music" => new ReplicateMusicGenerator(Key(p), p.Model.Length > 0 ? p.Model : "meta/musicgen"),
            _ => throw new AiException("'" + p + "' bukan generator suara"),
        };

        public static ReplicateCaptioner CreateCaptioner(AiProvider p) => p.Kind == "replicate-caption"
            ? new ReplicateCaptioner(Key(p), p.Model.Length > 0 ? p.Model : "salesforce/blip")
            : throw new AiException("'" + p + "' bukan model gambar-ke-teks");

        public static IChatClient CreateChatClient(string name) => CreateChatClient(Find(name) ?? throw new AiException("penyedia '" + name + "' tidak ada"));
        public static IImageGenerator CreateImageGenerator(string name) => CreateImageGenerator(Find(name) ?? throw new AiException("penyedia '" + name + "' tidak ada"));
    }
}
