using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;

namespace DoctorX.Desktop.Services;

public interface IHealthContentService
{
    IReadOnlyList<HealthTopicOverview> GetPriorityTopics();
    IReadOnlyList<AppNotificationItem> GetInitialNotices();
}

/// <summary>
/// Supplies Phase 1 local educational summaries on Ethiopian priority health topics
/// and transparent system notices. No fake diagnoses or fake patient statistics are included.
/// </summary>
public sealed class LocalHealthContentService : IHealthContentService
{
    private static readonly IReadOnlyList<HealthTopicOverview> Topics =
    [
        new("malaria", "Malaria Prevention & Recognition", "Infectious Disease",
            "Mosquito-borne parasitic illness common in lowland and seasonal transmission areas. Early testing and prompt medical care reduce severe complications.",
            "Sleep under insecticide-treated bed nets (ITNs), eliminate standing water around homes, and seek prompt diagnostic testing when fever develops.",
            "Visit a health center promptly for fever with chills, headache, or body aches; seek urgent care for confusion, severe weakness, dark urine, or breathing trouble.",
            SourceTier.EthiopianMinistryOfHealth, "Reference scope: Ethiopian MoH Malaria Guidelines / WHO (Full RAG index pending Phase 5)"),
        new("tb", "Tuberculosis (TB) Awareness", "Respiratory & Infectious",
            "Bacterial infection primarily affecting the lungs that spreads through respiratory droplets and requires complete supervised treatment.",
            "Ensure good indoor ventilation, cover coughs, and encourage household screening when a family member has prolonged cough.",
            "Visit a health facility if a cough lasts more than 2 weeks, especially with night sweats, weight loss, fever, or blood-tinged sputum.",
            SourceTier.EthiopianMinistryOfHealth, "Reference scope: National TB Program / WHO (Full RAG index pending Phase 5)"),
        new("maternal", "Maternal & Child Health", "Maternal & Pediatrics",
            "Regular antenatal care, skilled birth attendance, maternal nutrition, and childhood immunization protect mothers and newborns.",
            "Attend all scheduled antenatal checkups, take recommended iron/folate when prescribed by a clinician, and follow routine childhood vaccination schedules.",
            "Seek immediate care for vaginal bleeding, severe headache, blurred vision, high fever, severe abdominal pain, or reduced fetal movement.",
            SourceTier.EthiopianMinistryOfHealth, "Reference scope: Ethiopian MoH Maternal Health Guidelines (Full RAG index pending Phase 5)"),
        new("hypertension", "Hypertension (High Blood Pressure)", "Chronic Care",
            "Often has no early symptoms ('silent condition') but increases risk of stroke, heart disease, and kidney damage over time.",
            "Reduce excess salt intake, stay physically active, avoid tobacco, limit alcohol, and check blood pressure regularly.",
            "Seek emergency care if high blood pressure occurs with chest pain, severe headache, vision changes, chest tightness, or weakness on one side.",
            SourceTier.WhoAndInternational, "Reference scope: WHO Noncommunicable Disease Guidance (Full RAG index pending Phase 5)"),
        new("diabetes", "Diabetes & Healthy Nutrition", "Chronic Care & Nutrition",
            "Condition affecting blood sugar regulation. Balanced traditional and modern meals, activity, and regular clinical monitoring help prevent complications.",
            "Favor whole grains (such as teff/injera in balanced portions), legumes, vegetables, and clean water; limit sugary drinks and refined sweets.",
            "Seek prompt care for extreme thirst, frequent urination, unexplained weight loss, slow-healing foot sores, confusion, or fruity-smelling breath.",
            SourceTier.WhoAndInternational, "Reference scope: WHO / Ethiopian NCD Education (Full RAG index pending Phase 5)"),
        new("diarrhea", "Diarrheal Diseases & Cholera Prevention", "Water, Sanitation & Hygiene",
            "Acute watery diarrhea can cause rapid dehydration, especially in young children and older adults.",
            "Drink safe/boiled or treated water, wash hands with soap before eating and after toilet use, and prepare food hygienically.",
            "Seek urgent medical care if unable to keep fluids down, sunken eyes, extreme lethargy, blood in stool, or signs of severe dehydration.",
            SourceTier.EthiopianMinistryOfHealth, "Reference scope: Ethiopian Public Health Institute / WHO WASH Guidance")
    ];

    private static readonly IReadOnlyList<AppNotificationItem> Notices =
    [
        new("phase1-status", "Phase 1 Desktop Foundation Active",
            "Welcome to DOCTOR X Phase 1. Navigation, 5-language UI switching, Light/Dark themes, and offline Emergency Warning Signs are active. Backend API & AI RAG connect in Phases 3–6.",
            "Phase 1", false),
        new("safety-reminder", "Medical Safety Notice",
            "DOCTOR X provides educational health information only and never replaces qualified doctors, nurses, or pharmacists.",
            "Always Active", true)
    ];

    public IReadOnlyList<HealthTopicOverview> GetPriorityTopics() => Topics;
    public IReadOnlyList<AppNotificationItem> GetInitialNotices() => Notices;
}
