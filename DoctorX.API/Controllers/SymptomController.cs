using DoctorX.API.Services;
using DoctorX.Data.Context;
using DoctorX.Shared.Constants;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DoctorX.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/symptoms")]
public sealed class SymptomController : ControllerBase
{
    private readonly DoctorXDbContext _db;
    private readonly AiServiceClient _ai;

    public SymptomController(DoctorXDbContext db, AiServiceClient ai)
    {
        _db = db;
        _ai = ai;
    }

    [HttpPost("evaluate")]
    public async Task<ActionResult<SymptomEvaluationResponse>> Evaluate([FromBody] SymptomEvaluationRequest request, CancellationToken ct)
    {
        var redFlags = EmergencyGuidanceCatalog.DetectRedFlags(request.SymptomsText);
        if (redFlags.Count > 0)
        {
            var titles = string.Join(", ", redFlags.Select(f => f.DefaultTitle));
            return Ok(new SymptomEvaluationResponse(
                UrgencyLevel.Emergency,
                true,
                $"EMERGENCY WARNING SIGNS DETECTED ({titles}): Seek immediate emergency care at the nearest hospital.",
                $"Reported symptoms indicate potential urgent red flags: {titles}.",
                "Emergency symptoms require immediate in-person clinical evaluation; differential explanations are withheld so care is not delayed.",
                "Go to the nearest emergency hospital or seek emergency transport immediately.",
                "Do not wait at home, drive yourself if feeling faint/short of breath, or delay care for routine questioning.",
                string.Join("; ", redFlags.Select(f => f.DefaultTitle)),
                "Immediately — right now.",
                null,
                "Emergency triage guidance based on DOCTOR X Clinical Safety Red-Flag Rules.",
                [],
                []));
        }

        var approvedVersionIds = await _db.DocumentVersions
            .Where(v => v.ApprovalStatus == ApprovalStatus.Approved)
            .Select(v => v.Id)
            .ToListAsync(ct);

        var (connected, aiResult) = await _ai.AssessSymptomsAsync(request, approvedVersionIds, ct);
        if (connected && aiResult is not null)
        {
            return Ok(aiResult);
        }

        return Ok(new SymptomEvaluationResponse(
            UrgencyLevel.NonEmergency,
            false,
            string.Empty,
            $"Symptoms noted: {request.SymptomsText} (Duration: {request.Duration}, Severity: {request.Severity}, Group: {request.AgeGroup}).",
            "The AI & RAG symptom assessment service (DoctorX.AI) is currently offline, so specific grounded differential explanations cannot be retrieved.",
            "Stay hydrated, rest, monitor temperature and symptoms, and contact a nearby health center if symptoms persist or worsen.",
            "Do not take unprescribed antibiotics or stop any prescribed medications.",
            "Seek immediate care if difficulty breathing, chest pain, confusion, severe bleeding, or persistent high fever develops.",
            "Visit a health center promptly if symptoms worsen, last more than 2–3 days, or affect a young child, pregnant person, or older adult.",
            null,
            "I don't have enough reliable live AI retrieval data right now to evaluate further. Please consult a qualified healthcare professional.",
            [],
            []));
    }
}
