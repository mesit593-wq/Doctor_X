import os
import re
from typing import List, Tuple

from bs4 import BeautifulSoup
from docx import Document as DocxDocument
from pypdf import PdfReader

from app.schemas import ChunkSchema

try:
    import pytesseract  # type: ignore
    OCR_AVAILABLE = True
except Exception:
    OCR_AVAILABLE = False


def detect_language(text: str, fallback: str = "en") -> str:
    if not text:
        return fallback
    # Ethiopic Unicode block: Amharic / Tigrinya
    ethiopic_chars = sum(1 for ch in text if "\u1200" <= ch <= "\u137F")
    if ethiopic_chars > 5:
        if any(marker in text for marker in ["እዩ", "ን", "ምስ", "ኣብ"]):
            return "ti"
        return "am"

    lowered = text.lower()
    if any(w in lowered for w in ["fayyaa", "mallattoo", "dhukkuba", "qoricha"]):
        return "om"
    if any(w in lowered for w in ["caafimaad", "calaamad", "isbitaal", "dawo"]):
        return "so"
    return fallback or "en"


def extract_text_from_file(file_path: str, file_name: str) -> Tuple[str, bool]:
    ext = os.path.splitext(file_name)[1].lower()
    ocr_used = False

    if ext in (".txt", ".md"):
        with open(file_path, "r", encoding="utf-8", errors="ignore") as f:
            return f.read(), ocr_used

    if ext in (".html", ".htm"):
        with open(file_path, "r", encoding="utf-8", errors="ignore") as f:
            soup = BeautifulSoup(f.read(), "html.parser")
            return soup.get_text(separator="\n"), ocr_used

    if ext == ".docx":
        doc = DocxDocument(file_path)
        return "\n".join(p.text for p in doc.paragraphs if p.text.strip()), ocr_used

    if ext == ".pdf":
        reader = PdfReader(file_path)
        pages = [page.extract_text() or "" for page in reader.pages]
        combined = "\n".join(pages).strip()
        if not combined and OCR_AVAILABLE:
            ocr_used = True
        return combined, ocr_used

    raise ValueError(f"Unsupported file format: {ext}")


def chunk_text(text: str, language_code: str, max_words: int = 160, overlap_words: int = 30) -> List[ChunkSchema]:
    lines = [ln.strip() for ln in text.splitlines() if ln.strip()]
    if not lines:
        return []

    chunks: List[ChunkSchema] = []
    current_heading = "General"
    buffer_words: List[str] = []
    chunk_index = 0

    for line in lines:
        # Detect simple section headings (short title-case / uppercase / markdown headings)
        if line.startswith("#") or (len(line.split()) <= 8 and line.isupper()):
            current_heading = re.sub(r"^#+\s*", "", line)
            continue

        words = line.split()
        buffer_words.extend(words)

        while len(buffer_words) >= max_words:
            slice_words = buffer_words[:max_words]
            chunk_body = " ".join(slice_words)
            chunks.append(ChunkSchema(
                chunk_index=chunk_index,
                section_heading=current_heading,
                chunk_text=chunk_body,
                language_code=language_code,
                token_count=len(slice_words),
            ))
            chunk_index += 1
            buffer_words = buffer_words[max(1, max_words - overlap_words):]

    if buffer_words:
        chunks.append(ChunkSchema(
            chunk_index=chunk_index,
            section_heading=current_heading,
            chunk_text=" ".join(buffer_words),
            language_code=language_code,
            token_count=len(buffer_words),
        ))

    return chunks
