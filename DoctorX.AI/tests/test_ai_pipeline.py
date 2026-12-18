from app.schemas import IngestRequest, RagQueryRequest, SymptomAssessRequest
from document_processing.extractor import chunk_text, detect_language
from embeddings.vector_store import VectorStore
from rag.pipeline import run_rag_query_sync, run_symptom_assessment_sync
from routers.internal import health, ingest_document
from safety.validator import INSUFFICIENT_EVIDENCE_MESSAGE, is_document_outdated
from translation.medical_translator import translate_medical_text


def test_emergency_red_flag_interrupts_rag_and_symptoms(tmp_path):
    store = VectorStore(str(tmp_path / "vec.db"))
    rag_res = run_rag_query_sync(
        RagQueryRequest(question="I have severe chest pain and difficulty breathing", language_code="en", approved_version_ids=[]),
        store,
    )
    assert rag_res.emergency_triggered is True
    assert rag_res.urgency_level == "Emergency"

    sym_res = run_symptom_assessment_sync(
        SymptomAssessRequest(symptoms_text="sudden stroke face droop", language_code="en"),
        store,
    )
    assert sym_res.emergency_triggered is True
    assert sym_res.urgency_level == "Emergency"


def test_unapproved_documents_are_never_retrieved_and_fallback_is_enforced(tmp_path):
    store = VectorStore(str(tmp_path / "vec.db"))
    store.upsert_chunks(
        document_version_id="ver-unapproved",
        title="Malaria Clinical Protocol",
        institution="Ethiopian MoH",
        published_date="2025-01-01",
        source_tier=1,
        chunks=[{
            "chunk_index": 0,
            "section_heading": "Malaria",
            "chunk_text": "Malaria diagnosis requires rapid diagnostic testing or blood film microscopy.",
            "language_code": "en",
            "token_count": 10,
        }],
    )

    res_blocked = run_rag_query_sync(
        RagQueryRequest(question="How is malaria diagnosed?", language_code="en", approved_version_ids=[]),
        store,
    )
    assert res_blocked.answer == INSUFFICIENT_EVIDENCE_MESSAGE
    assert res_blocked.citations == []

    res_allowed = run_rag_query_sync(
        RagQueryRequest(question="How is malaria diagnosed?", language_code="en", approved_version_ids=["ver-unapproved"]),
        store,
    )
    assert len(res_allowed.citations) == 1
    assert res_allowed.citations[0].document_title == "Malaria Clinical Protocol"


def test_outdated_and_conflicting_sources_are_flagged(tmp_path):
    store = VectorStore(str(tmp_path / "vec.db"))
    assert is_document_outdated("2015-01-01") is True
    assert is_document_outdated("2025-06-01") is False

    store.upsert_chunks(
        document_version_id="ver-old",
        title="Older Guideline",
        institution="Regional Clinic",
        published_date="2016-01-01",
        source_tier=3,
        chunks=[{
            "chunk_index": 0,
            "section_heading": "Fever",
            "chunk_text": "Drug X is recommended as first-line for malaria fever.",
            "language_code": "en",
            "token_count": 10,
        }],
    )
    store.upsert_chunks(
        document_version_id="ver-moh",
        title="Current MoH Guideline",
        institution="Ethiopian MoH",
        published_date="2025-02-01",
        source_tier=1,
        chunks=[{
            "chunk_index": 0,
            "section_heading": "Fever",
            "chunk_text": "Drug X is contraindicated and not recommended for malaria fever.",
            "language_code": "en",
            "token_count": 10,
        }],
    )

    res = run_rag_query_sync(
        RagQueryRequest(question="Is Drug X recommended for malaria fever?", language_code="en", approved_version_ids=["ver-old", "ver-moh"]),
        store,
    )
    assert res.conflict_warning is not None
    assert res.citations[0].source_tier == 1
    assert any(c.is_outdated_warning for c in res.citations)


def test_multilingual_query_expansion_and_translation_safety(tmp_path):
    store = VectorStore(str(tmp_path / "vec.db"))
    store.upsert_chunks(
        document_version_id="ver-1",
        title="WHO Malaria Prevention",
        institution="WHO",
        published_date="2025-01-01",
        source_tier=2,
        chunks=[{
            "chunk_index": 0,
            "section_heading": "Malaria",
            "chunk_text": "Malaria is prevented using insecticide-treated mosquito nets and prompt fever testing.",
            "language_code": "en",
            "token_count": 12,
        }],
    )

    for lang, q in [("am", "ወባ ምንድን ነው?"), ("om", "Busaa maali?"), ("ti", "ዓሶ እንታይ እዩ?"), ("so", "Waa maxay duumo?")]:
        res = run_rag_query_sync(
            RagQueryRequest(question=q, language_code=lang, approved_version_ids=["ver-1"]),
            store,
        )
        assert len(res.citations) == 1

    translated, matched, warning = translate_medical_text("Malaria and fever require a hospital test", "en", "am")
    assert "ወባ" in translated
    assert len(matched) >= 2
    assert warning is not None


def test_chunking_language_detection_and_router_endpoints(tmp_path):
    assert detect_language("የወባ ምልክቶች ትኩሳት እና ራስ ምታት ናቸው") == "am"
    assert detect_language("Mallattoo fayyaa dhukkuba busaa") == "om"

    sample_file = tmp_path / "sample.txt"
    sample_file.write_text("# MALARIA\nMalaria prevention includes mosquito nets and early diagnosis.\n" * 20, encoding="utf-8")

    chunks = chunk_text(sample_file.read_text(encoding="utf-8"), "en", max_words=50, overlap_words=10)
    assert len(chunks) >= 2
    assert chunks[0].section_heading == "MALARIA"

    health_res = health(x_internal_service_token=None)
    assert health_res["status"] == "ok"

    ingest_res = ingest_document(
        IngestRequest(
            document_version_id="test-doc-1",
            file_name="sample.txt",
            file_path=str(sample_file),
            title="Sample Malaria Doc",
            institution="Ethiopian MoH",
            source_tier=1,
            language_code="en",
            published_date="2025-01-01",
        ),
        x_internal_service_token=None,
    )
    assert len(ingest_res.chunks) >= 2
