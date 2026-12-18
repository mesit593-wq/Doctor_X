using System.Security.Claims;
using System.Security.Cryptography;
using DoctorX.API.Configuration;
using DoctorX.API.Services;
using DoctorX.Data.Context;
using DoctorX.Data.Entities;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DoctorX.API.Controllers;

[ApiController]
[Authorize(Roles = "Administrator,MedicalReviewer")]
[Route("api/v1/admin")]
public sealed class AdminController : ControllerBase
{
    private readonly DoctorXDbContext _db;
    private readonly AiServiceClient _ai;
    private readonly AuditService _audit;
    private readonly ExternalServicesSettings _settings;

    public AdminController(
        DoctorXDbContext db,
        AiServiceClient ai,
        AuditService audit,
        IOptions<ExternalServicesSettings> options)
    {
        _db = db;
        _ai = ai;
        _audit = audit;
        _settings = options.Value;
    }

    [HttpGet("documents")]
    public async Task<ActionResult<IReadOnlyList<MedicalDocumentDto>>> ListAllDocuments(CancellationToken ct)
    {
        var docs = await _db.DocumentVersions
            .Include(v => v.MedicalDocument).ThenInclude(d => d.Source)
            .Include(v => v.MedicalDocument).ThenInclude(d => d.Category)
            .OrderByDescending(v => v.MedicalDocument.CreatedAt)
            .Select(v => new MedicalDocumentDto(
                v.MedicalDocumentId, v.Id, v.MedicalDocument.Title, v.MedicalDocument.Authors,
                v.MedicalDocument.Source.Name, v.MedicalDocument.Category.DefaultName,
                v.MedicalDocument.LanguageCode, v.PublishedDate, v.LastReviewedDate,
                v.VersionNumber, v.MedicalDocument.Source.SourceTier,
                v.ApprovalStatus, v.IndexingStatus,
                v.ApprovalStatus == ApprovalStatus.Outdated,
                v.MedicalDocument.IsTraditionalMedicine,
                v.MedicalDocument.SourceUrl, v.ExtractedPreviewText))
            .ToListAsync(ct);

        return Ok(docs);
    }

    [HttpPost("documents/upload")]
    [RequestSizeLimit(30_000_000)]
    public async Task<ActionResult<MedicalDocumentDto>> UploadDocument(
        [FromForm] IFormFile file,
        [FromForm] string title,
        [FromForm] string authors,
        [FromForm] string institutionName,
        [FromForm] int categoryId,
        [FromForm] string languageCode,
        [FromForm] int sourceTier,
        [FromForm] bool isTraditionalMedicine,
        [FromForm] string? publishedDate,
        [FromForm] string? sourceUrl,
        CancellationToken ct)
    {
        var allowedExt = new[] { ".pdf", ".docx", ".txt", ".md", ".html", ".htm" };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExt.Contains(ext))
        {
            return BadRequest("Unsupported file type. Allowed: PDF, DOCX, TXT, MD, HTML.");
        }

        Directory.CreateDirectory(_settings.DocumentStorageDirectory);
        var versionId = Guid.NewGuid();
        var safeFileName = $"{versionId:N}{ext}";
        var fullPath = Path.Combine(_settings.DocumentStorageDirectory, safeFileName);

        await using (var fs = System.IO.File.Create(fullPath))
        {
            await file.CopyToAsync(fs, ct);
        }

        byte[] fileBytes = await System.IO.File.ReadAllBytesAsync(fullPath, ct);
        var sha256 = Convert.ToHexString(SHA256.HashData(fileBytes));

        var tierEnum = Enum.IsDefined(typeof(SourceTier), sourceTier) ? (SourceTier)sourceTier : SourceTier.MedicalEducationResource;
        var source = await _db.MedicalSources.FirstOrDefaultAsync(s => s.Name == institutionName, ct);
        if (source is null)
        {
            source = new MedicalSourceEntity { Name = institutionName.Trim(), SourceTier = tierEnum, IsTrusted = true };
            _db.MedicalSources.Add(source);
        }

