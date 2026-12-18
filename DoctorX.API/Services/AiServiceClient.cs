using System.Net.Http.Json;
using System.Text.Json;
using DoctorX.API.Configuration;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;
using Microsoft.Extensions.Options;

namespace DoctorX.API.Services;

public sealed record AiHealthResult(bool Reachable, bool LlmConfigured, bool OcrAvailable, string Detail);

public sealed record AiIngestResult(
    bool Success,
    string DetectedLanguage,
    string ExtractedPreview,
    List<AiChunkDto> Chunks,
    string? Error);

public sealed record AiChunkDto(int ChunkIndex, string SectionHeading, string ChunkText, string LanguageCode, int TokenCount);

public sealed class AiServiceClient
{
    private readonly HttpClient _http;
    private readonly ExternalServicesSettings _settings;

    public AiServiceClient(HttpClient http, IOptions<ExternalServicesSettings> options)
    {
        _http = http;
        _settings = options.Value;
        _http.BaseAddress = new Uri(_settings.AiServiceBaseUrl.TrimEnd('/') + "/");
        _http.Timeout = TimeSpan.FromSeconds(25);
    }

    private void AddInternalAuth(HttpRequestMessage request)
    {
        if (!string.IsNullOrWhiteSpace(_settings.AiServiceInternalToken))
        {
            request.Headers.Add("X-Internal-Service-Token", _settings.AiServiceInternalToken);
        }
    }

