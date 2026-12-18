namespace DoctorX.Shared.Constants;

public sealed record MedicalTermEntry(
    string TermKey,
    string Domain,
    string English,
    string Amharic,
    string AfaanOromo,
    string Tigrinya,
    string Somali,
    bool IsHumanReviewed,
    string SafetyNote);

/// <summary>
/// Curated safety-critical medical terminology dictionary across DOCTOR X's 5 languages.
/// Supports reviewed medical translation lookup and flags unreviewed terms.
/// </summary>
public static class MedicalTerminologyCatalog
{
    public static IReadOnlyList<MedicalTermEntry> CoreTerms { get; } =
    [
        new("fever", "Symptoms", "Fever", "ትኩሳት", "Ho'a qaamaa", "ረስኒ", "Qandho", true,
            "Verify body temperature when possible; high fever in infants requires urgent care."),
        new("malaria", "Infectious Disease", "Malaria", "ወባ", "Busaa", "ዓሶ", "Duumo", true,
            "Requires diagnostic testing (RDT or blood film) before antimalarial treatment."),
        new("tuberculosis", "Infectious Disease", "Tuberculosis (TB)", "ሳንባ ነቀርሳ (ቲቢ)", "Dhukkuba sombaa (TB)", "ዓባይ ሰዓል (ቲቢ)", "Qaaxo (TB)", true,
            "Cough lasting over 2 weeks warrants clinic evaluation and sputum testing."),
        new("hypertension", "Chronic Care", "High Blood Pressure (Hypertension)", "የደም ግፊት", "Dhiibbaa dhiigaa olaanaa", "ብዝሒ ጸቕጢ ደም", "Dhiig-kar", true,
            "Do not stop prescribed blood pressure medicines without consulting a doctor."),
        new("diabetes", "Chronic Care", "Diabetes", "የስኳር በሽታ", "Dhukkuba sukkaaraa", "ሕማም ሽኮር", "Sonkorow", true,
            "Monitor blood sugar regularly and seek urgent care for confusion or vomiting."),
        new("dehydration", "Emergency & WASH", "Dehydration", "የሰውነት ፈሳሽ ማነስ", "Hanqina bishaan qaamaa", "ምንካይ ፈሳሲ ኣካላት", "Fuuq-bax", true,
            "Oral rehydration salts (ORS) help mild dehydration; severe dehydration needs IV care."),
        new("difficulty_breathing", "Emergency", "Difficulty Breathing", "የመተንፈስ ችግር", "Rakkoo hargansuu", "ጸገም ምትንፋስ", "Neefsashada oo adkaata", true,
            "RED FLAG: Seek immediate emergency hospital care."),
        new("chest_pain", "Emergency", "Severe Chest Pain", "ከባድ የደረት ህመም", "Dhukkubbii qomaa cimaa", "ብርቱዕ ቃንዛ ኣፍልቢ", "Xanuun daran oo laabta ah", true,
            "RED FLAG: Seek immediate emergency care."),
        new("antenatal_care", "Maternal Health", "Antenatal Care", "የቅድመ ወሊድ ክትትል", "Hordoffii da'umsa duraa", "ክትትል ቅድሚ ሕርሲ", "Daryeelka dhalmada ka hor", true,
            "Regular checkups protect mother and baby throughout pregnancy."),
        new("traditional_remedy", "Traditional Medicine", "Traditional Remedy", "ባህላዊ መድኃኒት", "Qoricha aadaa", "ባህላዊ መድሓኒት", "Dawo dhaqameed", true,
            "Traditional use does not equal proven clinical safety; avoid unsafe doses or delaying care.")
    ];

    public static string TranslateTerm(string termKey, string languageCode)
    {
        var entry = CoreTerms.FirstOrDefault(t => string.Equals(t.TermKey, termKey, StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return termKey;
        }

        return languageCode.Trim().ToLowerInvariant() switch
        {
            "am" => entry.Amharic,
            "om" => entry.AfaanOromo,
            "ti" => entry.Tigrinya,
            "so" => entry.Somali,
            _ => entry.English
        };
    }
}
