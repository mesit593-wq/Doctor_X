using DoctorX.Data.Context;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DoctorX.API.Controllers;

[ApiController]
[Route("api/v1/library")]
public sealed class LibraryController : ControllerBase
{
    private readonly DoctorXDbContext _db;

    public LibraryController(DoctorXDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Patient-facing Medical Library strictly exposes Approved, non-outdated document versions only.
    /// </summary>
    [HttpGet("documents")]
    public async Task<ActionResult<IReadOnlyList<MedicalDocumentDto>>> GetApprovedDocuments(
        [FromQuery] string? query,
        [FromQuery] string? category,
        [FromQuery] string? language,
        CancellationToken ct)
    {
        var q = _db.DocumentVersions
            .Include(v => v.MedicalDocument).ThenInclude(d => d.Source)
            .Include(v => v.MedicalDocument).ThenInclude(d => d.Category)
            .Where(v => v.ApprovalStatus == ApprovalStatus.Approved);

        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(v => v.MedicalDocument.Category.DefaultName == category);
        }

        if (!string.IsNullOrWhiteSpace(language) && !string.Equals(language, "All", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(v => v.MedicalDocument.LanguageCode == language);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(v =>
                v.MedicalDocument.Title.Contains(term) ||
                v.MedicalDocument.TopicTags.Contains(term) ||
                v.MedicalDocument.Authors.Contains(term));
        }

        var items = await q
            .OrderBy(v => v.MedicalDocument.Source.SourceTier)
            .ThenByDescending(v => v.PublishedDate)
            .Select(v => new MedicalDocumentDto(
                v.MedicalDocumentId,
                v.Id,
                v.MedicalDocument.Title,
                v.MedicalDocument.Authors,
                v.MedicalDocument.Source.Name,
                v.MedicalDocument.Category.DefaultName,
                v.MedicalDocument.LanguageCode,
                v.PublishedDate,
                v.LastReviewedDate,
                v.VersionNumber,
                v.MedicalDocument.Source.SourceTier,
                v.ApprovalStatus,
                v.IndexingStatus,
                v.ApprovalStatus == ApprovalStatus.Outdated,
                v.MedicalDocument.IsTraditionalMedicine,
                v.MedicalDocument.SourceUrl,
                v.ExtractedPreviewText))
            .ToListAsync(ct);

        return Ok(items);
    }
}

[ApiController]
[Route("api/v1/guidance")]
public sealed class GuidanceController : ControllerBase
{
    private static readonly IReadOnlyList<TraditionalModernGuidanceDto> CuratedTopics =
    [
        new("fever-malaria", "Fever & Malaria Care (Modern vs. Traditional)",
            "Prompt parasitological testing (RDT or microscopy) at a health facility and weight-based artemisinin-based combination therapy (ACT) prescribed by a clinician.",
            "Ethiopian Ministry of Health National Malaria Guidelines / WHO Malaria Guidelines",
            "Traditional herbal teas or bitter plant decoctions are sometimes used culturally for fever symptoms in communities.",
            "Insufficient clinical evidence supports traditional herbal preparations as standalone malaria treatment; delaying ACT risks severe or cerebral malaria.",
            "Never substitute herbal remedies for diagnostic testing or prescribed antimalarials, especially in children and pregnant women.",
            true),
        new("respiratory-cough", "Cough & Respiratory Symptoms (Modern vs. Traditional)",
            "Rest, clean hydration, and medical assessment if cough lasts >2 weeks (TB screening), or if fever, chest pain, or rapid breathing occurs.",
            "Ethiopian MoH National TB Guidelines / WHO Respiratory Care",
            "Warm water with honey (for adults and children over 1 year old) and ginger/thyme infusions are widely used for soothing throat irritation.",
            "Honey has modest clinical evidence for soothing cough in children >1 year and adults; most herbal remedies lack rigorous trial evidence for treating bacterial infections or TB.",
            "NEVER give honey to infants under 12 months (botulism risk). Persistent cough (>2 weeks) requires sputum/medical evaluation.",
            true),
        new("hypertension-lifestyle", "Blood Pressure Management (Modern vs. Traditional)",
            "Regular blood pressure monitoring, reduced dietary sodium, physical activity, and prescribed antihypertensive medication when indicated.",
            "WHO Hypertension Guidelines / Ethiopian NCD Protocol",
            "Dietary garlic, hibiscus infusions, and traditional low-salt fasting meals are part of Ethiopian dietary culture.",
            "Lifestyle salt reduction is strongly supported. Garlic/hibiscus may offer modest blood pressure support in some studies, but clinical evidence is insufficient to replace prescribed drugs.",
            "Do not stop prescribed blood pressure medicines. Some concentrated herbal extracts can interact with blood thinners or blood pressure drugs.",
            true)
    ];

    [HttpGet("topics")]
    public ActionResult<IReadOnlyList<TraditionalModernGuidanceDto>> GetTopics() => Ok(CuratedTopics);
}
