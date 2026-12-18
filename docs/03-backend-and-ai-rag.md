# DOCTOR X – Backend Communication & AI/RAG Architecture

## 1. Backend Communication Design (`DoctorX.Desktop` <-> `DoctorX.API` <-> `DoctorX.AI`)

All communication uses HTTPS with TLS 1.2+, JSON payloads, correlation IDs (`X-Correlation-Id`), and strict timeouts/cancellation tokens.

### Desktop -> Main API (`DoctorX.API`)
- **Auth:** `POST /api/v1/auth/register`, `POST /api/v1/auth/login`, `POST /api/v1/auth/refresh`, `POST /api/v1/auth/logout`
- **Chat:** `POST /api/v1/chat/conversations`, `GET /api/v1/chat/conversations`, `POST /api/v1/chat/conversations/{id}/messages`, `DELETE /api/v1/chat/conversations/{id}`
- **Symptom Checker:** `POST /api/v1/symptoms/evaluate` (runs immediate red-flag check before AI reasoning)
- **Medical Library:** `GET /api/v1/library/documents`, `GET /api/v1/library/documents/{id}`
- **Traditional & Modern Medicine:** `GET /api/v1/guidance/topics`
- **Healthcare Facilities & Appointments:** `GET /api/v1/facilities/search`, `POST /api/v1/appointments`, `DELETE /api/v1/appointments/{id}`
- **Admin & Reviewer Portal:** `POST /api/v1/admin/documents/upload`, `POST /api/v1/admin/documents/{versionId}/approve`, `POST /api/v1/admin/translations/{id}/review`, `GET /api/v1/admin/audit-logs`, `GET /api/v1/admin/health`

### Main API (`DoctorX.API`) -> AI Service (`DoctorX.AI`)
Authenticated via internal service-to-service API key/mTLS header (`X-Internal-Service-Token`):
- `POST /internal/v1/ingest` – Extracts text (PDF, DOCX, HTML) + OCR, detects language, chunks text, generates embeddings, returns metadata & chunk IDs.
- `POST /internal/v1/rag/query` – Executes multilingual RAG with source-priority ranking, conflict/date checking, and citation validation.
- `POST /internal/v1/symptoms/assess` – Structured symptom analysis + mandatory emergency red-flag classifier.
- `POST /internal/v1/translate/medical` – Dictionary-grounded medical translation with uncertainty warnings.
- `GET /internal/v1/health` – Reports LLM, embedding model, OCR engine, and vector store readiness.

---

## 2. AI & RAG Architecture (`DoctorX.AI`)

### Step-by-Step RAG Pipeline
1. **Language Detection & Normalization:** Identify `en`, `am`, `om`, `ti`, `so` (or `sid`) and normalize Unicode (Ethiopic NFC).
2. **Pre-RAG Emergency Red-Flag Gate:** Rule + semantic check for breathing difficulty, severe chest pain, unconsciousness, stroke signs, severe bleeding, anaphylaxis, or obstetric emergencies. If triggered, return immediate emergency guidance without waiting for LLM generation.
3. **Medical Topic & Query Translation:** Map key clinical terms via the reviewed `TranslationDictionaries` table and generate multilingual retrieval queries so an Amharic question can retrieve English/Amharic Ethiopian Ministry of Health & WHO documents.
4. **Approved-Only Vector + Keyword Hybrid Search:** Query `pgvector` filtered strictly to `approval_status = 'Approved'` and `is_outdated = false`.
5. **Source Verification & Conflict Resolution Engine:**
   Rank retrieved chunks using the 7-tier clinical authority hierarchy:
   1. Current Ethiopian Ministry of Health (MoH) guidelines
   2. Current WHO & recognized international guidelines (CDC, NHS)
   3. Approved hospital & health-center protocols
   4. Peer-reviewed systematic reviews & research
   5. Recognized medical textbooks
   6. Reputable medical education resources (MedlinePlus)
   7. Traditional health knowledge (explicitly labeled as traditional/evidence-graded)
   - Compare publication/revision dates; flag conflicts and outdated guidance.
6. **Grounded LLM Generation:** Supply only verified chunks and strict system safety instructions (no invented diagnoses, no prescription dosing, mandatory source citations, structured 10-part format for symptom queries).
7. **Post-Generation Safety & Citation Validator:** Verify every cited source ID exists in the retrieved set; if supporting evidence is insufficient, return the mandatory safety fallback:
   > *"I don't have enough reliable medical information to answer this safely. Please consult a qualified healthcare professional."*
8. **Dictionary-Checked Response Translation:** Translate/verify output in the user's selected language and attach uncertainty warnings if a medical term lacks human-reviewed translation.
