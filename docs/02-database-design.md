# DOCTOR X – Database Design (SQL Server + Vector Store)

## 1. Storage Strategy

- **Primary Relational Database:** Microsoft SQL Server via Entity Framework Core (`DoctorX.Data`). Stores identities, RBAC, conversations, document metadata, approval workflows, medical terminology dictionaries, facilities, appointments, feedback, and audit logs.
- **Vector Retrieval Store:** PostgreSQL with `pgvector` managed by `DoctorX.AI`. Stores chunk embeddings keyed by `DocumentChunkId` and `DocumentVersionId`, synchronized with SQL Server approval status so unapproved or outdated chunks are never retrieved for patients.

---

## 2. Core Relational Tables & Relationships

### A. Identity, Security & Preferences
1. **`Users`**
   - `Id` (PK, `uniqueidentifier`), `Email` (unique index), `PasswordHash`, `FullName`, `PreferredLanguageCode` (`en`, `am`, `om`, `ti`, `so`, `sid`), `Region` (nullable), `AgeGroup` (nullable), `ConsentAcceptedAt`, `IsActive`, `CreatedAt`, `DeletedAt` (soft-delete + anonymization).
2. **`Roles`**
   - `Id` (PK, `int`), `Name` (`RegularUser`, `MedicalReviewer`, `Administrator`).
3. **`Permissions`** & **`RolePermissions`**
   - Fine-grained capabilities (`chat.use`, `documents.upload`, `documents.approve`, `translations.review`, `users.manage`, `audit.view`).
4. **`UserRoles`** (Many-to-Many join between `Users` and `Roles`).
5. **`RefreshTokens`**
   - `Id`, `UserId` (FK), `TokenHash`, `ExpiresAt`, `RevokedAt`, `DeviceInfo`.

### B. Conversations & Safety Logs (Private User Schema: `private`)
6. **`Conversations`**
   - `Id` (PK), `UserId` (FK), `Title`, `LanguageCode`, `IsArchived`, `CreatedAt`, `UpdatedAt`.
7. **`ChatMessages`**
   - `Id` (PK), `ConversationId` (FK), `Sender` (`User`, `Assistant`, `System`), `ContentEncrypted`, `LanguageCode`, `DetectedTopic`, `UrgencyLevel`, `EmergencyTriggered` (bit), `CreatedAt`.
8. **`MessageCitations`**
   - `Id` (PK), `ChatMessageId` (FK), `DocumentVersionId` (FK), `ChunkReference`, `RelevanceNote`.

### C. Medical Knowledge Base (Public Knowledge Schema: `knowledge`)
9. **`MedicalSources`**
   - `Id` (PK), `Name` (e.g., *Ethiopian Ministry of Health*, *WHO*), `SourceTier` (`1..7` priority ranking), `BaseUrl`, `LicenseType`, `IsTrusted`, `CreatedAt`.
10. **`DocumentCategories`**
    - `Id` (PK), `Code`, `DefaultName` (e.g., *Malaria*, *Pediatrics*, *Traditional Medicine*).
11. **`MedicalDocuments`**
    - `Id` (PK), `SourceId` (FK), `CategoryId` (FK), `Title`, `Authors`, `LanguageCode`, `TopicTags`, `CopyrightPermission`, `IsTraditionalMedicine` (bit), `CreatedAt`.
12. **`DocumentVersions`**
    - `Id` (PK), `MedicalDocumentId` (FK), `VersionNumber`, `FileStoragePath`, `FileHashSha256`, `PublishedDate`, `LastReviewedDate`, `RevisionDate`, `ApprovalStatus` (`PendingReview`, `Approved`, `Rejected`, `Outdated`), `ApprovedByUserId` (FK nullable), `ApprovedAt`, `RejectionReason`, `IndexingStatus` (`Queued`, `Indexed`, `Failed`).
13. **`MedicalTopics`**
    - `Id` (PK), `Slug`, `NameEn`, `IsEthiopianPriority` (bit).
14. **`DocumentChunks`**
    - `Id` (PK), `DocumentVersionId` (FK), `ChunkIndex`, `SectionHeading`, `ChunkText`, `LanguageCode`, `TokenCount`, `CreatedAt`.
15. **`EmbeddingReferences`**
    - `Id` (PK), `DocumentChunkId` (FK), `VectorStoreId`, `EmbeddingModelName`, `EmbeddingDimension`, `IndexedAt`.

### D. Multilingual & Medical Translation Safety (`i18n`)
16. **`TranslationDictionaries`**
    - `Id` (PK), `TermKey`, `SourceLanguage`, `TargetLanguage`, `SourceTerm`, `TranslatedTerm`, `MedicalDomain`, `SafetyNote`.
17. **`ReviewedTranslations`**
    - `Id` (PK), `DictionaryEntryId` (FK), `ReviewStatus` (`Draft`, `Reviewed`, `Approved`), `ReviewerUserId` (FK), `ReviewedAt`, `ConfidenceWarningRequired` (bit).

### E. Healthcare Services & Appointments (`services`)
18. **`HealthcareFacilities`**
    - `Id` (PK), `Name`, `FacilityType` (`Hospital`, `HealthCenter`, `Clinic`, `Pharmacy`, `Laboratory`), `City`, `Region`, `Address`, `Latitude`, `Longitude`, `VerifiedPhone`, `VerifiedHours`, `IsParticipatingBooking` (bit), `VerifiedAt`, `SourceNote`.
19. **`FacilityServices`**
    - `Id` (PK), `FacilityId` (FK), `ServiceName`, `IsEmergencyCapable` (bit).
20. **`AppointmentRequests`**
    - `Id` (PK), `UserId` (FK), `FacilityId` (FK), `ServiceId` (FK), `RequestedDate`, `Status` (`Requested`, `PendingFacilityConfirmation`, `Confirmed`, `Cancelled`), `NotesEncrypted`, `CreatedAt`.

### F. Governance, Feedback & Operations (`ops`)
21. **`UserFeedback`**
    - `Id` (PK), `UserId` (FK nullable), `ChatMessageId` (FK nullable), `FeedbackType` (`Helpful`, `Inaccurate`, `TranslationIssue`, `Bug`), `Comment`, `CreatedAt`.
22. **`AuditLogs`**
    - `Id` (PK), `ActorUserId` (FK nullable), `Action`, `EntityType`, `EntityId`, `Outcome`, `IpAddressHash`, `Timestamp`. (Never logs raw patient chat messages.)
23. **`SystemConfigurations`**
    - `Key` (PK), `Value`, `IsSensitive`, `UpdatedAt`.

---

## 3. Indexing & Constraints Summary
- Unique constraints on `Users.Email`, `Roles.Name`, `(DocumentVersionId, ChunkIndex)`, and `(TermKey, SourceLanguage, TargetLanguage)`.
- Filtered indexes on `DocumentVersions(ApprovalStatus, PublishedDate)` for fast retrieval of approved, non-outdated clinical sources.
- Cascade deletes disabled on audit and approval history to preserve medical accountability.
