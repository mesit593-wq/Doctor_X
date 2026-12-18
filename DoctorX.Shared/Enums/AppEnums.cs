namespace DoctorX.Shared.Enums;

/// <summary>
/// Application navigation destinations in the DOCTOR X desktop shell.
/// </summary>
public enum NavRoute
{
    Dashboard,
    AiChat,
    SymptomChecker,
    MedicalLibrary,
    TraditionalAndModern,
    HealthcareFinder,
    Appointments,
    ConversationHistory,
    Profile,
    Settings,
    AdminPortal
}

public enum UserRole
{
    RegularUser,
    MedicalReviewer,
    Administrator
}

public enum UrgencyLevel
{
    NonEmergency,
    Urgent,
    Emergency
}

public enum ApprovalStatus
{
    PendingReview,
    Approved,
    Rejected,
    Outdated
}

public enum SourceTier
{
    EthiopianMinistryOfHealth = 1,
    WhoAndInternational = 2,
    ApprovedHospitalProtocol = 3,
    PeerReviewedResearch = 4,
    MedicalTextbook = 5,
    MedicalEducationResource = 6,
    TraditionalKnowledge = 7
}

public enum AppThemeMode
{
    Light,
    Dark
}

public enum FontScalePreset
{
    Compact,
    Standard,
    AccessibleLarge
}
