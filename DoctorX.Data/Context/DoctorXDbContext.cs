using DoctorX.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DoctorX.Data.Context;

public sealed class DoctorXDbContext : DbContext
{
    public DoctorXDbContext(DbContextOptions<DoctorXDbContext> options) : base(options)
    {
    }

    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<RoleEntity> Roles => Set<RoleEntity>();
    public DbSet<PermissionEntity> Permissions => Set<PermissionEntity>();
    public DbSet<UserRoleEntity> UserRoles => Set<UserRoleEntity>();
    public DbSet<RolePermissionEntity> RolePermissions => Set<RolePermissionEntity>();
    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();

    public DbSet<ConversationEntity> Conversations => Set<ConversationEntity>();
    public DbSet<ChatMessageEntity> ChatMessages => Set<ChatMessageEntity>();
    public DbSet<MessageCitationEntity> MessageCitations => Set<MessageCitationEntity>();

    public DbSet<MedicalSourceEntity> MedicalSources => Set<MedicalSourceEntity>();
    public DbSet<DocumentCategoryEntity> DocumentCategories => Set<DocumentCategoryEntity>();
    public DbSet<MedicalTopicEntity> MedicalTopics => Set<MedicalTopicEntity>();
    public DbSet<MedicalDocumentEntity> MedicalDocuments => Set<MedicalDocumentEntity>();
    public DbSet<DocumentVersionEntity> DocumentVersions => Set<DocumentVersionEntity>();
    public DbSet<DocumentChunkEntity> DocumentChunks => Set<DocumentChunkEntity>();
    public DbSet<EmbeddingReferenceEntity> EmbeddingReferences => Set<EmbeddingReferenceEntity>();

    public DbSet<TranslationDictionaryEntryEntity> TranslationDictionaryEntries => Set<TranslationDictionaryEntryEntity>();
    public DbSet<ReviewedTranslationEntity> ReviewedTranslations => Set<ReviewedTranslationEntity>();

    public DbSet<HealthcareFacilityEntity> HealthcareFacilities => Set<HealthcareFacilityEntity>();
    public DbSet<FacilityServiceEntity> FacilityServices => Set<FacilityServiceEntity>();
    public DbSet<AppointmentRequestEntity> AppointmentRequests => Set<AppointmentRequestEntity>();

    public DbSet<UserFeedbackEntity> UserFeedback => Set<UserFeedbackEntity>();
    public DbSet<AuditLogEntity> AuditLogs => Set<AuditLogEntity>();
    public DbSet<SystemConfigurationEntity> SystemConfigurations => Set<SystemConfigurationEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Separate schemas for privacy isolation
        modelBuilder.Entity<UserEntity>().ToTable("Users", "identity").HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<RoleEntity>().ToTable("Roles", "identity").HasIndex(r => r.Name).IsUnique();
        modelBuilder.Entity<PermissionEntity>().ToTable("Permissions", "identity").HasIndex(p => p.Code).IsUnique();
        modelBuilder.Entity<UserRoleEntity>().ToTable("UserRoles", "identity").HasKey(ur => new { ur.UserId, ur.RoleId });
        modelBuilder.Entity<RolePermissionEntity>().ToTable("RolePermissions", "identity").HasKey(rp => new { rp.RoleId, rp.PermissionId });
        modelBuilder.Entity<RefreshTokenEntity>().ToTable("RefreshTokens", "identity");

        modelBuilder.Entity<ConversationEntity>().ToTable("Conversations", "private");
        modelBuilder.Entity<ChatMessageEntity>().ToTable("ChatMessages", "private");
        modelBuilder.Entity<MessageCitationEntity>().ToTable("MessageCitations", "private")
            .HasOne(c => c.DocumentVersion)
            .WithMany()
            .HasForeignKey(c => c.DocumentVersionId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<MedicalSourceEntity>().ToTable("MedicalSources", "knowledge");
        modelBuilder.Entity<DocumentCategoryEntity>().ToTable("DocumentCategories", "knowledge").HasIndex(c => c.Code).IsUnique();
        modelBuilder.Entity<MedicalTopicEntity>().ToTable("MedicalTopics", "knowledge").HasIndex(t => t.Slug).IsUnique();
        modelBuilder.Entity<MedicalDocumentEntity>().ToTable("MedicalDocuments", "knowledge");

        var versionEntity = modelBuilder.Entity<DocumentVersionEntity>().ToTable("DocumentVersions", "knowledge");
        versionEntity.HasIndex(v => new { v.ApprovalStatus, v.PublishedDate });

        modelBuilder.Entity<DocumentChunkEntity>().ToTable("DocumentChunks", "knowledge")
            .HasIndex(c => new { c.DocumentVersionId, c.ChunkIndex })
            .IsUnique();
        modelBuilder.Entity<EmbeddingReferenceEntity>().ToTable("EmbeddingReferences", "knowledge");

        modelBuilder.Entity<TranslationDictionaryEntryEntity>().ToTable("TranslationDictionaryEntries", "i18n")
            .HasIndex(t => new { t.TermKey, t.SourceLanguage, t.TargetLanguage })
            .IsUnique();
        modelBuilder.Entity<ReviewedTranslationEntity>().ToTable("ReviewedTranslations", "i18n");

        modelBuilder.Entity<HealthcareFacilityEntity>().ToTable("HealthcareFacilities", "services");
        modelBuilder.Entity<FacilityServiceEntity>().ToTable("FacilityServices", "services");
        modelBuilder.Entity<AppointmentRequestEntity>().ToTable("AppointmentRequests", "services")
            .HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<UserFeedbackEntity>().ToTable("UserFeedback", "ops");
        modelBuilder.Entity<AuditLogEntity>().ToTable("AuditLogs", "ops").HasIndex(a => a.Timestamp);
        modelBuilder.Entity<SystemConfigurationEntity>().ToTable("SystemConfigurations", "ops");
    }
}

/// <summary>
/// Allows `dotnet ef migrations` to scaffold SQL Server migrations cleanly at design time.
/// </summary>
public sealed class DoctorXDesignTimeFactory : IDesignTimeDbContextFactory<DoctorXDbContext>
{
    public DoctorXDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<DoctorXDbContext>();
        var conn = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                   ?? "Server=(localdb)\\MSSQLLocalDB;Database=DoctorXDb;Trusted_Connection=True;TrustServerCertificate=True;";
        optionsBuilder.UseSqlServer(conn);
        return new DoctorXDbContext(optionsBuilder.Options);
    }
}
