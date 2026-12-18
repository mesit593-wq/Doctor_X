from datetime import date
from typing import List, Optional, Tuple

from app.schemas import CitationSchema
from embeddings.vector_store import RetrievedChunk

INSUFFICIENT_EVIDENCE_MESSAGE = (
    "I don't have enough reliable medical information to answer this safely. "
    "Please consult a qualified healthcare professional."
)


def is_document_outdated(published_date_str: str, max_age_years: int = 5) -> bool:
    if not published_date_str or published_date_str == "Unspecified":
        return False
    try:
        pub = date.fromisoformat(published_date_str[:10])
        return (date.today() - pub).days > max_age_years * 365
    except ValueError:
        return False


def verify_and_rank_sources(chunks: List[RetrievedChunk]) -> Tuple[List[CitationSchema], Optional[str]]:
    """
    Applies DOCTOR X's 7-tier source authority priority, checks publication dates,
    and detects conflicting guidance across documents.
    """
    if not chunks:
        return [], None

    # Sort by source_tier ascending (1 = Ethiopian MoH highest) then score descending
    ranked = sorted(chunks, key=lambda c: (c.source_tier, -c.score))
    citations: List[CitationSchema] = []

    has_affirmative = False
    has_contraindication = False

    for ch in ranked:
        outdated = is_document_outdated(ch.published_date)
        lowered = ch.chunk_text.lower()
        if any(w in lowered for w in ["recommended", "first-line", "indicated"]):
            has_affirmative = True
        if any(w in lowered for w in ["contraindicated", "do not use", "avoid", "not recommended"]):
            has_contraindication = True

        citations.append(CitationSchema(
            document_version_id=ch.document_version_id,
            document_title=ch.title,
            institution=ch.institution,
            published_date=ch.published_date,
            source_tier=ch.source_tier,
            excerpt=ch.chunk_text[:260] + ("..." if len(ch.chunk_text) > 260 else ""),
            is_outdated_warning=outdated,
        ))

    conflict_warning: Optional[str] = None
    if len(ranked) > 1 and has_affirmative and has_contraindication:
        conflict_warning = (
            "Note: Retrieved medical sources contain differing clinical recommendations or cautions. "
            "Prioritizing current Ethiopian Ministry of Health / WHO guidelines; please confirm clinical decisions with a qualified professional."
        )

    return citations, conflict_warning
