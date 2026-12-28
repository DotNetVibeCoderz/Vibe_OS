using Buitenzorg.AI;

namespace Assist;

internal enum Mode { Local, Vault, Manual }

internal sealed class Models
{
    internal Mode Source;
    internal string Provider = "";
    internal string Model = "gpt-4o-mini";
    internal string Endpoint = "https://api.openai.com/v1";
    internal string Key = "";
    internal bool Local => Source == Mode.Local;
    internal static bool IsHttps(string value) => value.StartsWith("https://") &&
        value.Length > 8 && !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || "@?#".Contains(c));

    internal IChatClient Open()
    {
        if (Local) return new LocalChatClient();
        if (Source == Mode.Vault)
        {
            var provider = AiProviders.Find(Provider);
            if (provider == null || provider.IsLocal || !provider.HasKey ||
                (provider.Capabilities & AiCapability.Chat) == 0 ||
                (provider.Endpoint.Length > 0 && !IsHttps(provider.Endpoint))) throw new InvalidOperationException();
            return AiProviders.CreateChatClient(provider);
        }
        if (Key.Length == 0 || Key.Any(char.IsControl) || Model.Length == 0 || !IsHttps(Endpoint))
            throw new InvalidOperationException();
        return new OpenAIChatClient(Endpoint,Key,Model);
    }

    internal string Ask(string prompt,int limit = 240)
    {
        using var client = Open();
        var text = client.GetResponse(prompt,new ChatOptions { MaxOutputTokens = Local ? Math.Min(limit,40) : limit }).Text.Trim();
        if (text.Length == 0) throw new InvalidOperationException();
        return text;
    }
}
