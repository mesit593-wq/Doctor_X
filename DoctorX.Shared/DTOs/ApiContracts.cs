using DoctorX.Shared.Enums;

namespace DoctorX.Shared.DTOs;

// --- Authentication & Profile ---
public sealed record RegisterRequest(string FullName, string Email, string Password, string PreferredLanguageCode, string? Region);
public sealed record LoginRequest(string Email, string Password);
public sealed record RefreshTokenRequest(string RefreshToken);
public sealed record AuthResponse(
    bool Success,
    string? AccessToken,
    string? RefreshToken,
    DateTimeOffset? ExpiresAt,
    UserProfileDto? User,
    string? ErrorMessage);

public sealed record UserProfileDto(
    Guid Id,
    string FullName,
    string Email,
    string PreferredLanguageCode,
    string? Region,
    UserRole Role,
    bool ConsentAccepted);

public sealed record UpdateProfileRequest(string FullName, string PreferredLanguageCode, string? Region);

// --- AI Health Chat & RAG ---
public sealed record CreateConversationRequest(string Title, string LanguageCode);
public sealed record ConversationDto(Guid Id, string Title, string LanguageCode, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SendChatMessageRequest(string Content, string LanguageCode);

public sealed record CitationDto(
    Guid? DocumentVersionId,
    string DocumentTitle,
    string Institution,
    string PublishedDate,
    SourceTier SourceTier,
    string Excerpt,
    bool IsOutdatedWarning);

public sealed record ChatMessageDto(
    Guid Id,
    Guid ConversationId,
    string Sender,
    string Content,
    string LanguageCode,
    string? DetectedTopic,
    UrgencyLevel UrgencyLevel,
    bool EmergencyTriggered,
    string? TranslationWarning,
    IReadOnlyList<CitationDto> Citations,
    DateTimeOffset CreatedAt);

public sealed record ChatTurnResponse(
    ChatMessageDto UserMessage,
    ChatMessageDto AssistantMessage,
    bool BackendAiConnected);

// --- Symptom Checker ---
public sealed record SymptomEvaluationRequest(
    string SymptomsText,
    string Duration,
    string Severity,
    string AgeGroup,
    string? AdditionalContext,
    string LanguageCode);

public sealed record SymptomEvaluationResponse(
    UrgencyLevel UrgencyLevel,
    bool EmergencyTriggered,
    string EmergencyBannerMessage,
    string UnderstandingSymptoms,
    string PossibleExplanations,
    string WhatYouCanDo,
    string WhatToAvoid,
    string WarningSigns,
    string WhenToVisitHealthCenter,
    string? TraditionalHealthNote,
    string ModernMedicalInfo,
    IReadOnlyList<CitationDto> Sources,
    IReadOnlyList<string> FollowUpQuestions);

// --- Medical Library & Document Ingestion ---
public sealed record MedicalDocumentDto(
    Guid DocumentId,
    Guid VersionId,
    string Title,
    string Authors,
    string Institution,
    string Category,
    string LanguageCode,
    DateOnly? PublishedDate,
    DateOnly? LastReviewedDate,
    int VersionNumber,
    SourceTier SourceTier,
    ApprovalStatus ApprovalStatus,
    string IndexingStatus,
    bool IsOutdated,
    bool IsTraditionalMedicine,
    string? SourceUrl,
    string? PreviewText);

public sealed record ApproveDocumentRequest(bool Approve, string? RejectionReason, bool MarkPreviousOutdated);

// --- Traditional & Modern Guidance ---
public sealed record TraditionalModernGuidanceDto(
    string TopicKey,
    string Title,
    string ModernMedicalGuidance,
    string ModernClinicalReferences,
    string TraditionalPracticeSummary,
    string EvidenceEvaluation,
    string SafetyAndInteractionWarnings,
    bool HasSufficientClinicalEvidence);

// --- Healthcare Facilities & Appointments ---
public sealed record HealthcareFacilityDto(
    Guid Id,
    string Name,
    string FacilityType,
    string City,
    string Region,
    string Address,
    double? Latitude,
    double? Longitude,
    string? VerifiedPhone,
    string? VerifiedHours,
    bool IsParticipatingBooking,
    bool IsVerified,
    IReadOnlyList<string> Services);

public sealed record FacilitySearchResponse(
    IReadOnlyList<HealthcareFacilityDto> Facilities,
    bool GoogleMapsConfigured,
    string StatusNote);

public sealed record CreateAppointmentRequest(Guid FacilityId, string ServiceName, DateTimeOffset RequestedDate, string? Notes);

public sealed record AppointmentDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    string ServiceName,
    DateTimeOffset RequestedDate,
    string Status,
    string? Notes,
    DateTimeOffset CreatedAt);

// --- Translations, Feedback & Admin Monitoring ---
public sealed record TranslationReviewDto(
    Guid Id,
    string TermKey,
    string Domain,
    string SourceLanguage,
    string TargetLanguage,
    string SourceTerm,
    string TranslatedTerm,
    string ReviewStatus,
    bool ConfidenceWarningRequired,
    string? SafetyNote);

public sealed record UpdateTranslationReviewRequest(string TranslatedTerm, bool Approve, bool ConfidenceWarningRequired, string? SafetyNote);

public sealed record FeedbackRequest(Guid? ChatMessageId, string FeedbackType, string? Comment);

public sealed record AuditLogDto(Guid Id, string Action, string EntityType, string EntityId, string Outcome, DateTimeOffset Timestamp);

public sealed record SystemHealthDto(
    bool DatabaseConnected,
    bool AiServiceConnected,
    bool LlmConfigured,
    bool GoogleMapsConfigured,
    bool GoogleSearchConfigured,
    bool OcrAvailable,
    int ApprovedDocumentsCount,
    int PendingDocumentsCount,
    int FailedIndexingCount);
