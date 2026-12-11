using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace InventoryManager.Services;

public class GeminiClient
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<GeminiClient> _log;

    public GeminiClient(HttpClient http, IConfiguration config, ILogger<GeminiClient> log)
    {
        _http = http;
        _config = config;
        _log = log;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_config["Gemini:ApiKey"]);

    private enum Next { Stop, Retry, NextModel }
    private record CallResult(string? Text, string? Error, Next Action = Next.Stop);

    public async Task<(string? Text, string? Error)> GenerateJsonAsync(
        string system, string user, string schemaJson, CancellationToken ct, int? timeoutSeconds = null)
    {
        if (!IsConfigured) return (null, "Gemini isn't set up. Add your API key to the Gemini section of appsettings.json.");

        var primary = _config["Gemini:Model"];
        if (string.IsNullOrWhiteSpace(primary)) primary = "gemini-flash-latest";
        var models = new List<string> { primary };
        var fallback = _config["Gemini:FallbackModel"];
        if (!string.IsNullOrWhiteSpace(fallback) && fallback != primary) models.Add(fallback);

        string lastError = "Gemini returned no answer.";
        foreach (var model in models)
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var r = await CallOnce(model, system, user, schemaJson, useThinking: true, ct, timeoutSeconds);
                if (r.Error == null) return (r.Text, null);

                lastError = r.Error;
                if (r.Action == Next.Stop) return (null, lastError);
                if (r.Action == Next.NextModel) break;

                if (attempt == 0)
                {
                    try { await Task.Delay(1500, ct); }
                    catch (OperationCanceledException) { return (null, "The search was cancelled."); }
                }
            }
            _log.LogWarning("Gemini model {Model} was unavailable or too slow; trying the next model if there is one.", model);
        }

        if (models.Count == 1)
            lastError += " You can add Gemini:FallbackModel in appsettings.json to use a backup model.";
        return (null, lastError);
    }

    private async Task<CallResult> CallOnce(
        string model, string system, string user, string schemaJson, bool useThinking, CancellationToken ct, int? timeoutSeconds)
    {
        var seconds = Math.Max(5, timeoutSeconds ?? _config.GetValue("Gemini:TimeoutSeconds", 30));

        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = system }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = user })
            }),
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = 0,
                ["responseMimeType"] = "application/json",
                ["responseSchema"] = JsonNode.Parse(schemaJson)
            }
        };

        var hasBudget = int.TryParse(_config["Gemini:ThinkingBudget"], out var budget);
        if (useThinking && hasBudget)
            ((JsonObject)body["generationConfig"]!)["thinkingConfig"] = new JsonObject { ["thinkingBudget"] = budget };

        // Implement timeout for each attempt
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(seconds));

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"v1beta/models/{model}:generateContent")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
            };
            req.Headers.Add("x-goog-api-key", _config["Gemini:ApiKey"]);

            using var resp = await _http.SendAsync(req, cts.Token);
            var json = await resp.Content.ReadAsStringAsync(cts.Token);

            if (!resp.IsSuccessStatusCode)
            {
                var status = (int)resp.StatusCode;
                var detail = ExtractError(json);
                _log.LogWarning("Gemini ({Model}) returned {Status}: {Detail}", model, status, detail);

                if (status == 400 && useThinking && hasBudget && detail.Contains("think", StringComparison.OrdinalIgnoreCase))
                    return await CallOnce(model, system, user, schemaJson, useThinking: false, ct, timeoutSeconds);

                var busy = status is 429 or 500 or 502 or 503 or 504;
                return new CallResult(null, status switch
                {
                    503 => $"Gemini is overloaded right now (model {model}). This is usually temporary, so try again in a minute.",
                    429 => "Gemini's rate limit or quota was reached. Try again in a moment.",
                    404 => $"Gemini doesn't recognise the model \"{model}\". Check Gemini:Model in appsettings.json.",
                    400 or 403 => $"Gemini rejected the request: {detail}",
                    _ => $"Gemini returned an error ({status}): {detail}"
                }, busy ? Next.Retry : Next.Stop);
            }

            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0)
            {
                var block = doc.RootElement.TryGetProperty("promptFeedback", out var fb) &&
                            fb.TryGetProperty("blockReason", out var br) ? br.GetString() : null;
                return new CallResult(null, block != null ? $"Gemini declined this request ({block})." : "Gemini returned no answer.");
            }

            var sb = new StringBuilder();
            if (cands[0].TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts))
            {
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True) continue;
                    if (part.TryGetProperty("text", out var t)) sb.Append(t.GetString());
                }
            }
            return sb.Length == 0
                ? new CallResult(null, "Gemini returned an empty answer.", Next.Retry)
                : new CallResult(sb.ToString(), null);
        }
        catch (OperationCanceledException)
        {
            if (ct.IsCancellationRequested) return new CallResult(null, "The search was cancelled.");
            _log.LogWarning("Gemini ({Model}) did not answer within {Seconds} seconds", model, seconds);
            return new CallResult(null,
                $"Gemini (model {model}) didn't answer within {seconds} seconds. Check your internet connection, or try a faster model.",
                Next.NextModel);
        }
        catch (HttpRequestException ex)
        {
            _log.LogWarning(ex, "Could not reach Gemini");
            return new CallResult(null, "Couldn't reach Gemini. Check your internet connection or firewall.");
        }
        catch (JsonException)
        {
            return new CallResult(null, "Gemini sent a response the app couldn't read.");
        }
    }

    private static string ExtractError(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("message", out var m))
                return m.GetString() ?? "unknown error";
        }
        catch (JsonException) { }
        return "unknown error";
    }
}
