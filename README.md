# DOCTOR X – Your Smart Health Assistant

**DOCTOR X** is a native Windows desktop healthcare information assistant built with **C# / .NET 10 / WPF (MVVM)**, backed by an **ASP.NET Core Web API**, **Entity Framework Core (SQL Server)**, and a **Python FastAPI** document-ingestion and Retrieval-Augmented Generation (RAG) service.

> **Medical Disclaimer:** DOCTOR X is an AI health information assistant, not a replacement for doctors, nurses, pharmacists, or other qualified healthcare professionals. It does not provide confirmed diagnoses or prescribe medication doses.

---

## Implemented Architecture (Phases 1–11)

- **`DoctorX.Desktop` (C# / .NET 10 / WPF MVVM):**
  - Welcome & Auth validation screen, collapsible Sidebar, Topbar (Language switcher, Light/Dark themes, Notifications, Connection Status badge, Emergency Guide), Dashboard, AI Health Chat (Stop/Copy/Citations/Feedback), Step-by-Step Symptom Checker with local Emergency Red-Flag override, Medical Library, Traditional & Modern Health Guidance, Healthcare Facility Finder, Appointment Requests, Conversation History, User Profile, Settings (Compact/Standard/Accessible Large text), and Admin & Medical Reviewer Portal.
  - Live 5-language UI switching: **English (`en`)**, **Amharic (`am` – አማርኛ)**, **Afaan Oromo (`om` – Afaan Oromoo)**, **Tigrinya (`ti` – ትግርኛ)**, **Somali (`so` – Soomaali)**, plus an extensible slot for **Sidama (`sid`)**.
- **`DoctorX.Shared`:** Shared DTOs, enums, language catalog, offline emergency red-flag detector, and reviewed medical terminology catalog.
- **`DoctorX.Data` (EF Core + SQL Server):** 23-table schema across `identity`, `private`, `knowledge`, `i18n`, `services`, and `ops` schemas + idempotent `DbSeeder`.
- **`DoctorX.API` (ASP.NET Core Web API):** PBKDF2-SHA256 authentication, JWT Bearer tokens, RBAC (`RegularUser`, `MedicalReviewer`, `Administrator`), audit logging, approval-gated library, appointment requests (`PendingFacilityConfirmation`), and proxy clients to `DoctorX.AI` and Google Maps Places.
- **`DoctorX.AI` (Python FastAPI):** PDF/DOCX/HTML/TXT/MD text extraction & chunking, OCR adapter (`pytesseract` when installed), language detection, SQLite/pgvector-compatible retrieval filtered strictly to approved versions, 7-tier source verification & conflict/outdated detection, dictionary-backed medical translation warnings, and Gemini/OpenAI LLM adapter (falling back safely to grounded excerpts / insufficient-evidence notice when `LLM_API_KEY` is not set).
- **Packaging & Scripts:** [scripts/start-dev.ps1](scripts/start-dev.ps1) and [scripts/package-windows.ps1](scripts/package-windows.ps1) -> `dist/DoctorX-Windows/DoctorX.Desktop.exe`.

---

## Configuration & External Services Needed for Live External Features

- `ConnectionStrings__DefaultConnection`: SQL Server / LocalDB connection string (defaults to `(localdb)\MSSQLLocalDB`).
- `JWT__SigningKey`: 32+ character signing secret for production.
- `LLM_API_KEY` & `LLM_PROVIDER` (`gemini` or `openai`): Required for live LLM synthesis (otherwise returns grounded verified excerpts or the safety fallback).
- `GOOGLE_MAPS_API_KEY`: Required for live Google Maps Places facility lookup (otherwise shows local directory entries with unverified fields marked blank).
- `Tesseract OCR`: Required on the host for scanned image-only PDFs (`ocr_available` reports `false` until installed).

---

## Verification Commands
```powershell
dotnet build DoctorX.sln
.\DoctorX.Tests\bin\Debug\net10.0-windows\DoctorX.Tests.exe
$env:PYTHONPATH="DoctorX.AI"; .\DoctorX.AI\.venv\Scripts\python.exe -m pytest DoctorX.AI\tests -v
powershell -ExecutionPolicy Bypass -File .\scripts\package-windows.ps1
```
