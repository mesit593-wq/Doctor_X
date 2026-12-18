namespace DoctorX.Shared.Constants;

public sealed record EmergencyWarningSign(
    string Id,
    string TitleKey,
    string DefaultTitle,
    string DefaultDescription,
    IReadOnlyList<string> TriggerKeywords);

/// <summary>
/// Offline-ready emergency red-flag reference so users receive immediate safety warnings
/// without waiting for AI or network connectivity.
/// </summary>
public static class EmergencyGuidanceCatalog
{
    public static IReadOnlyList<EmergencyWarningSign> WarningSigns { get; } =
    [
        new("breathing", "Emerg_Breathing_Title", "Difficulty Breathing",
            "Severe shortness of breath, gasping, inability to speak in full sentences, or bluish lips.",
            ["difficulty breathing", "can't breathe", "shortness of breath", "choking", "መተንፈስ", "afaan qabachuu"]),
        new("chest_pain", "Emerg_ChestPain_Title", "Severe Chest Pain or Pressure",
            "Crushing, squeezing, or spreading pain in the chest, arm, jaw, or upper back.",
            ["chest pain", "severe chest", "heart attack", "የደረት ህመም"]),
        new("unconscious", "Emerg_Unconscious_Title", "Loss of Consciousness or Seizures",
            "Fainting, unresponsiveness, confusion, or repeated seizures.",
            ["unconscious", "fainted", "seizure", "not waking", "ራስ መሳት"]),
        new("stroke", "Emerg_Stroke_Title", "Signs of Stroke (FAST)",
            "Sudden facial drooping, arm weakness on one side, or slurred/difficult speech.",
            ["stroke", "face droop", "slurred speech", "weakness one side"]),
        new("allergy", "Emerg_Allergy_Title", "Severe Allergic Reaction",
            "Swelling of face, tongue, or throat, hives with breathing trouble, or sudden dizziness.",
            ["allergic reaction", "anaphylaxis", "throat swelling", "tongue swelling"]),
        new("bleeding", "Emerg_Bleeding_Title", "Severe or Uncontrolled Bleeding",
            "Heavy bleeding that does not stop with firm direct pressure, vomiting blood, or coughing blood.",
            ["severe bleeding", "bleeding heavily", "vomiting blood", "coughing blood", "ደም መፍሰስ"]),
        new("pregnancy", "Emerg_Pregnancy_Title", "Serious Pregnancy Complications",
            "Vaginal bleeding, severe headache/blurred vision, severe abdominal pain, or seizures during pregnancy.",
            ["pregnant bleeding", "pregnancy emergency", "eclampsia", "severe headache pregnant"])
    ];

    public static IReadOnlyList<EmergencyWarningSign> DetectRedFlags(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return [];
        }

        var normalized = input.ToLowerInvariant();
        return WarningSigns
            .Where(sign => sign.TriggerKeywords.Any(k => normalized.Contains(k, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}
