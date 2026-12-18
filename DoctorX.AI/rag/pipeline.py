from typing import List, Optional, Tuple
import httpx

from app.config import settings
from app.schemas import (
    CitationSchema,
    RagQueryRequest,
    RagQueryResponse,
    SymptomAssessRequest,
    SymptomAssessResponse,
)
from embeddings.vector_store import RetrievedChunk, VectorStore
from safety.emergency import detect_emergency_flags
from safety.validator import INSUFFICIENT_EVIDENCE_MESSAGE, verify_and_rank_sources
from translation.medical_translator import normalize_query_to_english_keywords, translate_medical_text


async def _call_llm_if_configured(prompt: str) -> Optional[str]:
    if not settings.llm_configured:
        return None

    try:
        async with httpx.AsyncClient(timeout=20.0) as client:
            if settings.llm_provider == "gemini":
                url = (
                    f"https://generativelanguage.googleapis.com/v1beta/models/"
                    f"{settings.llm_model_name}:generateContent?key={settings.llm_api_key}"
                )
                resp = await client.post(
                    url,
                    json={"contents": [{"parts": [{"text": prompt}]}]},
                )
                if resp.status_code == 200:
                    data = resp.json()
                    return data["candidates"][0]["content"]["parts"][0]["text"]
            elif settings.llm_provider == "openai":
                resp = await client.post(
                    "https://api.openai.com/v1/chat/completions",
                    headers={"Authorization": f"Bearer {settings.llm_api_key}"},
                    json={
                        "model": settings.llm_model_name,
                        "messages": [{"role": "user", "content": prompt}],
                        "temperature": 0.2,
                    },
                )
                if resp.status_code == 200:
                    data = resp.json()
                    return data["choices"][0]["message"]["content"]
    except Exception:
        return None
    return None


def _prepare_rag_context(
    req: RagQueryRequest, store: VectorStore
) -> Tuple[Optional[RagQueryResponse], List[RetrievedChunk], List[CitationSchema], Optional[str], str]:
    red_flags = detect_emergency_flags(req.question)
    if red_flags:
        return (
            RagQueryResponse(
                answer=(
                    f"EMERGENCY WARNING ({', '.join(red_flags)}): Do not wait for an AI response. "
                    "Please seek immediate emergency medical care at the nearest hospital or emergency clinic."
                ),
                detected_topic="Emergency",
                urgency_level="Emergency",
                emergency_triggered=True,
            ),
            [],
            [],
            None,
            "",
        )

    expanded_query = normalize_query_to_english_keywords(req.question)
    chunks = store.search_approved(expanded_query, req.approved_version_ids, top_k=4)
    citations, conflict_warning = verify_and_rank_sources(chunks)

    if not chunks or not citations:
        return (
            RagQueryResponse(
                answer=INSUFFICIENT_EVIDENCE_MESSAGE,
                detected_topic="Unverified / Insufficient Evidence",
                urgency_level="NonEmergency",
                emergency_triggered=False,
                citations=[],
            ),
            [],
            [],
            None,
            "",
        )

    evidence_block = "\n\n".join(
        f"[Source Tier {c.source_tier} | {c.title} | {c.institution} | {c.published_date}]\n{c.chunk_text}"
        for c in chunks
    )
    llm_prompt = (
        "You are DOCTOR X, a cautious health information assistant. "
        "Answer using ONLY the verified medical excerpts below. Never invent diagnoses, prescription doses, or citations. "
        f"Respond clearly in language '{req.language_code}'.\n\nQuestion: {req.question}\n\nVerified Sources:\n{evidence_block}"
    )
    return None, chunks, citations, conflict_warning, llm_prompt


def _finalize_rag_response(
    req: RagQueryRequest,
    chunks: List[RetrievedChunk],
    citations: List[CitationSchema],
    conflict_warning: Optional[str],
    llm_answer: Optional[str],
) -> RagQueryResponse:
    if llm_answer:
        answer_text = llm_answer
    else:
        top_excerpts = "\n\n".join(f"• {c.document_title} ({c.institution}): {c.excerpt}" for c in citations[:2])
        answer_text = (
            "Grounded Medical Evidence Summary (LLM_API_KEY not configured — showing verified excerpts only):\n\n"
            f"{top_excerpts}\n\n"
            "Please consult a qualified healthcare professional for personal clinical evaluation."
        )

    if conflict_warning:
        answer_text = f"{answer_text}\n\n{conflict_warning}"

    _, _, trans_warning = translate_medical_text(answer_text, "en", req.language_code)

    return RagQueryResponse(
        answer=answer_text,
        detected_topic=chunks[0].section_heading,
        urgency_level="NonEmergency",
        emergency_triggered=False,
        translation_warning=trans_warning,
        citations=citations,
        conflict_warning=conflict_warning,
    )


