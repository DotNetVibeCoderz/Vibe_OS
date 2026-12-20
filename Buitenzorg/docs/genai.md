# Generative AI for apps: local models and cloud APIs

Buitenzorg apps reach generative AI through one library, **`Buitenzorg.AI`** (in
`BZAPP.DLL`). It does not matter whether the model runs on this machine or behind
a cloud API. The shape follows **Microsoft.Extensions.AI**: the same interfaces,
the same message and content types, and a provider is swapped by configuration,
not by code.

| What | Interface | Local (free, offline) | Cloud (paid, needs a key) |
|---|---|---|---|
| Chat / text | `IChatClient` | `LocalChatClient` (GGUF, `/disk/STORIES.GGU`) | `OpenAIChatClient` (Azure OpenAI v1, OpenAI, DeepSeek, any compatible API), `AnthropicChatClient`, `ReplicateChatClient` |
| Text to image | `IImageGenerator` | `LocalImageGenerator` (genart, procedural) | `MaiImageGenerator` (Azure MAI-Image), `ReplicateImageGenerator` (FLUX schnell) |
| Sound | `IAudioGenerator` | `LocalMusicGenerator` (a procedural melody) | `ElevenLabsAudioGenerator` (speech, sound effects, music), `ReplicateMusicGenerator` (MusicGen) |
| Decisions | `IDecisionClient` | -- | `MicrosoftDecisionClient` (yes/no, choice, score with probabilities) |
| Image to text | `ReplicateCaptioner` | -- | BLIP on Replicate |

The local generators for pictures and music are **procedural, not neural
models**. They pick scenes, colours, scales and tempo from the words of the
prompt, so they work offline and cost nothing, but they are not a substitute for
a trained model.

## Using it

```csharp
using Buitenzorg.AI;

// whatever the user configured under Pengaturan > AI
IChatClient chat = AiProviders.CreateChatClient("azure-gpt");
ChatResponse r = chat.GetResponse("Apa itu Kebun Raya Bogor?",
    new ChatOptions { MaxOutputTokens = 300 });
Console.WriteLine(r.Text + "  (" + r.Usage?.OutputTokenCount + " token, " + r.Duration.TotalSeconds + " s)");

// a picture: local pixels or a PNG from the cloud
var gen = (ImageGeneratorBase)AiProviders.CreateImageGenerator("mai");
var img = gen.Generate(new ImageGenerationRequest("rumah kaca tropis saat pagi berkabut"));
byte[] png = img.Contents.OfType<DataContent>().First().Data;

// sound: plays straight through Buitenzorg.Media.MediaPlayer (WAV or MP3)
var voice = (AudioGeneratorBase)AiProviders.CreateAudioGenerator("suara");
var a = voice.Generate("Selamat pagi dari Kebun Raya Bogor.", new AudioGenerationOptions { Kind = AudioKind.Speech });
var player = new Buitenzorg.Media.MediaPlayer();
player.Load(a.Audio.Data, "sapaan"); player.Play();

// decisions with probabilities, not prose
var q = new DecisionQuestion { Name = "mendesak", Kind = DecisionKind.YesNo, Instructions = "Apakah tiket ini mendesak?" };
var d = AiProviders.CreateDecisionClient("keputusan").Decide("Server mati sejak pagi!", new[] { q });
double p = d["mendesak"]!.Value;   // 0..1
```

