using System.ComponentModel.DataAnnotations;
using DoctorX.Shared.Enums;

namespace DoctorX.Data.Entities;

// --- Identity & RBAC ---
public class UserEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(200)] public string FullName { get; set; } = string.Empty;
    [MaxLength(256)] public string Email { get; set; } = string.Empty;
    [MaxLength(512)] public string PasswordHash { get; set; } = string.Empty;
    [MaxLength(10)] public string PreferredLanguageCode { get; set; } = "en";
    [MaxLength(120)] public string? Region { get; set; }
    [MaxLength(50)] public string? AgeGroup { get; set; }
    public DateTimeOffset? ConsentAcceptedAt { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeletedAt { get; set; }

    public ICollection<UserRoleEntity> UserRoles { get; set; } = [];
    public ICollection<RefreshTokenEntity> RefreshTokens { get; set; } = [];
    public ICollection<ConversationEntity> Conversations { get; set; } = [];
}

public class RoleEntity
{
    public int Id { get; set; }
    [MaxLength(64)] public string Name { get; set; } = string.Empty;
    public ICollection<UserRoleEntity> UserRoles { get; set; } = [];
    public ICollection<RolePermissionEntity> RolePermissions { get; set; } = [];
}

public class PermissionEntity
{
    public int Id { get; set; }
    [MaxLength(100)] public string Code { get; set; } = string.Empty;
    [MaxLength(250)] public string Description { get; set; } = string.Empty;
    public ICollection<RolePermissionEntity> RolePermissions { get; set; } = [];
}

public class UserRoleEntity
{
    public Guid UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public int RoleId { get; set; }
    public RoleEntity Role { get; set; } = null!;
}

public class RolePermissionEntity
{
    public int RoleId { get; set; }
    public RoleEntity Role { get; set; } = null!;
    public int PermissionId { get; set; }
    public PermissionEntity Permission { get; set; } = null!;
}

public class RefreshTokenEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    [MaxLength(256)] public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    [MaxLength(120)] public string? DeviceInfo { get; set; }
}

// --- Private User Conversations ---
public class ConversationEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    [MaxLength(200)] public string Title { get; set; } = string.Empty;
    [MaxLength(10)] public string LanguageCode { get; set; } = "en";
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ChatMessageEntity> Messages { get; set; } = [];
}

public class ChatMessageEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public ConversationEntity Conversation { get; set; } = null!;
    [MaxLength(32)] public string Sender { get; set; } = "User";
    public string ContentProtected { get; set; } = string.Empty;
    [MaxLength(10)] public string LanguageCode { get; set; } = "en";
    [MaxLength(120)] public string? DetectedTopic { get; set; }
    public UrgencyLevel UrgencyLevel { get; set; } = UrgencyLevel.NonEmergency;
    public bool EmergencyTriggered { get; set; }
    [MaxLength(400)] public string? TranslationWarning { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<MessageCitationEntity> Citations { get; set; } = [];
}

public class MessageCitationEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChatMessageId { get; set; }
    public ChatMessageEntity ChatMessage { get; set; } = null!;
    public Guid? DocumentVersionId { get; set; }
    public DocumentVersionEntity? DocumentVersion { get; set; }
    [MaxLength(300)] public string DocumentTitle { get; set; } = string.Empty;
    [MaxLength(200)] public string Institution { get; set; } = string.Empty;
    [MaxLength(40)] public string PublishedDateLabel { get; set; } = string.Empty;
    public SourceTier SourceTier { get; set; } = SourceTier.MedicalEducationResource;
    [MaxLength(1000)] public string Excerpt { get; set; } = string.Empty;
    public bool IsOutdatedWarning { get; set; }
}

// --- Public Medical Knowledge Base ---
public class MedicalSourceEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(200)] public string Name { get; set; } = string.Empty;
    public SourceTier SourceTier { get; set; }
    [MaxLength(500)] public string? BaseUrl { get; set; }
    [MaxLength(120)] public string LicenseType { get; set; } = "Public / Authorized";
    public bool IsTrusted { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class DocumentCategoryEntity
{
    public int Id { get; set; }
    [MaxLength(64)] public string Code { get; set; } = string.Empty;
    [MaxLength(120)] public string DefaultName { get; set; } = string.Empty;
}

public class MedicalTopicEntity
{
    public int Id { get; set; }
    [MaxLength(80)] public string Slug { get; set; } = string.Empty;
    [MaxLength(160)] public string NameEn { get; set; } = string.Empty;
    public bool IsEthiopianPriority { get; set; }
}

public class MedicalDocumentEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SourceId { get; set; }
    public MedicalSourceEntity Source { get; set; } = null!;
    public int CategoryId { get; set; }
    public DocumentCategoryEntity Category { get; set; } = null!;
    [MaxLength(300)] public string Title { get; set; } = string.Empty;
    [MaxLength(300)] public string Authors { get; set; } = string.Empty;
    [MaxLength(10)] public string LanguageCode { get; set; } = "en";
    [MaxLength(300)] public string TopicTags { get; set; } = string.Empty;
    [MaxLength(200)] public string CopyrightPermission { get; set; } = string.Empty;
    public bool IsTraditionalMedicine { get; set; }
    [MaxLength(500)] public string? SourceUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<DocumentVersionEntity> Versions { get; set; } = [];
}