    public async Task<AiHealthResult> GetHealthAsync(CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "internal/v1/health");
            AddInternalAuth(req);
            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                return new AiHealthResult(false, false, false, $"HTTP {(int)res.StatusCode}");
            }

            var doc = await res.Content.ReadFromJsonAsync<JsonElement>(ct);
            bool llm = doc.TryGetProperty("llm_configured", out var l) && l.GetBoolean();
            bool ocr = doc.TryGetProperty("ocr_available", out var o) && o.GetBoolean();
            return new AiHealthResult(true, llm, ocr, "Connected");
        }
        catch (Exception ex)
        {
            return new AiHealthResult(false, false, false, ex.Message);
        }
    }

    public async Task<AiIngestResult> IngestDocumentAsync(
        Guid versionId,
        string fileName,
        string filePath,
        string title,
        string institution,
        SourceTier sourceTier,
        string languageCode,
        string? publishedDate,
        CancellationToken ct = default)
    {
        try
        {
            var payload = new
            {
                document_version_id = versionId.ToString(),
                file_name = fileName,
                file_path = Path.GetFullPath(filePath),
                title,
                institution,
                source_tier = (int)sourceTier,
                language_code = languageCode,
                published_date = publishedDate
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, "internal/v1/ingest")
            {
                Content = JsonContent.Create(payload)
            };
            AddInternalAuth(req);

            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                return new AiIngestResult(false, languageCode, string.Empty, [], $"AI service returned {(int)res.StatusCode}");
            }

            var json = await res.Content.ReadFromJsonAsync<JsonElement>(ct);
            var detectedLang = json.TryGetProperty("detected_language", out var dl) ? dl.GetString() ?? languageCode : languageCode;
            var preview = json.TryGetProperty("extracted_preview", out var pv) ? pv.GetString() ?? string.Empty : string.Empty;
            var chunks = new List<AiChunkDto>();

            if (json.TryGetProperty("chunks", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in arr.EnumerateArray())
                {
                    chunks.Add(new AiChunkDto(
                        item.GetProperty("chunk_index").GetInt32(),
                        item.GetProperty("section_heading").GetString() ?? "General",
                        item.GetProperty("chunk_text").GetString() ?? string.Empty,
                        item.GetProperty("language_code").GetString() ?? detectedLang,
                        item.GetProperty("token_count").GetInt32()));
                }
            }

            return new AiIngestResult(true, detectedLang, preview, chunks, null);
        }
        catch (Exception ex)
        {
            return new AiIngestResult(false, languageCode, string.Empty, [], ex.Message);
        }
    }

    public async Task<(bool Connected, string Answer, string? Topic, UrgencyLevel Urgency, bool Emergency, string? TranslationWarning, List<CitationDto> Citations)>
        QueryRagAsync(string question, string languageCode, IReadOnlyList<Guid> approvedVersionIds, CancellationToken ct = default)
    {
        try
        {
            var payload = new
            {
                question,
                language_code = languageCode,
                approved_version_ids = approvedVersionIds.Select(id => id.ToString()).ToList()
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, "internal/v1/rag/query")
            {
                Content = JsonContent.Create(payload)
            };
            AddInternalAuth(req);

            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                return (false, string.Empty, null, UrgencyLevel.NonEmergency, false, null, []);
            }

            var json = await res.Content.ReadFromJsonAsync<JsonElement>(ct);
            var answer = json.GetProperty("answer").GetString() ?? string.Empty;
            var topic = json.TryGetProperty("detected_topic", out var tp) ? tp.GetString() : null;
            var emergency = json.TryGetProperty("emergency_triggered", out var em) && em.GetBoolean();
            var warning = json.TryGetProperty("translation_warning", out var tw) ? tw.GetString() : null;
            var urgencyStr = json.TryGetProperty("urgency_level", out var ug) ? ug.GetString() : "NonEmergency";
            _ = Enum.TryParse<UrgencyLevel>(urgencyStr, true, out var urgency);

            var citations = ParseCitations(json);
            return (true, answer, topic, urgency, emergency, warning, citations);
        }
        catch
        {
            return (false, string.Empty, null, UrgencyLevel.NonEmergency, false, null, []);
        }
    }

    public async Task<(bool Connected, SymptomEvaluationResponse? Result)> AssessSymptomsAsync(
        SymptomEvaluationRequest request,
        IReadOnlyList<Guid> approvedVersionIds,
        CancellationToken ct = default)
    {
        try
        {
            var payload = new
            {
                symptoms_text = request.SymptomsText,
                duration = request.Duration,
                severity = request.Severity,
                age_group = request.AgeGroup,
                additional_context = request.AdditionalContext,
                language_code = request.LanguageCode,
                approved_version_ids = approvedVersionIds.Select(id => id.ToString()).ToList()
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, "internal/v1/symptoms/assess")
            {
                Content = JsonContent.Create(payload)
            };
            AddInternalAuth(req);

            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                return (false, null);
            }

            var json = await res.Content.ReadFromJsonAsync<JsonElement>(ct);
            var urgencyStr = json.GetProperty("urgency_level").GetString() ?? "NonEmergency";
            _ = Enum.TryParse<UrgencyLevel>(urgencyStr, true, out var urgency);

            var followUps = new List<string>();
            if (json.TryGetProperty("follow_up_questions", out var fArr) && fArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var q in fArr.EnumerateArray())
                {
                    if (q.GetString() is string qs) followUps.Add(qs);
                }
            }

            var result = new SymptomEvaluationResponse(
                urgency,
                json.GetProperty("emergency_triggered").GetBoolean(),
                json.GetProperty("emergency_banner_message").GetString() ?? string.Empty,
                json.GetProperty("understanding_symptoms").GetString() ?? string.Empty,
                json.GetProperty("possible_explanations").GetString() ?? string.Empty,
                json.GetProperty("what_you_can_do").GetString() ?? string.Empty,
                json.GetProperty("what_to_avoid").GetString() ?? string.Empty,
                json.GetProperty("warning_signs").GetString() ?? string.Empty,
                json.GetProperty("when_to_visit_health_center").GetString() ?? string.Empty,
                json.TryGetProperty("traditional_health_note", out var tr) ? tr.GetString() : null,
                json.GetProperty("modern_medical_info").GetString() ?? string.Empty,
                ParseCitations(json),
                followUps);

            return (true, result);
        }
        catch
        {
            return (false, null);
        }
    }

    private static List<CitationDto> ParseCitations(JsonElement json)
    {
        var citations = new List<CitationDto>();
        if (!json.TryGetProperty("citations", out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return citations;
        }

        foreach (var item in arr.EnumerateArray())
        {
            Guid? versionId = null;
            if (item.TryGetProperty("document_version_id", out var vid) && Guid.TryParse(vid.GetString(), out var parsed))
            {
                versionId = parsed;
            }

            int tierInt = item.TryGetProperty("source_tier", out var st) ? st.GetInt32() : 6;
            var tier = Enum.IsDefined(typeof(SourceTier), tierInt) ? (SourceTier)tierInt : SourceTier.MedicalEducationResource;

            citations.Add(new CitationDto(
                versionId,
                item.GetProperty("document_title").GetString() ?? "Unknown Source",
                item.GetProperty("institution").GetString() ?? "Unknown Institution",
                item.GetProperty("published_date").GetString() ?? "Unspecified",
                tier,
                item.GetProperty("excerpt").GetString() ?? string.Empty,
                item.TryGetProperty("is_outdated_warning", out var ow) && ow.GetBoolean()));
        }

        return citations;
    }
}
