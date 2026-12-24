using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net.WebSockets;
using System.Numerics;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

/// <summary>
/// Synthesizes natural human-sounding neural speech via Microsoft Edge Read Aloud Neural TTS
/// over WebSocket (zero NuGet dependencies, v2 Sec-MS-GEC DRM + automatic clock-skew sync)
/// and caches MP3 audio to data/voice-cache/{sha256}.mp3 for instant offline replay.
/// </summary>
public sealed class VoiceTtsService
{
    private const string TrustedClientToken = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";
    private const string ChromiumFullVersion = "143.0.3650.75";
    private const string ChromiumMajorVersion = "143";
    private const string SecMsGecVersion = $"2-{ChromiumFullVersion}";
    private const string EdgeOrigin = "chrome-extension://jdiccldimpdaibmpdkjnbmckianbfold";
    private const string EdgeUserAgent =
        $"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/{ChromiumMajorVersion}.0.0.0 Safari/537.36 Edg/{ChromiumMajorVersion}.0.0.0";
    private const string OutputFormat = "audio-24khz-48kbitrate-mono-mp3";
    private const long WinEpochSeconds = 11644473600L;

    private static readonly IReadOnlyList<VoiceOptionDto> AvailableVoices = new List<VoiceOptionDto>
    {
        new()
        {
            Id = "de-DE-KatjaNeural",
            Label = "Katja (Natural DE)",
            Language = "de",
            Gender = "Female",
            IsDefault = true
        },
        new()
        {
            Id = "de-DE-ConradNeural",
            Label = "Conrad (Natural DE)",
            Language = "de",
            Gender = "Male",
            IsDefault = false
        },
        new()
        {
            Id = "en-US-AriaNeural",
            Label = "Aria (Natural EN)",
            Language = "en",
            Gender = "Female",
            IsDefault = true
        },
        new()
        {
            Id = "en-US-GuyNeural",
            Label = "Guy (Natural EN)",
            Language = "en",
            Gender = "Male",
            IsDefault = false
        }
    };