Every call has a synchronous form (`GetResponse`, `Generate`, `Decide`) and an
`*Async` one. A UI app runs the call on a thread and posts the result back with
`Dispatcher.Post`, as Galeri GenAI does. Errors arrive as `AiException` carrying
the service's own message, for example `HTTP 402: Music API is not available for
free users`.

## Configuration and keys

- **Providers** are listed in `/disk/AIPROV.CFG`, one tab-separated line each:
  name, kind, endpoint, model, label, shared key name, options. Every program may
  read the list; only system programs may change it. Change it in
  **Pengaturan > AI**.
  - Kinds: `openai`, `anthropic`, `replicate-chat`, `replicate-image`,
    `replicate-caption`, `replicate-music`, `mai-image`, `ms-decision`,
    `elevenlabs-speech`, `elevenlabs-sfx`, `elevenlabs-music`.
  - The three local providers (`lokal`, `lokal-gambar`, `lokal-musik`) are always
    present.
  - Options are `key=value;...`: `workspace=` for an Anthropic key that is not
    scoped to a workspace, `voice=` for ElevenLabs.
- **Keys** live in the OS **secret vault** (kernel `vault.rs`, syscall
  `SECRET_OP` 82), never in the config file:
  - **Storage:** `/disk/VAULT.BIN`, encrypted with ChaCha20 and authenticated
    with HMAC-SHA256 (encrypt-then-MAC). The key is `/disk/VAULT.KEY`, 64 random
    bytes from the kernel RNG.
  - **Access:** only system programs may write or delete a secret (Pengaturan is
    one). An app installed as a package can read a secret under `ai/` only with
    the **`ai.cloud`** permission in its manifest; every other name is refused.
    The sandbox refuses both vault files to every package.
  - **Display:** the settings page writes a key from a password box and from then
    on shows it only masked (`********abcd`). The kernel log reports counts,
    never values. Shell `vault` (or `brankas`) lists names with masked values;
    `vault rm NAME` deletes one.
  - **Provisioning a test machine** (QEMU only):
    `-fw_cfg name=opt/buitenzorg/vault,file=FILE`, where the file has lines
    `secret ai/NAME VALUE` and `provider<TAB>...`. It is imported once the
    desktop is up. Keep that file outside the repository.
  - **Limit:** the vault key sits on the same disk as the vault. That protects
    against reading the file on its own (another OS, a copied file), not against
    someone holding the whole disk. A key sealed in a TPM is the next step.

Off the device, the vault is an in-memory dictionary and the provider list is
the simulated file system, so `dotnet X.dll --selftest` works on a PC.

## Galeri GenAI (`mgenai`)

A showcase app: **Start > Kantor > Galeri GenAI**, or the Managed Apps tile.
Every result is drawn as a herbarium *specimen*: a sheet of paper with the
picture, answer, sound or decision mounted on it, and a label saying who made it,
where, how long it took, and a stamp (green **LOKAL - GRATIS** or amber **AWAN -
BERBAYAR**).

| Section | What it does |
|---|---|
| **Gambar** | one prompt to several image generators side by side; clicking a sheet picks it for *Baca gambar* |
| **Obrolan** | one question to several language models: answer, time, tokens |
| **Suara** | speech, sound effect or music; a waveform; click to play |
| **Keputusan** | Microsoft Decision on a message, review or ticket: probability rulers for choice, yes/no and score |
| **Baca gambar** | image to text (BLIP) on a picked picture; local pictures are sent as PNG |

Start-up arguments: `--bagian N` (0-4), `--suara K` (0 speech / 1 effect /
2 music), `--prompt TEXT`, `--semua` (every provider that has a key),
`--jalankan`.

`--selftest` (19 checks, in the boot's Managed list) touches no network.
`--selftest --cloud` also calls every cloud provider that has a key, which costs
money, so it is never run at boot.

Timing on the device (QEMU x86 with TCG emulation): MAI-Image took about 57 s
end to end, because TLS and decoding a 1.8 MB PNG run emulated. The same call
takes 12.5 s from a PC. The local melody takes about 35 s under TCG.

![Galeri GenAI: images](img/genai-gallery-gambar.png)
![Galeri GenAI: chat](img/genai-gallery-obrolan.png)
![Galeri GenAI: sound](img/genai-gallery-suara.png)
![Galeri GenAI: decisions](img/genai-gallery-keputusan.png)

![Pengaturan > AI (dummy keys)](img/settings-ai.png)

## Tested against (2026-12-20)

Results from the PC (dotnet), then from the device.

| Provider | Model | Result |
|---|---|---|
| Azure OpenAI | gpt-5-mini | answer in 3.7 s |
| DeepSeek | deepseek-v4-flash | answer in 0.7 s |
| Anthropic | claude-sonnet-5-5 | answer in 2.0 s (key needs `workspace=`) |
| Replicate | meta-llama-3-8b-instruct | answer in 3.9 s |
| Azure MAI-Image | MAI-Image-2.6-Flash | 1024x1024 PNG in 12.5 s |
| Replicate | flux-schnell | PNG in 8.2 s |
| Replicate | salesforce/blip | caption in 5.0 s |
| Replicate | meta/musicgen | 8 s WAV in 13.4 s |
| ElevenLabs | eleven_multilingual_v2 (speech), sound effects | MP3 in 2.0 / 1.5 s |
| ElevenLabs | music_v1 | refused on a free plan (HTTP 402); the client is there for paid plans |
| Microsoft Decision 1.1 | deployment `MSDecision1` | 3 questions in 1.1 s |

With Microsoft Decision, the request's `model` is the **deployment** name, which
may differ from the model name. `GET {endpoint}/openai/deployments?api-version=2022-12-01`
lists the deployments.