        var category = await _db.DocumentCategories.FirstOrDefaultAsync(c => c.Id == categoryId, ct)
                       ?? await _db.DocumentCategories.FirstAsync(ct);

        DateOnly? parsedPubDate = DateOnly.TryParse(publishedDate, out var d) ? d : null;

        var doc = new MedicalDocumentEntity
        {
            Source = source,
            Category = category,
            Title = title.Trim(),
            Authors = authors.Trim(),
            LanguageCode = string.IsNullOrWhiteSpace(languageCode) ? "en" : languageCode.Trim().ToLowerInvariant(),
            IsTraditionalMedicine = isTraditionalMedicine,
            SourceUrl = sourceUrl,
            CopyrightPermission = "Authorized / Public Institutional Document"
        };

        var version = new DocumentVersionEntity
        {
            Id = versionId,
            MedicalDocument = doc,
            VersionNumber = 1,
            FileStoragePath = fullPath,
            FileHashSha256 = sha256,
            PublishedDate = parsedPubDate,
            ApprovalStatus = ApprovalStatus.PendingReview, // NEVER available to patients merely because uploaded!
            IndexingStatus = "Pending"
        };

        // Attempt extraction/chunking via DoctorX.AI
        var ingest = await _ai.IngestDocumentAsync(versionId, file.FileName, fullPath, doc.Title, source.Name, tierEnum, doc.LanguageCode, publishedDate, ct);
        if (ingest.Success)
        {
            version.ExtractedPreviewText = ingest.ExtractedPreview;
            version.IndexingStatus = "IndexedPendingApproval";
            foreach (var chunk in ingest.Chunks)
            {
                version.Chunks.Add(new DocumentChunkEntity
                {
                    ChunkIndex = chunk.ChunkIndex,
                    SectionHeading = chunk.SectionHeading,
                    ChunkText = chunk.ChunkText,
                    LanguageCode = chunk.LanguageCode,
                    TokenCount = chunk.TokenCount
                });
            }
        }
        else
        {
            version.IndexingStatus = "AiOfflinePendingExtraction";
        }

        _db.MedicalDocuments.Add(doc);
        _db.DocumentVersions.Add(version);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(GetUserId(), "DocumentUploaded", "DocumentVersion", version.Id.ToString(), version.IndexingStatus, ct);

