using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DoctorX.Shared.DTOs;

namespace DoctorX.Desktop.Services;

public interface IBackendApiClient
{
    string BaseUrl { get; }
    bool IsAuthenticated { get; }
    UserProfileDto? CurrentUser { get; }
    void ClearSession();
    Task<SystemHealthDto?> GetHealthAsync(CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ConversationDto>> GetConversationsAsync(CancellationToken ct = default);
    Task<ConversationDto?> CreateConversationAsync(CreateConversationRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ChatMessageDto>> GetMessagesAsync(Guid conversationId, CancellationToken ct = default);
    Task<ChatTurnResponse?> SendChatMessageAsync(Guid conversationId, SendChatMessageRequest request, CancellationToken ct = default);
    Task<bool> DeleteConversationAsync(Guid conversationId, CancellationToken ct = default);
    Task<bool> SubmitFeedbackAsync(FeedbackRequest request, CancellationToken ct = default);
    Task<SymptomEvaluationResponse?> EvaluateSymptomsAsync(SymptomEvaluationRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<MedicalDocumentDto>> GetApprovedLibraryAsync(string? query, string? category, string? language, CancellationToken ct = default);
    Task<IReadOnlyList<TraditionalModernGuidanceDto>> GetGuidanceTopicsAsync(CancellationToken ct = default);
    Task<FacilitySearchResponse?> SearchFacilitiesAsync(string? city, string? facilityType, CancellationToken ct = default);
    Task<IReadOnlyList<AppointmentDto>> GetAppointmentsAsync(CancellationToken ct = default);
    Task<(bool Success, AppointmentDto? Data, string? Error)> RequestAppointmentAsync(CreateAppointmentRequest request, CancellationToken ct = default);
    Task<bool> CancelAppointmentAsync(Guid appointmentId, CancellationToken ct = default);
    Task<IReadOnlyList<MedicalDocumentDto>> AdminGetDocumentsAsync(CancellationToken ct = default);
    Task<(bool Success, MedicalDocumentDto? Doc, string? Error)> AdminUploadDocumentAsync(
        string filePath, string title, string authors, string institution, int categoryId, string languageCode, int sourceTier, bool isTraditional, CancellationToken ct = default);
    Task<bool> AdminReviewDocumentAsync(Guid versionId, ApproveDocumentRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<TranslationReviewDto>> AdminGetTranslationsAsync(CancellationToken ct = default);
    Task<bool> AdminReviewTranslationAsync(Guid reviewId, UpdateTranslationReviewRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> AdminGetAuditLogsAsync(CancellationToken ct = default);
}

public sealed class BackendApiClient : IBackendApiClient
{
    private readonly HttpClient _http;
    private string? _accessToken;

    public BackendApiClient()
    {
        BaseUrl = Environment.GetEnvironmentVariable("DOCTORX_API_BASE_URL") ?? "http://127.0.0.1:5080";
        _http = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(25)
        };
    }

    public string BaseUrl { get; }
    public bool IsAuthenticated => !string.IsNullOrEmpty(_accessToken) && CurrentUser is not null;
    public UserProfileDto? CurrentUser { get; private set; }

    public void ClearSession()
    {
        _accessToken = null;
        CurrentUser = null;
        _http.DefaultRequestHeaders.Authorization = null;
    }

    private void ApplyToken(string? token, UserProfileDto? user)
    {
        _accessToken = token;
        CurrentUser = user;
        _http.DefaultRequestHeaders.Authorization = string.IsNullOrEmpty(token)
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<SystemHealthDto?> GetHealthAsync(CancellationToken ct = default)
    {
        try
        {
            return await _http.GetFromJsonAsync<SystemHealthDto>("api/v1/health", ct);
        }
        catch
        {
            return null;
        }
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/v1/auth/login", request, ct);
            var body = await res.Content.ReadFromJsonAsync<AuthResponse>(ct);
            if (body is { Success: true, AccessToken: not null })
            {
                ApplyToken(body.AccessToken, body.User);
                return body;
            }
            return body ?? new AuthResponse(false, null, null, null, null, $"Login failed (HTTP {(int)res.StatusCode}).");
        }
        catch (Exception ex)
        {
            return new AuthResponse(false, null, null, null, null, $"Backend unreachable at {BaseUrl}: {ex.Message}");
        }
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/v1/auth/register", request, ct);
            var body = await res.Content.ReadFromJsonAsync<AuthResponse>(ct);
            if (body is { Success: true, AccessToken: not null })
            {
                ApplyToken(body.AccessToken, body.User);
                return body;
            }
            return body ?? new AuthResponse(false, null, null, null, null, $"Registration failed (HTTP {(int)res.StatusCode}).");
        }
        catch (Exception ex)
        {
            return new AuthResponse(false, null, null, null, null, $"Backend unreachable at {BaseUrl}: {ex.Message}");
        }
    }

    public async Task<IReadOnlyList<ConversationDto>> GetConversationsAsync(CancellationToken ct = default)
    {
        if (!IsAuthenticated) return [];
        try
        {
            return await _http.GetFromJsonAsync<List<ConversationDto>>("api/v1/chat/conversations", ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<ConversationDto?> CreateConversationAsync(CreateConversationRequest request, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return null;
        try
        {
            var res = await _http.PostAsJsonAsync("api/v1/chat/conversations", request, ct);
            return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<ConversationDto>(ct) : null;
        }
        catch { return null; }
    }

    public async Task<IReadOnlyList<ChatMessageDto>> GetMessagesAsync(Guid conversationId, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return [];
        try
        {
            return await _http.GetFromJsonAsync<List<ChatMessageDto>>($"api/v1/chat/conversations/{conversationId}/messages", ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<ChatTurnResponse?> SendChatMessageAsync(Guid conversationId, SendChatMessageRequest request, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return null;
        try
        {
            var res = await _http.PostAsJsonAsync($"api/v1/chat/conversations/{conversationId}/messages", request, ct);
            return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<ChatTurnResponse>(ct) : null;
        }
        catch { return null; }
    }

    public async Task<bool> DeleteConversationAsync(Guid conversationId, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return false;
        try
        {
            var res = await _http.DeleteAsync($"api/v1/chat/conversations/{conversationId}", ct);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> SubmitFeedbackAsync(FeedbackRequest request, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return false;
        try
        {
            var res = await _http.PostAsJsonAsync("api/v1/chat/feedback", request, ct);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<SymptomEvaluationResponse?> EvaluateSymptomsAsync(SymptomEvaluationRequest request, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return null;
        try
        {
            var res = await _http.PostAsJsonAsync("api/v1/symptoms/evaluate", request, ct);
            return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<SymptomEvaluationResponse>(ct) : null;
        }
        catch { return null; }
    }

    public async Task<IReadOnlyList<MedicalDocumentDto>> GetApprovedLibraryAsync(string? query, string? category, string? language, CancellationToken ct = default)
    {
        try
        {
            var url = $"api/v1/library/documents?query={Uri.EscapeDataString(query ?? "")}&category={Uri.EscapeDataString(category ?? "")}&language={Uri.EscapeDataString(language ?? "")}";
            return await _http.GetFromJsonAsync<List<MedicalDocumentDto>>(url, ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<IReadOnlyList<TraditionalModernGuidanceDto>> GetGuidanceTopicsAsync(CancellationToken ct = default)
    {
        try
        {
            return await _http.GetFromJsonAsync<List<TraditionalModernGuidanceDto>>("api/v1/guidance/topics", ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<FacilitySearchResponse?> SearchFacilitiesAsync(string? city, string? facilityType, CancellationToken ct = default)
    {
        try
        {
            var url = $"api/v1/facilities/search?city={Uri.EscapeDataString(city ?? "")}&facilityType={Uri.EscapeDataString(facilityType ?? "All")}";
            return await _http.GetFromJsonAsync<FacilitySearchResponse>(url, ct);
        }
        catch { return null; }
    }

    public async Task<IReadOnlyList<AppointmentDto>> GetAppointmentsAsync(CancellationToken ct = default)
    {
        if (!IsAuthenticated) return [];
        try
        {
            return await _http.GetFromJsonAsync<List<AppointmentDto>>("api/v1/appointments", ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<(bool Success, AppointmentDto? Data, string? Error)> RequestAppointmentAsync(CreateAppointmentRequest request, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return (false, null, "Sign in to request an appointment.");
        try
        {
            var res = await _http.PostAsJsonAsync("api/v1/appointments", request, ct);
            if (res.IsSuccessStatusCode)
            {
                return (true, await res.Content.ReadFromJsonAsync<AppointmentDto>(ct), null);
            }
            return (false, null, await res.Content.ReadAsStringAsync(ct));
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }
    }

    public async Task<bool> CancelAppointmentAsync(Guid appointmentId, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return false;
        try
        {
            var res = await _http.DeleteAsync($"api/v1/appointments/{appointmentId}", ct);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<IReadOnlyList<MedicalDocumentDto>> AdminGetDocumentsAsync(CancellationToken ct = default)
    {
        if (!IsAuthenticated) return [];
        try
        {
            return await _http.GetFromJsonAsync<List<MedicalDocumentDto>>("api/v1/admin/documents", ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<(bool Success, MedicalDocumentDto? Doc, string? Error)> AdminUploadDocumentAsync(
        string filePath, string title, string authors, string institution, int categoryId, string languageCode, int sourceTier, bool isTraditional, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return (false, null, "Authentication required.");
        try
        {
            using var form = new MultipartFormDataContent();
            await using var fs = File.OpenRead(filePath);
            using var fileContent = new StreamContent(fs);
            form.Add(fileContent, "file", Path.GetFileName(filePath));
            form.Add(new StringContent(title), "title");
            form.Add(new StringContent(authors), "authors");
            form.Add(new StringContent(institution), "institutionName");
            form.Add(new StringContent(categoryId.ToString()), "categoryId");
            form.Add(new StringContent(languageCode), "languageCode");
            form.Add(new StringContent(sourceTier.ToString()), "sourceTier");
            form.Add(new StringContent(isTraditional.ToString()), "isTraditionalMedicine");

            var res = await _http.PostAsync("api/v1/admin/documents/upload", form, ct);
            if (res.IsSuccessStatusCode)
            {
                return (true, await res.Content.ReadFromJsonAsync<MedicalDocumentDto>(ct), null);
            }
            return (false, null, await res.Content.ReadAsStringAsync(ct));
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }
    }

    public async Task<bool> AdminReviewDocumentAsync(Guid versionId, ApproveDocumentRequest request, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return false;
        try
        {
            var res = await _http.PostAsJsonAsync($"api/v1/admin/documents/{versionId}/approve", request, ct);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<IReadOnlyList<TranslationReviewDto>> AdminGetTranslationsAsync(CancellationToken ct = default)
    {
        if (!IsAuthenticated) return [];
        try
        {
            return await _http.GetFromJsonAsync<List<TranslationReviewDto>>("api/v1/admin/translations", ct) ?? [];
        }
        catch { return []; }
    }

    public async Task<bool> AdminReviewTranslationAsync(Guid reviewId, UpdateTranslationReviewRequest request, CancellationToken ct = default)
    {
        if (!IsAuthenticated) return false;
        try
        {
            var res = await _http.PostAsJsonAsync($"api/v1/admin/translations/{reviewId}/review", request, ct);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<IReadOnlyList<AuditLogDto>> AdminGetAuditLogsAsync(CancellationToken ct = default)
    {
        if (!IsAuthenticated) return [];
        try
        {
            return await _http.GetFromJsonAsync<List<AuditLogDto>>("api/v1/admin/audit-logs", ct) ?? [];
        }
        catch { return []; }
    }
}
