using System.Net.Http;
using System.Security.Claims;
using DoctorX.API.Configuration;
using DoctorX.API.Controllers;
using DoctorX.API.Services;
using DoctorX.Data.Context;
using DoctorX.Data.Entities;
using DoctorX.Data.Repositories;
using DoctorX.Shared.Constants;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DoctorX.Tests;

[TestClass]
public class BackendIntegrationTests
{
    private static DoctorXDbContext CreateInMemoryDb(string name)
    {
        var opts = new DbContextOptionsBuilder<DoctorXDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new DoctorXDbContext(opts);
    }

    [TestMethod]
    public async Task AuthController_ShouldRegisterLoginAndHashPassword()
    {
        await using var db = CreateInMemoryDb(nameof(AuthController_ShouldRegisterLoginAndHashPassword));
        await DbSeeder.SeedAsync(db);

        var jwt = new JwtTokenService(Options.Create(new JwtSettings
        {
            Issuer = "DoctorX.API",
            Audience = "DoctorX.Desktop",
            SigningKey = "TestSigningKeyWithMoreThanThirtyTwoCharacters123!",
            AccessTokenMinutes = 30
        }));
        var controller = new AuthController(db, jwt, new AuditService(db));

        var regRes = await controller.Register(
            new RegisterRequest("Abebe Bikila", "abebe@doctorx.test", "StrongPass1!", "am", "Addis Ababa"),
            CancellationToken.None);

        var okReg = regRes.Result as OkObjectResult;
        Assert.IsNotNull(okReg);
        var auth = okReg.Value as AuthResponse;
        Assert.IsNotNull(auth);
        Assert.IsTrue(auth.Success);
        Assert.IsFalse(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.AreEqual("am", auth.User?.PreferredLanguageCode);

        var storedUser = await db.Users.SingleAsync(u => u.Email == "abebe@doctorx.test");
        Assert.AreNotEqual("StrongPass1!", storedUser.PasswordHash);
        Assert.IsTrue(PasswordHasher.Verify("StrongPass1!", storedUser.PasswordHash));

        var loginRes = await controller.Login(new LoginRequest("abebe@doctorx.test", "StrongPass1!"), CancellationToken.None);
        Assert.IsInstanceOfType<OkObjectResult>(loginRes.Result);
    }

    [TestMethod]
    public async Task PatientLibrary_ShouldBlockUnapprovedDocuments_UntilReviewerApproves()
    {
        await using var db = CreateInMemoryDb(nameof(PatientLibrary_ShouldBlockUnapprovedDocuments_UntilReviewerApproves));
        await DbSeeder.SeedAsync(db);

        var source = await db.MedicalSources.FirstAsync();
        var cat = await db.DocumentCategories.FirstAsync();
        var doc = new MedicalDocumentEntity
        {
            Source = source,
            Category = cat,
            Title = "National Malaria Guideline 2025",
            Authors = "Ethiopian MoH",
            LanguageCode = "en"
        };
        var ver = new DocumentVersionEntity
        {
            MedicalDocument = doc,
            VersionNumber = 1,
            ApprovalStatus = ApprovalStatus.PendingReview,
            IndexingStatus = "IndexedPendingApproval",
            PublishedDate = new DateOnly(2025, 1, 15)
        };
        db.MedicalDocuments.Add(doc);
        db.DocumentVersions.Add(ver);
        await db.SaveChangesAsync();

        var libController = new LibraryController(db);
        var beforeApproval = ((OkObjectResult)(await libController.GetApprovedDocuments(null, null, null, CancellationToken.None)).Result!).Value as IReadOnlyList<MedicalDocumentDto>;
        Assert.IsNotNull(beforeApproval);
        Assert.IsEmpty(beforeApproval, "Unapproved documents must NOT appear in patient-facing library.");

        var reviewerId = Guid.NewGuid();
        var extOpts = Options.Create(new ExternalServicesSettings());
        var adminController = new AdminController(db, new AiServiceClient(new HttpClient(), extOpts), new AuditService(db), extOpts)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, reviewerId.ToString()),
                        new Claim(ClaimTypes.Role, nameof(UserRole.MedicalReviewer))
                    ], "Bearer"))
                }
            }
        };

        await adminController.ReviewDocument(ver.Id, new ApproveDocumentRequest(true, null, false), CancellationToken.None);

        var afterApproval = ((OkObjectResult)(await libController.GetApprovedDocuments(null, null, null, CancellationToken.None)).Result!).Value as IReadOnlyList<MedicalDocumentDto>;
        Assert.IsNotNull(afterApproval);
        Assert.HasCount(1, afterApproval);
        Assert.AreEqual(ApprovalStatus.Approved, afterApproval[0].ApprovalStatus);
    }

    [TestMethod]
    public async Task FacilitiesAndAppointments_ShouldNotInventPhoneNumbers_AndKeepPendingStatus()
    {
        await using var db = CreateInMemoryDb(nameof(FacilitiesAndAppointments_ShouldNotInventPhoneNumbers_AndKeepPendingStatus));
        await DbSeeder.SeedAsync(db);

        var extOpts = Options.Create(new ExternalServicesSettings());
        var facController = new FacilitiesController(db, new GooglePlacesService(new HttpClient(), extOpts));
        var searchRes = ((OkObjectResult)(await facController.Search("Addis Ababa", "Hospital", CancellationToken.None)).Result!).Value as FacilitySearchResponse;

        Assert.IsNotNull(searchRes);
        Assert.IsFalse(searchRes.GoogleMapsConfigured);
        Assert.IsGreaterThanOrEqualTo(2, searchRes.Facilities.Count);
        Assert.IsTrue(searchRes.Facilities.All(f => f.VerifiedPhone is null && f.VerifiedHours is null));

        var participating = searchRes.Facilities.First(f => f.IsParticipatingBooking);
        var userId = Guid.NewGuid();
        var apptController = new AppointmentsController(db, new AuditService(db))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Bearer"))
                }
            }
        };

        var created = ((OkObjectResult)(await apptController.RequestAppointment(
            new CreateAppointmentRequest(participating.Id, "General Outpatient Consultation", DateTimeOffset.UtcNow.AddDays(2), null),
            CancellationToken.None)).Result!).Value as AppointmentDto;

        Assert.IsNotNull(created);
        Assert.AreEqual("PendingFacilityConfirmation", created.Status);
    }

    [TestMethod]
    public void MedicalTerminologyCatalog_ShouldCoverAllFiveLanguages()
    {
        foreach (var lang in new[] { "en", "am", "om", "ti", "so" })
        {
            var term = MedicalTerminologyCatalog.TranslateTerm("malaria", lang);
            Assert.IsFalse(string.IsNullOrWhiteSpace(term));
        }
        Assert.AreEqual("ወባ", MedicalTerminologyCatalog.TranslateTerm("malaria", "am"));
        Assert.AreEqual("Busaa", MedicalTerminologyCatalog.TranslateTerm("malaria", "om"));
        Assert.AreEqual("ዓሶ", MedicalTerminologyCatalog.TranslateTerm("malaria", "ti"));
        Assert.AreEqual("Duumo", MedicalTerminologyCatalog.TranslateTerm("malaria", "so"));
    }
}
