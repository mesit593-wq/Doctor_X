using DoctorX.Data.Context;
using DoctorX.Data.Entities;
using DoctorX.Shared.Constants;
using DoctorX.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace DoctorX.Data.Repositories;

/// <summary>
/// Idempotently seeds structural reference data (roles, permissions, trusted source tiers,
/// medical terminology dictionary entries, and verified-pending facility stubs).
/// Never fabricates patient conversations, fake clinical approvals, or fake phone numbers.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(DoctorXDbContext db, CancellationToken cancellationToken = default)
    {
        if (!await db.Roles.AnyAsync(cancellationToken))
        {
            db.Roles.AddRange(
                new RoleEntity { Name = nameof(UserRole.RegularUser) },
                new RoleEntity { Name = nameof(UserRole.MedicalReviewer) },
                new RoleEntity { Name = nameof(UserRole.Administrator) });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.Permissions.AnyAsync(cancellationToken))
        {
            db.Permissions.AddRange(
                new PermissionEntity { Code = "chat.use", Description = "Use AI Health Chat and Symptom Checker" },
                new PermissionEntity { Code = "documents.upload", Description = "Upload authorized medical documents" },
                new PermissionEntity { Code = "documents.approve", Description = "Approve or reject clinical documents" },
                new PermissionEntity { Code = "translations.review", Description = "Review medical terminology translations" },
                new PermissionEntity { Code = "audit.view", Description = "View system audit logs" });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.MedicalSources.AnyAsync(cancellationToken))
        {
            db.MedicalSources.AddRange(
                new MedicalSourceEntity
                {
                    Name = "Ethiopian Ministry of Health (MoH)",
                    SourceTier = SourceTier.EthiopianMinistryOfHealth,
                    BaseUrl = "https://www.moh.gov.et",
                    LicenseType = "Official Government Publication"
                },
                new MedicalSourceEntity
                {
                    Name = "World Health Organization (WHO)",
                    SourceTier = SourceTier.WhoAndInternational,
                    BaseUrl = "https://www.who.int",
                    LicenseType = "Public International Guideline"
                },
                new MedicalSourceEntity
                {
                    Name = "Centers for Disease Control and Prevention (CDC)",
                    SourceTier = SourceTier.WhoAndInternational,
                    BaseUrl = "https://www.cdc.gov",
                    LicenseType = "Public Health Reference"
                },
                new MedicalSourceEntity
                {
                    Name = "MedlinePlus (U.S. National Library of Medicine)",
                    SourceTier = SourceTier.MedicalEducationResource,
                    BaseUrl = "https://medlineplus.gov",
                    LicenseType = "Public Patient Education"
                },
                new MedicalSourceEntity
                {
                    Name = "Ethiopian Traditional Health & Medicinal Plants Research",
                    SourceTier = SourceTier.TraditionalKnowledge,
                    LicenseType = "Academic / Cultural Research"
                });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.DocumentCategories.AnyAsync(cancellationToken))
        {
            db.DocumentCategories.AddRange(
                new DocumentCategoryEntity { Code = "infectious", DefaultName = "Infectious Disease" },
                new DocumentCategoryEntity { Code = "maternal_peds", DefaultName = "Maternal & Child Health" },
                new DocumentCategoryEntity { Code = "chronic", DefaultName = "Chronic Care & Nutrition" },
                new DocumentCategoryEntity { Code = "emergency", DefaultName = "First Aid & Emergency" },
                new DocumentCategoryEntity { Code = "traditional", DefaultName = "Traditional Health Research" },
                new DocumentCategoryEntity { Code = "guidelines", DefaultName = "National Clinical Guidelines" });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.MedicalTopics.AnyAsync(cancellationToken))
        {
            db.MedicalTopics.AddRange(
                new MedicalTopicEntity { Slug = "malaria", NameEn = "Malaria", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "tuberculosis", NameEn = "Tuberculosis", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "hiv-aids", NameEn = "HIV/AIDS", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "typhoid", NameEn = "Typhoid Fever", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "cholera", NameEn = "Cholera & Diarrheal Diseases", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "hypertension", NameEn = "Hypertension", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "diabetes", NameEn = "Diabetes", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "maternal-health", NameEn = "Maternal & Child Health", IsEthiopianPriority = true },
                new MedicalTopicEntity { Slug = "malnutrition", NameEn = "Malnutrition", IsEthiopianPriority = true });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.TranslationDictionaryEntries.AnyAsync(cancellationToken))
        {
            foreach (var term in MedicalTerminologyCatalog.CoreTerms)
            {
                foreach (var (lang, translated) in new[]
                {
                    ("am", term.Amharic),
                    ("om", term.AfaanOromo),
                    ("ti", term.Tigrinya),
                    ("so", term.Somali)
                })
                {
                    var entry = new TranslationDictionaryEntryEntity
                    {
                        TermKey = term.TermKey,
                        SourceLanguage = "en",
                        TargetLanguage = lang,
                        SourceTerm = term.English,
                        TranslatedTerm = translated,
                        MedicalDomain = term.Domain,
                        SafetyNote = term.SafetyNote
                    };
                    db.TranslationDictionaryEntries.Add(entry);
                    db.ReviewedTranslations.Add(new ReviewedTranslationEntity
                    {
                        DictionaryEntry = entry,
                        ReviewStatus = term.IsHumanReviewed ? "Approved" : "Draft",
                        ConfidenceWarningRequired = !term.IsHumanReviewed,
                        ReviewedAt = term.IsHumanReviewed ? DateTimeOffset.UtcNow : null
                    });
                }
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        // Public Ethiopian facility stubs: explicitly marked IsVerified=false with null phone/hours
        // so missing details are never invented.
        if (!await db.HealthcareFacilities.AnyAsync(cancellationToken))
        {
            var tikurAnbessa = new HealthcareFacilityEntity
            {
                Name = "Tikur Anbessa Specialized Hospital",
                FacilityType = "Hospital",
                City = "Addis Ababa",
                Region = "Addis Ababa",
                Address = "Lideta Sub-City, Addis Ababa (Verify exact entrance via Google Maps)",
                VerifiedPhone = null,
                VerifiedHours = null,
                IsParticipatingBooking = false,
                IsVerified = false,
                SourceNote = "Public referral hospital stub — verified phone/hours awaiting administrator verification or Google Maps Places API."
            };
            tikurAnbessa.Services.Add(new FacilityServiceEntity { ServiceName = "Emergency Care", IsEmergencyCapable = true });
            tikurAnbessa.Services.Add(new FacilityServiceEntity { ServiceName = "Internal Medicine", IsEmergencyCapable = false });

            var stPaul = new HealthcareFacilityEntity
            {
                Name = "St. Paul's Hospital Millennium Medical College",
                FacilityType = "Hospital",
                City = "Addis Ababa",
                Region = "Addis Ababa",
                Address = "Gulele Sub-City, Addis Ababa (Verify exact entrance via Google Maps)",
                VerifiedPhone = null,
                VerifiedHours = null,
                IsParticipatingBooking = true,
                IsVerified = false,
                SourceNote = "Public teaching hospital stub — verified phone/hours awaiting administrator verification or Google Maps Places API."
            };
            stPaul.Services.Add(new FacilityServiceEntity { ServiceName = "Maternal & Child Health", IsEmergencyCapable = true });
            stPaul.Services.Add(new FacilityServiceEntity { ServiceName = "General Outpatient Consultation", IsEmergencyCapable = false });

            db.HealthcareFacilities.AddRange(tikurAnbessa, stPaul);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
