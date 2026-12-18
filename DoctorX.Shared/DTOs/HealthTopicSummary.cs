using DoctorX.Shared.Enums;

namespace DoctorX.Shared.DTOs;

/// <summary>
/// Represents an Ethiopian priority health education category displayed on the Dashboard
/// and Medical Library preview (Phase 1 static educational index, replaced/augmented by RAG in Phase 5).
/// </summary>
public sealed record HealthTopicOverview(
    string Id,
    string Title,
    string Category,
    string Summary,
    string KeyPreventionTip,
    string WhenToSeekCare,
    SourceTier SourceTier,
    string SourceAttribution);

/// <summary>
/// Represents an application notification or system status message shown in the top bar.
/// </summary>
public sealed record AppNotificationItem(
    string Id,
    string Title,
    string Message,
    string TimestampLabel,
    bool IsSafetyNotice);