        return Ok(new MedicalDocumentDto(
            doc.Id, version.Id, doc.Title, doc.Authors, source.Name, category.DefaultName,
            doc.LanguageCode, version.PublishedDate, version.LastReviewedDate, version.VersionNumber,
            source.SourceTier, version.ApprovalStatus, version.IndexingStatus, false, doc.IsTraditionalMedicine,
            doc.SourceUrl, version.ExtractedPreviewText));
    }

    [HttpPost("documents/{versionId:guid}/approve")]
    public async Task<IActionResult> ReviewDocument(Guid versionId, [FromBody] ApproveDocumentRequest request, CancellationToken ct)
    {
        var version = await _db.DocumentVersions.Include(v => v.MedicalDocument).FirstOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null) return NotFound();

        var reviewerId = GetUserId();
        version.ApprovalStatus = request.Approve ? ApprovalStatus.Approved : ApprovalStatus.Rejected;
        version.ApprovedByUserId = reviewerId;
        version.ApprovedAt = DateTimeOffset.UtcNow;
        version.LastReviewedDate = DateOnly.FromDateTime(DateTime.UtcNow);
        version.RejectionReason = request.Approve ? null : request.RejectionReason;

        if (request.Approve && request.MarkPreviousOutdated)
        {
            var previous = await _db.DocumentVersions
                .Where(v => v.MedicalDocumentId == version.MedicalDocumentId && v.Id != version.Id && v.ApprovalStatus == ApprovalStatus.Approved)
                .ToListAsync(ct);
            foreach (var prev in previous)
            {
                prev.ApprovalStatus = ApprovalStatus.Outdated;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(reviewerId, request.Approve ? "DocumentApproved" : "DocumentRejected", "DocumentVersion", versionId.ToString(), "Success", ct);
        return Ok();
    }

    [HttpGet("translations")]
    public async Task<ActionResult<IReadOnlyList<TranslationReviewDto>>> GetTranslations(CancellationToken ct)
    {
        var items = await _db.ReviewedTranslations
            .Include(r => r.DictionaryEntry)
            .OrderBy(r => r.DictionaryEntry.TermKey)
            .Select(r => new TranslationReviewDto(
                r.Id, r.DictionaryEntry.TermKey, r.DictionaryEntry.MedicalDomain,
                r.DictionaryEntry.SourceLanguage, r.DictionaryEntry.TargetLanguage,
                r.DictionaryEntry.SourceTerm, r.DictionaryEntry.TranslatedTerm,
                r.ReviewStatus, r.ConfidenceWarningRequired, r.DictionaryEntry.SafetyNote))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("translations/{reviewId:guid}/review")]
    public async Task<IActionResult> ReviewTranslation(Guid reviewId, [FromBody] UpdateTranslationReviewRequest request, CancellationToken ct)
    {
        var review = await _db.ReviewedTranslations.Include(r => r.DictionaryEntry).FirstOrDefaultAsync(r => r.Id == reviewId, ct);
        if (review is null) return NotFound();

        review.DictionaryEntry.TranslatedTerm = request.TranslatedTerm.Trim();
        review.DictionaryEntry.SafetyNote = request.SafetyNote;
        review.ReviewStatus = request.Approve ? "Approved" : "NeedsRevision";
        review.ConfidenceWarningRequired = request.ConfidenceWarningRequired;
        review.ReviewerUserId = GetUserId();
        review.ReviewedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(GetUserId(), "TranslationReviewed", "ReviewedTranslation", reviewId.ToString(), review.ReviewStatus, ct);
        return Ok();
    }

    [HttpGet("audit-logs")]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> GetAuditLogs(CancellationToken ct)
    {
        var logs = await _db.AuditLogs
            .OrderByDescending(a => a.Timestamp)
            .Take(100)
            .Select(a => new AuditLogDto(a.Id, a.Action, a.EntityType, a.EntityId, a.Outcome, a.Timestamp))
            .ToListAsync(ct);
        return Ok(logs);
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }
}

[ApiController]
[Route("api/v1/health")]
public sealed class HealthController : ControllerBase
{
    private readonly DoctorXDbContext _db;
    private readonly AiServiceClient _ai;
    private readonly GooglePlacesService _places;
    private readonly ExternalServicesSettings _settings;

    public HealthController(
        DoctorXDbContext db,
        AiServiceClient ai,
        GooglePlacesService places,
        IOptions<ExternalServicesSettings> options)
    {
        _db = db;
        _ai = ai;
        _places = places;
        _settings = options.Value;
    }

    [HttpGet]
    public async Task<ActionResult<SystemHealthDto>> GetHealth(CancellationToken ct)
    {
        bool dbOk = false;
        int approved = 0, pending = 0, failed = 0;

        try
        {
            dbOk = await _db.Database.CanConnectAsync(ct);
            if (dbOk)
            {
                approved = await _db.DocumentVersions.CountAsync(v => v.ApprovalStatus == ApprovalStatus.Approved, ct);
                pending = await _db.DocumentVersions.CountAsync(v => v.ApprovalStatus == ApprovalStatus.PendingReview, ct);
                failed = await _db.DocumentVersions.CountAsync(v => v.IndexingStatus.Contains("Failed"), ct);
            }
        }
        catch
        {
            dbOk = false;
        }

        var aiHealth = await _ai.GetHealthAsync(ct);
        bool searchConfigured = !string.IsNullOrWhiteSpace(_settings.GoogleSearchApiKey) &&
                                !_settings.GoogleSearchApiKey.StartsWith("REPLACE_", StringComparison.OrdinalIgnoreCase);

        return Ok(new SystemHealthDto(
            dbOk,
            aiHealth.Reachable,
            aiHealth.LlmConfigured,
            _places.IsConfigured,
            searchConfigured,
            aiHealth.OcrAvailable,
            approved,
            pending,
            failed));
    }
}