    private static readonly HttpClient SkewHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(4)
    };
    private const int MaxAudioBytes = 5 * 1024 * 1024;
    private static long _clockSkewSeconds;

    private readonly ConfigStore _store;
    private readonly string _cacheDir;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _synthesisLocks = new(StringComparer.Ordinal);

    public VoiceTtsService(ConfigStore store)
    {
        _store = store;
        _cacheDir = Path.Combine(_store.DataDirectory, "voice-cache");
        try
        {
            Directory.CreateDirectory(_cacheDir);
        }
        catch
        {
            // Ignore directory initialization errors; synthesis degrades cleanly
        }
    }

    public IReadOnlyList<VoiceOptionDto> GetAvailableVoices() => AvailableVoices;

    public string ResolveVoice(string? lang, string? voice)
    {
        var requestedVoice = (voice ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(requestedVoice))
        {
            var exact = AvailableVoices.FirstOrDefault(v =>
                string.Equals(v.Id, requestedVoice, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
                return exact.Id;

            var lower = requestedVoice.ToLowerInvariant();
            if (lower.Contains("katja")) return "de-DE-KatjaNeural";
            if (lower.Contains("conrad")) return "de-DE-ConradNeural";
            if (lower.Contains("aria")) return "en-US-AriaNeural";
            if (lower.Contains("guy")) return "en-US-GuyNeural";

            if (requestedVoice.EndsWith("Neural", StringComparison.OrdinalIgnoreCase) &&
                requestedVoice.Contains('-') &&
                requestedVoice.Length <= 64 &&
                requestedVoice.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            {
                return requestedVoice;
            }
        }

        var settings = _store.GetSettings();
        var effectiveLang = string.IsNullOrWhiteSpace(lang) ? settings.Language : lang;
        bool isDe = (effectiveLang ?? "de").Trim().StartsWith("de", StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(settings.PreferredVoice))
        {
            var pref = AvailableVoices.FirstOrDefault(v =>
                string.Equals(v.Id, settings.PreferredVoice, StringComparison.OrdinalIgnoreCase));
            if (pref is not null &&
                ((isDe && pref.Language == "de") || (!isDe && pref.Language == "en")))
            {
                return pref.Id;
            }
        }

        return isDe ? "de-DE-KatjaNeural" : "en-US-AriaNeural";
    }

    public async Task<byte[]?> SynthesizeAsync(
        string text,
        string? lang = null,
        string? voice = null,
        CancellationToken ct = default)
    {
        var cleaned = NormalizeSpeechText(text);
        if (string.IsNullOrWhiteSpace(cleaned))
            return null;

        var resolvedVoice = ResolveVoice(lang, voice);
        var xmlLang = ExtractXmlLang(resolvedVoice);
        var cacheKey = ComputeCacheHash($"{resolvedVoice}|{OutputFormat}|{cleaned}");
        var cachePath = Path.Combine(_cacheDir, $"{cacheKey}.mp3");

        // Fast path: serve from disk cache immediately (instant offline replay)
        if (TryReadCachedFile(cachePath, out var cachedBytes))
            return cachedBytes;

        var gate = _synthesisLocks.GetOrAdd(cacheKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (TryReadCachedFile(cachePath, out cachedBytes))
                return cachedBytes;

            byte[]? audio = null;
            try
            {
                audio = await SynthesizeViaEdgeWebSocketAsync(cleaned, resolvedVoice, xmlLang, ct);
            }
            catch (WebSocketException ex) when (ex.Message.Contains("403", StringComparison.Ordinal))
            {
                // Adjust clock skew from Bing server Date header and retry once
                await SyncClockSkewAsync(ct);
                audio = await SynthesizeViaEdgeWebSocketAsync(cleaned, resolvedVoice, xmlLang, ct);
            }

            if (audio is { Length: > 128 })
            {
                TryWriteCachedFile(cachePath, audio);
                return audio;
            }

            return null;
        }
        catch
        {
            return null;
        }
        finally
        {
            gate.Release();
            if (_synthesisLocks.Count > 128 && gate.CurrentCount == 1)
            {
                _synthesisLocks.TryRemove(new KeyValuePair<string, SemaphoreSlim>(cacheKey, gate));
            }
        }
    }

    private static async Task SyncClockSkewAsync(CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get,
                "https://speech.platform.bing.com/consumer/speech/synthesize/readaloud/edge/v1");
            using var resp = await SkewHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (resp.Headers.Date.HasValue)
            {
                long skew = (long)Math.Round((resp.Headers.Date.Value - DateTimeOffset.UtcNow).TotalSeconds);
                Interlocked.Exchange(ref _clockSkewSeconds, skew);
            }
        }
        catch
        {
            // Ignore skew sync failures
        }
    }

    private static async Task<byte[]?> SynthesizeViaEdgeWebSocketAsync(
        string text,
        string voiceName,
        string xmlLang,
        CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
        var token = timeoutCts.Token;

        var connectionId = Guid.NewGuid().ToString("N");
        var muid = Guid.NewGuid().ToString("N").ToUpperInvariant();
        var skew = Interlocked.Read(ref _clockSkewSeconds);
        var secMsGec = GenerateSecMsGecV2(DateTimeOffset.UtcNow.ToUnixTimeSeconds() + skew);

        var uri = new Uri(
            $"wss://speech.platform.bing.com/consumer/speech/synthesize/readaloud/edge/v1" +
            $"?TrustedClientToken={TrustedClientToken}" +
            $"&ConnectionId={connectionId}" +
            $"&Sec-MS-GEC={secMsGec}" +
            $"&Sec-MS-GEC-Version={SecMsGecVersion}");

        using var ws = new ClientWebSocket();
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        ws.Options.SetRequestHeader("Origin", EdgeOrigin);
        ws.Options.SetRequestHeader("User-Agent", EdgeUserAgent);
        ws.Options.SetRequestHeader("Pragma", "no-cache");
        ws.Options.SetRequestHeader("Cache-Control", "no-cache");
        ws.Options.SetRequestHeader("Accept-Language", "en-US,en;q=0.9");
        ws.Options.SetRequestHeader("Cookie", $"muid={muid};");

        await ws.ConnectAsync(uri, token);

        var jsTimestamp = DateTime.UtcNow.AddSeconds(skew)
            .ToString("ddd MMM dd yyyy HH:mm:ss 'GMT+0000 (Coordinated Universal Time)'", CultureInfo.InvariantCulture);

        // 1. Send speech.config
        var configPayload =
            $"X-Timestamp:{jsTimestamp}\r\n" +
            "Content-Type:application/json; charset=utf-8\r\n" +
            "Path:speech.config\r\n\r\n" +
            $"{{\"context\":{{\"synthesis\":{{\"audio\":{{\"metadataoptions\":{{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"}},\"outputFormat\":\"{OutputFormat}\"}}}}}}}}\r\n";

        await SendTextAsync(ws, configPayload, token);

        // 2. Send SSML request
        var requestId = Guid.NewGuid().ToString("N");
        var escapedText = SecurityElement.Escape(text) ?? text;
        var ssmlBody =
            $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='{xmlLang}'>" +
            $"<voice name='{voiceName}'>" +
            $"<prosody pitch='+0Hz' rate='+0%' volume='+0%'>{escapedText}</prosody>" +
            "</voice></speak>";

        var ssmlPayload =
            $"X-RequestId:{requestId}\r\n" +
            "Content-Type:application/ssml+xml\r\n" +
            $"X-Timestamp:{jsTimestamp}\r\n" +
            "Path:ssml\r\n\r\n" +
            ssmlBody;

        await SendTextAsync(ws, ssmlPayload, token);

        // 3. Receive audio chunks until Path:turn.end
        using var audioOut = new MemoryStream();
        using var frameBuffer = new MemoryStream();
        var chunk = new byte[16384];

        while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
        {
            frameBuffer.SetLength(0);
            WebSocketReceiveResult result;

            do
            {
                result = await ws.ReceiveAsync(new ArraySegment<byte>(chunk), token);
                if (result.MessageType == WebSocketMessageType.Close)
                    break;
                if (result.Count > 0)
                    frameBuffer.Write(chunk, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close)
                break;

            if (result.MessageType == WebSocketMessageType.Text)
            {
                var msgText = Encoding.UTF8.GetString(frameBuffer.GetBuffer(), 0, (int)frameBuffer.Length);
                if (msgText.Contains("Path:turn.end", StringComparison.OrdinalIgnoreCase))
                    break;
            }
            else if (result.MessageType == WebSocketMessageType.Binary)
            {
                var len = (int)frameBuffer.Length;
                if (len < 2) continue;

                var buf = frameBuffer.GetBuffer();
                int headerLen = (buf[0] << 8) | buf[1];
                int payloadOffset = 2 + headerLen;
                if (payloadOffset > len) continue;

                var headerStr = Encoding.UTF8.GetString(buf, 2, headerLen);
                if (headerStr.Contains("Path:audio", StringComparison.OrdinalIgnoreCase))
                {
                    int audioLen = len - payloadOffset;
                    if (audioLen > 0)
                    {
                        if (audioOut.Length + audioLen > MaxAudioBytes)
                            break;
                        audioOut.Write(buf, payloadOffset, audioLen);
                    }
                }
            }
        }

        try
        {
            if (ws.State == WebSocketState.Open)
            {
                using var closeCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", closeCts.Token);
            }
        }
        catch
        {
            // Ignore graceful close errors
        }

        return audioOut.Length > 0 ? audioOut.ToArray() : null;
    }

    private static Task SendTextAsync(ClientWebSocket ws, string payload, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(payload);
        return ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, endOfMessage: true, ct);
    }

    // ==================== EDGE READ ALOUD DRM v2 (Sec-MS-GEC) ====================

    private static readonly uint[] Sha256Initial =
    {
        0x6A09E667, 0xBB67AE85, 0x3C6EF372, 0xA54FF53A,
        0x510E527F, 0x9B05688C, 0x1F83D9AB, 0x5BE0CD19
    };

    private static readonly uint[] Sha256State =
    {
        0xFD9FBEA2, 0x91243CE7, 0xBE499094, 0xCD2E1E0A,
        0x6C006F49, 0x04BD35AB, 0xFEB0A7E4, 0x03EFFBD2
    };

    private static readonly uint[] Sha256Schedule =
    {
        0xEB24BF9E, 0x1558691F, 0xA0C09EE2, 0x0CFA32BA,
        0xA622EE8C, 0xD1DD9491, 0xC0DD25A0, 0xF9E70AB6,
        0xF0C31573, 0x7058CE4E, 0x7188E606, 0x00E5AB33,
        0xD258B060, 0x72766564
    };

    private static readonly uint[] Sha256RoundConstants =
    {
        0x428A2F98, 0x71374491, 0xB5C0FBCF, 0xE9B5DBA5, 0x3956C25B, 0x59F111F1, 0x923F82A4, 0xAB1C5ED5,
        0xD807AA98, 0x12835B01, 0x243185BE, 0x550C7DC3, 0x72BE5D74, 0x80DEB1FE, 0x9BDC06A7, 0xC19BF174,
        0xE49B69C1, 0xEFBE4786, 0x0FC19DC6, 0x240CA1CC, 0x2DE92C6F, 0x4A7484AA, 0x5CB0A9DC, 0x76F988DA,
        0x983E5152, 0xA831C66D, 0xB00327C8, 0xBF597FC7, 0xC6E00BF3, 0xD5A79147, 0x06CA6351, 0x14292967,
        0x27B70A85, 0x2E1B2138, 0x4D2C6DFC, 0x53380D13, 0x650A7354, 0x766A0ABB, 0x81C2C92E, 0x92722C85,
        0xA2BFE8A1, 0xA81A664B, 0xC24B8B70, 0xC76C51A3, 0xD192E819, 0xD6990624, 0xF40E3585, 0x106AA070,
        0x19A4C116, 0x1E376C08, 0x2748774C, 0x34B0BCB5, 0x391C0CB3, 0x4ED8AA4A, 0x5B9CCA4F, 0x682E6FF3,
        0x748F82EE, 0x78A5636F, 0x84C87814, 0x8CC70208, 0x90BEFFFA, 0xA4506CEB, 0xBEF9A3F7, 0xC67178F2
    };

    private const uint Sha256Adjustment = 0xC9DC06A7;
    private const uint Sha256Sigma0Adjustment = 0x059C0B80;
    private const uint Sha256Sigma1Adjustment = 0x000B92C0;

    private static readonly (uint Coeff, uint Offset)[] Cs64Coefficients =
    {
        (0xE82E91B1, 0xB32700D0), (0x44DE24C6, 0x88DFF51D), (0x3BEB65BC, 0x29514038),
        (0xC89C5933, 0xB328CBDF), (0x8D1EC211, 0xD405B4D5), (0x314EF5D5, 0x26E55F3C),
        (0xE92491B1, 0x607801C6), (0xF0A5B9D5, 0x82B2C1FB), (0x06064CF3, 0xFA51A3DA),
        (0xDA79FA60, 0x207CC464), (0xBED20560, 0x3C3C74F3), (0x89F9C9F8, 0xD2D14B61),
        (0x35FA38C6, 0xBB04A2C1), (0xCB49E3C6, 0xC5626167)
    };

    private const uint Cs64Factor = 0x82893933;
    private const uint Cs64Adjustment0 = 0xF2F90B1A;
    private const uint Cs64Adjustment1 = 0x0B1A0000;

    public static string GenerateSecMsGecV2(long? unixSecondsOverride = null)
    {
        long unixSeconds = unixSecondsOverride ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long winSeconds = unixSeconds + WinEpochSeconds;
        winSeconds -= winSeconds % 300L;
        long ticks100Ns = winSeconds * 10_000_000L;

        var data = Encoding.ASCII.GetBytes($"{ticks100Ns}{TrustedClientToken}");
        var digest = ComputeDrmSha256(data);
        var (cs0, cs1) = ComputeCs64(data, digest);

        Span<byte> csBytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(csBytes[..4], cs0);
        BinaryPrimitives.WriteUInt32LittleEndian(csBytes[4..], cs1);

        return $"{Convert.ToHexString(csBytes)}-{Convert.ToHexString(digest)}";
    }

    private static uint Sigma0(uint v) =>
        BitOperations.RotateRight(v, 7) ^ BitOperations.RotateRight(v, 18) ^ (v >> 3);

    private static uint Sigma1(uint v) =>
        BitOperations.RotateRight(v, 17) ^ BitOperations.RotateRight(v, 19) ^ (v >> 10);

    private static uint[] RunSha256Rounds(uint[] state, uint[] words, int firstRound = 0)
    {
        uint a = state[0], b = state[1], c = state[2], d = state[3];
        uint e = state[4], f = state[5], g = state[6], h = state[7];

        for (int i = firstRound; i < 64; i++)
        {
            uint k = (firstRound == 14 && i == 14) ? Sha256Adjustment : Sha256RoundConstants[i];
            uint s1 = BitOperations.RotateRight(e, 6) ^ BitOperations.RotateRight(e, 11) ^ BitOperations.RotateRight(e, 25);
            uint ch = (e & f) ^ (~e & g);
            uint t1 = unchecked(h + s1 + ch + k + words[i]);
            uint s0 = BitOperations.RotateRight(a, 2) ^ BitOperations.RotateRight(a, 13) ^ BitOperations.RotateRight(a, 22);
            uint maj = (a & b) ^ (a & c) ^ (b & c);
            uint t2 = unchecked(s0 + maj);

            h = g;
            g = f;
            f = e;
            e = unchecked(d + t1);
            d = c;
            c = b;
            b = a;
            a = unchecked(t1 + t2);
        }

        return new[] { a, b, c, d, e, f, g, h };
    }

    private static void ExpandSchedule(uint[] words, int startIndex)
    {
        for (int i = startIndex; i < 64; i++)
        {
            words[i] = unchecked(Sigma1(words[i - 2]) + words[i - 7] + Sigma0(words[i - 15]) + words[i - 16]);
        }
    }

    private static byte[] ComputeDrmSha256(byte[] data)
    {
        var initWords = new uint[64];
        initWords[14] = ((uint)data[0] << 16) | ((uint)data[1] << 8) | data[2];
        initWords[15] = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(3, 4));

        for (int i = 16; i < 30; i++)
        {
            uint val = Sha256Schedule[i - 16];
            if (i - 2 >= 14)
            {
                uint s1 = Sigma1(initWords[i - 2]);
                val = unchecked(val + (i == 16 ? (s1 ^ Sha256Sigma1Adjustment) : s1));
            }
            if (i - 7 >= 14)
            {
                val = unchecked(val + initWords[i - 7]);
            }
            if (i - 15 >= 14)
            {
                uint s0 = Sigma0(initWords[i - 15]);
                val = unchecked(val + (i == 29 ? (s0 ^ Sha256Sigma0Adjustment) : s0));
            }
            initWords[i] = val;
        }

        initWords[30] = unchecked(
            Sigma1(initWords[28]) + initWords[23] + Sigma0(initWords[15]) + initWords[14] +
            Sha256Adjustment - Sha256RoundConstants[14]);

        ExpandSchedule(initWords, 31);
        var wInit = RunSha256Rounds(Sha256State, initWords, firstRound: 14);

        var state = new uint[8];
        for (int i = 0; i < 8; i++)
            state[i] = unchecked(Sha256Initial[i] + wInit[i]);

        int totalLen = 57 + data.Length;
        int remLen = data.Length - 7;
        int padZeros = ((55 - totalLen) % 64 + 64) % 64;
        var padded = new byte[remLen + 1 + padZeros + 8];
        Buffer.BlockCopy(data, 7, padded, 0, remLen);
        padded[remLen] = 0x80;
        BinaryPrimitives.WriteUInt64BigEndian(padded.AsSpan(padded.Length - 8, 8), (ulong)totalLen * 8UL);

        var blockWords = new uint[64];
        for (int offset = 0; offset < padded.Length; offset += 64)
        {
            for (int j = 0; j < 16; j++)
                blockWords[j] = BinaryPrimitives.ReadUInt32BigEndian(padded.AsSpan(offset + j * 4, 4));
            ExpandSchedule(blockWords, 16);
            var working = RunSha256Rounds(state, blockWords, firstRound: 0);
            for (int i = 0; i < 8; i++)
                state[i] = unchecked(state[i] + working[i]);
        }

        var result = new byte[32];
        for (int i = 0; i < 8; i++)
            BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(i * 4, 4), state[i]);
        return result;
    }

    private static (uint Low, uint High) ComputeCs64(byte[] data, byte[] digest)
    {
        uint keyA = BinaryPrimitives.ReadUInt32LittleEndian(digest.AsSpan(0, 4)) | 1u;
        uint keyB = BinaryPrimitives.ReadUInt32LittleEndian(digest.AsSpan(4, 4)) | 1u;
        uint factorA = unchecked(keyA * Cs64Factor);
        uint factorB = unchecked(keyB * Cs64Factor);

        var terms = new List<uint>(32);
        var offsets = new List<uint>(32);

        for (int i = 0; i < Cs64Coefficients.Length; i++)
        {
            var (coeff, off) = Cs64Coefficients[i];
            terms.Add(unchecked(coeff * ((i % 2 == 0) ? factorA : factorB)));
            offsets.Add(off);
        }

        // Prefix 0x00 + data, zero-pad to multiple of 4 bytes and even number of uint32 words
        int rawLen = 1 + data.Length;
        int paddedLen = (rawLen + 3) & ~3;
        int wordCount = paddedLen / 4;
        if (wordCount % 2 != 0) wordCount++;

        var prefixed = new byte[wordCount * 4];
        Buffer.BlockCopy(data, 0, prefixed, 1, data.Length);

        for (int i = 0; i < wordCount; i++)
        {
            uint word = BinaryPrimitives.ReadUInt32LittleEndian(prefixed.AsSpan(i * 4, 4));
            uint term = unchecked(word * ((i % 2 == 0) ? keyA : keyB));
            uint off = unchecked(BitOperations.RotateLeft(word, 16) * ((i % 2 == 0) ? 0xEF0569FBu : 0xC31713DBu));
            if (i == 0)
            {
                term = unchecked(term + Cs64Adjustment0 * factorA);
                off = unchecked(off + Cs64Adjustment1);
            }
            terms.Add(term);
            offsets.Add(off);
        }

        uint swapAcc = 0, swapLast = 0, state = 0, acc = 0;
        for (int i = 0; i < terms.Count; i += 2)
        {
            uint x = terms[i];
            uint y = terms[i + 1];

            uint t = BitOperations.RotateLeft(unchecked(offsets[i] + x), 16);
            uint q = unchecked(t * 0x76F50F34u);
            swapAcc = unchecked(swapAcc + (BitOperations.RotateLeft(q, 16) * 0xC3EFEA97u + q));

            t = BitOperations.RotateLeft(unchecked(offsets[i + 1] + y), 16);
            q = unchecked(t * 0x1881CE3Cu);
            swapLast = unchecked(BitOperations.RotateLeft(q, 16) * 0x35BD1EC9u + q);
            swapAcc = unchecked(swapAcc + swapLast);

            state = unchecked(state * keyA + x);
            state = unchecked(BitOperations.RotateLeft(state, 16) * 0xCF98B111u);
            state = unchecked(BitOperations.RotateLeft(state, 16) * 0x87085B9Fu);
            state = unchecked(BitOperations.RotateLeft(state, 16) * 0x12CEB96Du);
            state = unchecked(BitOperations.RotateLeft(state, 16) * 0x257E1D83u);
            acc = unchecked(acc + state);

            t = unchecked(state * keyB + y);
            t = unchecked(BitOperations.RotateLeft(t, 16) * 0xA27416F5u);
            t = unchecked(BitOperations.RotateLeft(t, 16) * 0xD38396FFu);
            state = unchecked(BitOperations.RotateLeft(BitOperations.RotateLeft(t, 16) * 0x7C932B89u, 16) * 0xBFA49F69u);
            acc = unchecked(acc + state);
        }

        return (swapLast ^ state, swapAcc ^ acc);
    }

    // ==================== TEXT & CACHE HELPERS ====================

    private static string NormalizeSpeechText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var trimmed = text.Trim();
        if (trimmed.Length > 450)
            trimmed = trimmed[..450];

        var sb = new StringBuilder(trimmed.Length);
        bool prevSpace = false;
        foreach (char c in trimmed)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
            }
            else if (!char.IsControl(c))
            {
                sb.Append(c);
                prevSpace = false;
            }
        }
        return sb.ToString().Trim();
    }

    private static string ExtractXmlLang(string voiceId)
    {
        var parts = voiceId.Split('-');
        return parts.Length >= 2 ? $"{parts[0]}-{parts[1]}" : "en-US";
    }

    private static string ComputeCacheHash(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool TryReadCachedFile(string path, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        try
        {
            if (!File.Exists(path))
                return false;
            var info = new FileInfo(path);
            if (info.Length <= 128)
                return false;
            bytes = File.ReadAllBytes(path);
            return bytes.Length > 128;
        }
        catch
        {
            return false;
        }
    }

    private static void TryWriteCachedFile(string path, byte[] data)
    {
        string? tmp = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            tmp = path + "." + Guid.NewGuid().ToString("N")[..6] + ".tmp";
            File.WriteAllBytes(tmp, data);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // Non-fatal if cache write fails; clean up orphaned temp file
            if (!string.IsNullOrEmpty(tmp))
            {
                try
                {
                    if (File.Exists(tmp))
                        File.Delete(tmp);
                }
                catch { }
            }
        }
    }
}
