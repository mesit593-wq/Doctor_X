using System.Security.Claims;
using DoctorX.API.Services;
using DoctorX.Data.Context;
using DoctorX.Data.Entities;
using DoctorX.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DoctorX.API.Controllers;

[ApiController]
[Route("api/v1/facilities")]
public sealed class FacilitiesController : ControllerBase
{
    private readonly DoctorXDbContext _db;
    private readonly GooglePlacesService _places;

    public FacilitiesController(DoctorXDbContext db, GooglePlacesService places)
    {
        _db = db;
        _places = places;
    }

    [HttpGet("search")]
    public async Task<ActionResult<FacilitySearchResponse>> Search(
        [FromQuery] string? city,
        [FromQuery] string? facilityType,
        CancellationToken ct)
    {
        var cityTerm = city?.Trim() ?? string.Empty;
        var typeTerm = facilityType?.Trim() ?? "All";

        var dbQuery = _db.HealthcareFacilities.Include(f => f.Services).AsQueryable();
        if (!string.IsNullOrWhiteSpace(cityTerm))
        {
            dbQuery = dbQuery.Where(f => f.City.Contains(cityTerm) || f.Region.Contains(cityTerm) || f.Name.Contains(cityTerm));
        }

        if (!string.Equals(typeTerm, "All", StringComparison.OrdinalIgnoreCase))
        {
            dbQuery = dbQuery.Where(f => f.FacilityType == typeTerm);
        }

        var localResults = await dbQuery
            .Select(f => new HealthcareFacilityDto(
                f.Id, f.Name, f.FacilityType, f.City, f.Region, f.Address,
                f.Latitude, f.Longitude, f.VerifiedPhone, f.VerifiedHours,
                f.IsParticipatingBooking, f.IsVerified,
                f.Services.Select(s => s.ServiceName).ToList()))
            .ToListAsync(ct);

        var combined = localResults.ToList();
        if (_places.IsConfigured && !string.IsNullOrWhiteSpace(cityTerm))
        {
            var mapResults = await _places.SearchFacilitiesAsync(cityTerm, typeTerm, ct);
            combined.AddRange(mapResults);
        }

        var note = _places.IsConfigured
            ? "Google Maps Places API connected. Missing phone/hours indicate details not returned by the verified directory."
            : "Google Maps API key is not configured on the backend; showing local directory entries only. Unverified fields remain blank rather than invented.";

        return Ok(new FacilitySearchResponse(combined, _places.IsConfigured, note));
    }
}

[ApiController]
[Authorize]
[Route("api/v1/appointments")]
public sealed class AppointmentsController : ControllerBase
{
    private readonly DoctorXDbContext _db;
    private readonly AuditService _audit;

    public AppointmentsController(DoctorXDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AppointmentDto>>> GetMyAppointments(CancellationToken ct)
    {
        var userId = GetUserId();
        var items = await _db.AppointmentRequests
            .Include(a => a.Facility)
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AppointmentDto(
                a.Id, a.FacilityId, a.Facility.Name, a.ServiceName, a.RequestedDate, a.Status, a.NotesProtected, a.CreatedAt))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost]
    public async Task<ActionResult<AppointmentDto>> RequestAppointment([FromBody] CreateAppointmentRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var facility = await _db.HealthcareFacilities.FirstOrDefaultAsync(f => f.Id == request.FacilityId, ct);
        if (facility is null) return NotFound("Facility not found.");
        if (!facility.IsParticipatingBooking)
        {
            return BadRequest("This facility is not currently integrated for appointment requests.");
        }

        var appt = new AppointmentRequestEntity
        {
            UserId = userId,
            FacilityId = facility.Id,
            ServiceName = request.ServiceName.Trim(),
            RequestedDate = request.RequestedDate,
            Status = "PendingFacilityConfirmation", // Never claim confirmed unless facility confirms!
            NotesProtected = request.Notes?.Trim()
        };
        _db.AppointmentRequests.Add(appt);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(userId, "AppointmentRequested", "AppointmentRequest", appt.Id.ToString(), "PendingFacilityConfirmation", ct);

        return Ok(new AppointmentDto(appt.Id, facility.Id, facility.Name, appt.ServiceName, appt.RequestedDate, appt.Status, appt.NotesProtected, appt.CreatedAt));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> CancelAppointment(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var appt = await _db.AppointmentRequests.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, ct);
        if (appt is null) return NotFound();

        appt.Status = "Cancelled";
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(userId, "AppointmentCancelled", "AppointmentRequest", id.ToString(), "Success", ct);
        return NoContent();
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }
}
