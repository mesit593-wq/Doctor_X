from typing import List

EMERGENCY_PATTERNS = [
    ("Difficulty Breathing", ["difficulty breathing", "can't breathe", "shortness of breath", "choking", "መተንፈስ", "rakkoo hargansuu", "ጸገም ምትንፋስ", "neefsashada"]),
    ("Severe Chest Pain", ["chest pain", "severe chest", "heart attack", "የደረት ህመም", "dhukkubbii qomaa", "ቃንዛ ኣፍልቢ"]),
    ("Loss of Consciousness or Seizure", ["unconscious", "fainted", "seizure", "not waking", "ራስ መሳት"]),
    ("Signs of Stroke", ["stroke", "face droop", "slurred speech", "weakness on one side"]),
    ("Severe Allergic Reaction", ["anaphylaxis", "throat swelling", "tongue swelling", "severe allergic"]),
    ("Severe Bleeding", ["severe bleeding", "bleeding heavily", "vomiting blood", "coughing blood", "ደም መፍሰስ"]),
    ("Serious Pregnancy Complications", ["pregnant bleeding", "pregnancy emergency", "eclampsia", "blurred vision pregnant"]),
]


def detect_emergency_flags(text: str) -> List[str]:
    if not text:
        return []
    lowered = text.lower()
    matched: List[str] = []
    for label, keywords in EMERGENCY_PATTERNS:
        if any(k in lowered for k in keywords):
            matched.append(label)
    return matched