public class DocumentVersionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MedicalDocumentId { get; set; }
    public MedicalDocumentEntity MedicalDocument { get; set; } = null!;
    public int VersionNumber { get; set; } = 1;
    [MaxLength(500)] public string FileStoragePath { get; set; } = string.Empty;
    [MaxLength(128)] public string FileHashSha256 { get; set; } = string.Empty;
    public DateOnly? PublishedDate { get; set; }
    public DateOnly? LastReviewedDate { get; set; }
    public DateOnly? RevisionDate { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.PendingReview;
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    [MaxLength(500)] public string? RejectionReason { get; set; }
    [MaxLength(40)] public string IndexingStatus { get; set; } = "Pending";
    public string? ExtractedPreviewText { get; set; }

    public ICollection<DocumentChunkEntity> Chunks { get; set; } = [];
}

public class DocumentChunkEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentVersionId { get; set; }
    public DocumentVersionEntity DocumentVersion { get; set; } = null!;
    public int ChunkIndex { get; set; }
    [MaxLength(200)] public string SectionHeading { get; set; } = string.Empty;
    public string ChunkText { get; set; } = string.Empty;
    [MaxLength(10)] public string LanguageCode { get; set; } = "en";
    public int TokenCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class EmbeddingReferenceEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentChunkId { get; set; }
    public DocumentChunkEntity DocumentChunk { get; set; } = null!;
    [MaxLength(120)] public string VectorStoreId { get; set; } = string.Empty;
    [MaxLength(120)] public string EmbeddingModelName { get; set; } = string.Empty;
    public int EmbeddingDimension { get; set; }
    public DateTimeOffset IndexedAt { get; set; } = DateTimeOffset.UtcNow;
}

// --- Multilingual Terminology & Review ---
public class TranslationDictionaryEntryEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(100)] public string TermKey { get; set; } = string.Empty;
    [MaxLength(10)] public string SourceLanguage { get; set; } = "en";
    [MaxLength(10)] public string TargetLanguage { get; set; } = "am";
    [MaxLength(200)] public string SourceTerm { get; set; } = string.Empty;
    [MaxLength(200)] public string TranslatedTerm { get; set; } = string.Empty;
    [MaxLength(100)] public string MedicalDomain { get; set; } = string.Empty;
    [MaxLength(400)] public string? SafetyNote { get; set; }

    public ICollection<ReviewedTranslationEntity> Reviews { get; set; } = [];
}

public class ReviewedTranslationEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DictionaryEntryId { get; set; }
    public TranslationDictionaryEntryEntity DictionaryEntry { get; set; } = null!;
    [MaxLength(40)] public string ReviewStatus { get; set; } = "Draft";
    public Guid? ReviewerUserId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public bool ConfidenceWarningRequired { get; set; }
}

// --- Healthcare Facilities & Appointments ---
public class HealthcareFacilityEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(200)] public string Name { get; set; } = string.Empty;
    [MaxLength(60)] public string FacilityType { get; set; } = "Hospital";
    [MaxLength(100)] public string City { get; set; } = string.Empty;
    [MaxLength(100)] public string Region { get; set; } = string.Empty;
    [MaxLength(300)] public string Address { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    [MaxLength(60)] public string? VerifiedPhone { get; set; }
    [MaxLength(120)] public string? VerifiedHours { get; set; }
    public bool IsParticipatingBooking { get; set; }
    public bool IsVerified { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    [MaxLength(300)] public string SourceNote { get; set; } = string.Empty;

    public ICollection<FacilityServiceEntity> Services { get; set; } = [];
}

public class FacilityServiceEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FacilityId { get; set; }
    public HealthcareFacilityEntity Facility { get; set; } = null!;
    [MaxLength(140)] public string ServiceName { get; set; } = string.Empty;
    public bool IsEmergencyCapable { get; set; }
}

public class AppointmentRequestEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public Guid FacilityId { get; set; }
    public HealthcareFacilityEntity Facility { get; set; } = null!;
    [MaxLength(140)] public string ServiceName { get; set; } = string.Empty;
    public DateTimeOffset RequestedDate { get; set; }
    [MaxLength(60)] public string Status { get; set; } = "PendingFacilityConfirmation";
    [MaxLength(500)] public string? NotesProtected { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

// --- Governance, Feedback & Operations ---
public class UserFeedbackEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public Guid? ChatMessageId { get; set; }
    [MaxLength(60)] public string FeedbackType { get; set; } = "Helpful";
    [MaxLength(1000)] public string? Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class AuditLogEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ActorUserId { get; set; }
    [MaxLength(100)] public string Action { get; set; } = string.Empty;
    [MaxLength(80)] public string EntityType { get; set; } = string.Empty;
    [MaxLength(120)] public string EntityId { get; set; } = string.Empty;
    [MaxLength(60)] public string Outcome { get; set; } = "Success";
    [MaxLength(128)] public string? IpAddressHash { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

public class SystemConfigurationEntity
{
    [Key, MaxLength(120)] public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool IsSensitive { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
