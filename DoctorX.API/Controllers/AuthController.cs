using System.Security.Claims;
using DoctorX.API.Services;
using DoctorX.Data.Context;
using DoctorX.Data.Entities;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DoctorX.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly DoctorXDbContext _db;
    private readonly JwtTokenService _jwt;
    private readonly AuditService _audit;

    public AuthController(DoctorXDbContext db, JwtTokenService jwt, AuditService audit)
    {
        _db = db;
        _jwt = jwt;
        _audit = audit;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(email) || request.Password.Length < 8)
        {
            return BadRequest(new AuthResponse(false, null, null, null, null, "Invalid registration input. Password must be at least 8 characters."));
        }

        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return Conflict(new AuthResponse(false, null, null, null, null, "An account with this email already exists."));
        }

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == nameof(UserRole.RegularUser), ct)
                   ?? new RoleEntity { Name = nameof(UserRole.RegularUser) };

        var user = new UserEntity
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = PasswordHasher.Hash(request.Password),
            PreferredLanguageCode = string.IsNullOrWhiteSpace(request.PreferredLanguageCode) ? "en" : request.PreferredLanguageCode.Trim().ToLowerInvariant(),
            Region = request.Region?.Trim(),
            ConsentAcceptedAt = DateTimeOffset.UtcNow
        };
        user.UserRoles.Add(new UserRoleEntity { User = user, Role = role });

        var rawRefresh = JwtTokenService.GenerateRefreshToken();
        _db.Users.Add(user);
        _db.RefreshTokens.Add(new RefreshTokenEntity
        {
            User = user,
            TokenHash = JwtTokenService.HashToken(rawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(14)
        });
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(user.Id, "UserRegistered", "User", user.Id.ToString(), "Success", ct);

        var (token, exp) = _jwt.CreateAccessToken(user, [UserRole.RegularUser]);
        return Ok(new AuthResponse(true, token, rawRefresh, exp, MapProfile(user, UserRole.RegularUser), null));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email == email && u.IsActive && u.DeletedAt == null, ct);

        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            await _audit.LogAsync(null, "LoginFailed", "User", email, "Unauthorized", ct);
            return Unauthorized(new AuthResponse(false, null, null, null, null, "Invalid email or password."));
        }

        var roles = user.UserRoles
            .Select(r => Enum.TryParse<UserRole>(r.Role.Name, out var parsed) ? parsed : UserRole.RegularUser)
            .ToList();
        if (roles.Count == 0) roles.Add(UserRole.RegularUser);

        var rawRefresh = JwtTokenService.GenerateRefreshToken();
        _db.RefreshTokens.Add(new RefreshTokenEntity
        {
            UserId = user.Id,
            TokenHash = JwtTokenService.HashToken(rawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(14)
        });
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(user.Id, "UserLoggedIn", "User", user.Id.ToString(), "Success", ct);

        var (token, exp) = _jwt.CreateAccessToken(user, roles);
        return Ok(new AuthResponse(true, token, rawRefresh, exp, MapProfile(user, roles[0]), null));
    }

    [Authorize]
    [HttpGet("profile")]
    public async Task<ActionResult<UserProfileDto>> GetProfile(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var user = await _db.Users
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);

        if (user is null) return NotFound();
        var primaryRole = user.UserRoles.Select(r => Enum.TryParse<UserRole>(r.Role.Name, out var pr) ? pr : UserRole.RegularUser).FirstOrDefault();
        return Ok(MapProfile(user, primaryRole));
    }

    [Authorize]
    [HttpPut("profile")]
    public async Task<ActionResult<UserProfileDto>> UpdateProfile([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var user = await _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(request.FullName)) user.FullName = request.FullName.Trim();
        if (!string.IsNullOrWhiteSpace(request.PreferredLanguageCode)) user.PreferredLanguageCode = request.PreferredLanguageCode.Trim().ToLowerInvariant();
        user.Region = request.Region?.Trim();

        await _db.SaveChangesAsync(ct);
        var role = user.UserRoles.Select(r => Enum.TryParse<UserRole>(r.Role.Name, out var pr) ? pr : UserRole.RegularUser).FirstOrDefault();
        return Ok(MapProfile(user, role));
    }

    [Authorize]
    [HttpDelete("account")]
    public async Task<IActionResult> DeleteOwnAccount(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return NotFound();

        // Privacy data deletion / anonymization
        user.IsActive = false;
        user.DeletedAt = DateTimeOffset.UtcNow;
        user.FullName = "Deleted User";
        user.Email = $"deleted-{user.Id:N}@redacted.local";
        user.Region = null;

        var convs = await _db.Conversations.Where(c => c.UserId == userId).ToListAsync(ct);
        _db.Conversations.RemoveRange(convs);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(userId, "AccountDeleted", "User", userId.ToString(), "Success", ct);
        return NoContent();
    }

    private Guid GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }

    private static UserProfileDto MapProfile(UserEntity u, UserRole role) =>
        new(u.Id, u.FullName, u.Email, u.PreferredLanguageCode, u.Region, role, u.ConsentAcceptedAt.HasValue);
}
