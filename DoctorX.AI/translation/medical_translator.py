from typing import Dict, List, Optional, Tuple

# Curated safety-reviewed multilingual medical terminology table
REVIEWED_TERMS: Dict[str, Dict[str, str]] = {
    "malaria": {"en": "Malaria", "am": "ወባ", "om": "Busaa", "ti": "ዓሶ", "so": "Duumo"},
    "fever": {"en": "Fever", "am": "ትኩሳት", "om": "Ho'a qaamaa", "ti": "ረስኒ", "so": "Qandho"},
    "tuberculosis": {"en": "Tuberculosis", "am": "ሳንባ ነቀርሳ (ቲቢ)", "om": "Dhukkuba sombaa (TB)", "ti": "ዓባይ ሰዓል (ቲቢ)", "so": "Qaaxo (TB)"},
    "hypertension": {"en": "High Blood Pressure", "am": "የደም ግፊት", "om": "Dhiibbaa dhiigaa olaanaa", "ti": "ብዝሒ ጸቕጢ ደም", "so": "Dhiig-kar"},
    "diabetes": {"en": "Diabetes", "am": "የስኳር በሽታ", "om": "Dhukkuba sukkaaraa", "ti": "ሕማም ሽኮር", "so": "Sonkorow"},
    "headache": {"en": "Headache", "am": "ራስ ምታት", "om": "Dhukkubbii mataa", "ti": "ሕማም ርእሲ", "so": "Madax xanuun"},
    "cough": {"en": "Cough", "am": "ሳል", "om": "Qufaa", "ti": "ሰዓል", "so": "Qufac"},
    "dehydration": {"en": "Dehydration", "am": "የሰውነት ፈሳሽ ማነስ", "om": "Hanqina bishaan qaamaa", "ti": "ምንካይ ፈሳሲ ኣካላት", "so": "Fuuq-bax"},
    "hospital": {"en": "Hospital / Health Center", "am": "ሆስፒታል / ጤና ጣቢያ", "om": "Hospitaala / Buufata Fayyaa", "ti": "ሆስፒታል / ማእከል ጥዕና", "so": "Isbitaal / Xarun Caafimaad"},
}


def normalize_query_to_english_keywords(text: str) -> str:
    """Expands non-English queries with reviewed English medical terms for cross-language retrieval."""
    lowered = text.lower()
    expansions: List[str] = []
    for key, translations in REVIEWED_TERMS.items():
        for lang_code, term in translations.items():
            if lang_code != "en" and term.lower() in lowered:
                expansions.append(f"{key} {translations['en']}")
    if expansions:
        return f"{text} ({' '.join(set(expansions))})"
    return text


def translate_medical_text(text: str, source_lang: str, target_lang: str) -> Tuple[str, List[str], Optional[str]]:
    if source_lang == target_lang:
        return text, [], None

    matched: List[str] = []
    translated = text
    for key, forms in REVIEWED_TERMS.items():
        src_term = forms.get(source_lang, forms["en"])
        tgt_term = forms.get(target_lang)
        if tgt_term and src_term.lower() in translated.lower():
            matched.append(f"{src_term} -> {tgt_term}")
            translated = f"{translated} [{tgt_term}]"

    warning: Optional[str] = None
    if not matched:
        warning = (
            f"Safety Notice: Full clinical translation into '{target_lang}' requires human medical reviewer verification. "
            "Showing original verified English source content alongside terminology safeguards."
        )
    else:
        warning = (
            f"Reviewed medical terms matched ({', '.join(matched)}). "
            "Always verify dosing or urgent instructions with a local healthcare professional."
        )
    return translated, matched, warning
