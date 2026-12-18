from typing import Optional
from fastapi import APIRouter, Header, HTTPException

from app.config import settings
from app.schemas import (
    IngestRequest,
    IngestResponse,
    RagQueryRequest,
    RagQueryResponse,
    SymptomAssessRequest,
    SymptomAssessResponse,
    TranslateMedicalRequest,
    TranslateMedicalResponse,
)
from document_processing.extractor import OCR_AVAILABLE, chunk_text, detect_language, extract_text_from_file
from embeddings.vector_store import VectorStore
from rag.pipeline import run_rag_query, run_symptom_assessment
from translation.medical_translator import translate_medical_text

router = APIRouter(prefix="/internal/v1")
vector_store = VectorStore(settings.local_vector_db_path)


def _verify_internal_token(token: Optional[str]) -> None:
    if settings.internal_token and not settings.internal_token.startswith("REPLACE_"):
        if token != settings.internal_token:
            raise HTTPException(status_code=401, detail="Invalid internal service token.")


@router.get("/health")
def health(x_internal_service_token: Optional[str] = Header(default=None)) -> dict:
    _verify_internal_token(x_internal_service_token)
    return {
        "status": "ok",
        "llm_configured": settings.llm_configured,
        "pgvector_configured": settings.pgvector_configured,
        "ocr_available": OCR_AVAILABLE,
    }


@router.post("/ingest", response_model=IngestResponse)
def ingest_document(req: IngestRequest, x_internal_service_token: Optional[str] = Header(default=None)) -> IngestResponse:
    _verify_internal_token(x_internal_service_token)
    try:
        text, ocr_used = extract_text_from_file(req.file_path, req.file_name)
    except Exception as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc

    detected_lang = detect_language(text, req.language_code)
    chunks = chunk_text(text, detected_lang)

    vector_store.upsert_chunks(
        document_version_id=req.document_version_id,
        title=req.title,
        institution=req.institution,
        published_date=req.published_date,
        source_tier=req.source_tier,
        chunks=[c.model_dump() for c in chunks],
    )

    return IngestResponse(
        document_version_id=req.document_version_id,
        detected_language=detected_lang,
        extracted_preview=text[:600],
        ocr_used=ocr_used,
        chunks=chunks,
    )


@router.post("/rag/query", response_model=RagQueryResponse)
async def rag_query(req: RagQueryRequest, x_internal_service_token: Optional[str] = Header(default=None)) -> RagQueryResponse:
    _verify_internal_token(x_internal_service_token)
    return await run_rag_query(req, vector_store)


@router.post("/symptoms/assess", response_model=SymptomAssessResponse)
async def assess_symptoms(req: SymptomAssessRequest, x_internal_service_token: Optional[str] = Header(default=None)) -> SymptomAssessResponse:
    _verify_internal_token(x_internal_service_token)
    return await run_symptom_assessment(req, vector_store)


@router.post("/translate/medical", response_model=TranslateMedicalResponse)
def translate_medical(req: TranslateMedicalRequest, x_internal_service_token: Optional[str] = Header(default=None)) -> TranslateMedicalResponse:
    _verify_internal_token(x_internal_service_token)
    translated, matched, warning = translate_medical_text(req.text, req.source_language, req.target_language)
    return TranslateMedicalResponse(
        translated_text=translated,
        matched_reviewed_terms=matched,
        uncertainty_warning=warning,
    )
