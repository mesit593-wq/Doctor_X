from typing import List, Optional
from pydantic import BaseModel, Field


class IngestRequest(BaseModel):
    document_version_id: str
    file_name: str
    file_path: str
    title: str
    institution: str
    source_tier: int = 6
    language_code: str = "en"
    published_date: Optional[str] = None


class ChunkSchema(BaseModel):
    chunk_index: int
    section_heading: str
    chunk_text: str
    language_code: str
    token_count: int


class IngestResponse(BaseModel):
    document_version_id: str
    detected_language: str
    extracted_preview: str
    ocr_used: bool
    chunks: List[ChunkSchema]


class CitationSchema(BaseModel):
    document_version_id: Optional[str] = None
    document_title: str
    institution: str
    published_date: str
    source_tier: int
    excerpt: str
    is_outdated_warning: bool = False


class RagQueryRequest(BaseModel):
    question: str = Field(..., min_length=1)
    language_code: str = "en"
    approved_version_ids: List[str] = Field(default_factory=list)


class RagQueryResponse(BaseModel):
    answer: str
    detected_topic: Optional[str] = None
    urgency_level: str = "NonEmergency"
    emergency_triggered: bool = False
    translation_warning: Optional[str] = None
    citations: List[CitationSchema] = Field(default_factory=list)
    conflict_warning: Optional[str] = None


class SymptomAssessRequest(BaseModel):
    symptoms_text: str = Field(..., min_length=1)
    duration: str = "Unspecified"
    severity: str = "Mild"
    age_group: str = "Adult"
    additional_context: Optional[str] = None
    language_code: str = "en"
    approved_version_ids: List[str] = Field(default_factory=list)


class SymptomAssessResponse(BaseModel):
    urgency_level: str
    emergency_triggered: bool
    emergency_banner_message: str
    understanding_symptoms: str
    possible_explanations: str
    what_you_can_do: str
    what_to_avoid: str
    warning_signs: str
    when_to_visit_health_center: str
    traditional_health_note: Optional[str] = None
    modern_medical_info: str
    citations: List[CitationSchema] = Field(default_factory=list)
    follow_up_questions: List[str] = Field(default_factory=list)


class TranslateMedicalRequest(BaseModel):
    text: str
    source_language: str = "en"
    target_language: str = "am"


class TranslateMedicalResponse(BaseModel):
    translated_text: str
    matched_reviewed_terms: List[str]
    uncertainty_warning: Optional[str] = None