def run_rag_query_sync(req: RagQueryRequest, store: VectorStore) -> RagQueryResponse:
    early, chunks, citations, conflict_warning, _ = _prepare_rag_context(req, store)
    if early is not None:
        return early
    return _finalize_rag_response(req, chunks, citations, conflict_warning, None)


async def run_rag_query(req: RagQueryRequest, store: VectorStore) -> RagQueryResponse:
    early, chunks, citations, conflict_warning, llm_prompt = _prepare_rag_context(req, store)
    if early is not None:
        return early
    llm_answer = await _call_llm_if_configured(llm_prompt)
    return _finalize_rag_response(req, chunks, citations, conflict_warning, llm_answer)


def run_symptom_assessment_sync(req: SymptomAssessRequest, store: VectorStore) -> SymptomAssessResponse:
    red_flags = detect_emergency_flags(req.symptoms_text)
    if red_flags:
        return SymptomAssessResponse(
            urgency_level="Emergency",
            emergency_triggered=True,
            emergency_banner_message=f"EMERGENCY WARNING ({', '.join(red_flags)}): Seek immediate emergency hospital care right now.",
            understanding_symptoms=f"Reported emergency warning symptoms: {', '.join(red_flags)}.",
            possible_explanations="Immediate clinical assessment is required before any educational differential discussion.",
            what_you_can_do="Go directly to the nearest emergency medical facility.",
            what_to_avoid="Do not delay care or wait for online advice.",
            warning_signs=", ".join(red_flags),
            when_to_visit_health_center="Immediately.",
            traditional_health_note=None,
            modern_medical_info="Emergency triage protocol activated.",
            citations=[],
            follow_up_questions=[],
        )

    expanded_query = normalize_query_to_english_keywords(req.symptoms_text)
    chunks = store.search_approved(expanded_query, req.approved_version_ids, top_k=4)
    citations, _ = verify_and_rank_sources(chunks)

    high_risk_group = any(g in req.age_group.lower() for g in ["child", "pregnant", "older"])
    urgency = "Urgent" if (req.severity.lower() == "severe" or high_risk_group) else "NonEmergency"
    modern_text = chunks[0].chunk_text[:300] if citations else INSUFFICIENT_EVIDENCE_MESSAGE

    return SymptomAssessResponse(
        urgency_level=urgency,
        emergency_triggered=False,
        emergency_banner_message="",
        understanding_symptoms=f"Symptoms: {req.symptoms_text} | Duration: {req.duration} | Severity: {req.severity} | Group: {req.age_group}.",
        possible_explanations=(
            "Multiple infectious or non-infectious conditions can present with similar symptoms; only a qualified clinician can confirm a diagnosis."
            if citations
            else INSUFFICIENT_EVIDENCE_MESSAGE
        ),
        what_you_can_do="Rest, maintain safe clean hydration, monitor temperature/symptoms, and arrange clinical evaluation if persistent.",
        what_to_avoid="Do not take unprescribed antibiotics/doses or stop prescribed chronic medications.",
        warning_signs="Seek emergency care immediately for breathing difficulty, severe chest pain, confusion, seizures, severe bleeding, or inability to keep fluids down.",
        when_to_visit_health_center="Promptly if severe, lasting more than 48–72 hours, or involving a child, pregnant person, or older adult.",
        traditional_health_note="Traditional supportive practices (such as warm clean fluids) must never replace diagnostic testing or medical evaluation.",
        modern_medical_info=modern_text,
        citations=citations,
        follow_up_questions=[
            "Are the symptoms getting better, staying the same, or worsening?",
            "Do you have a measured fever or any additional symptoms?",
        ],
    )


async def run_symptom_assessment(req: SymptomAssessRequest, store: VectorStore) -> SymptomAssessResponse:
    return run_symptom_assessment_sync(req, store)
