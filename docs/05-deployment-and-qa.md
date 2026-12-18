# DOCTOR X – Deployment, Security & QA Guide (Phase 11)

## 1. Prerequisites
- **Windows 10 / 11 (x64)** with **.NET 10 Windows Desktop & ASP.NET Core Runtimes** (or publish with `-SelfContained` for standalone deployment).
- **Microsoft SQL Server** (LocalDB, Express, or Standard/Enterprise) for `DoctorX.Data` / `DoctorX.API`.
- **Python 3.12+** for `DoctorX.AI`.
- **Optional External Services:**
  - `LLM_API_KEY` (Gemini or OpenAI) for full RAG synthesis.
  - `GOOGLE_MAPS_API_KEY` (Places API) for live healthcare facility discovery.
  - `VECTOR_DB_CONNECTION_STRING` (PostgreSQL + `pgvector`) if moving beyond local SQLite vector storage.
  - Tesseract OCR installed if scanning image-only PDFs.

---

## 2. Configuration & Secret Handling
1. Copy `.env.example` to `.env` (or configure environment variables / Azure Key Vault / ASP.NET Core User Secrets).
2. Never place API keys or database connection strings inside `DoctorX.Desktop`.
3. Set `JWT__SigningKey` to a strong random 32+ character secret before running in production.

---

## 3. Running Locally (All Tiers)
1. **Start Python AI Service (`DoctorX.AI`):**
   ```powershell
   cd DoctorX.AI
   .\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8001
   ```
2. **Start ASP.NET Core Backend (`DoctorX.API`):**
   ```powershell
   dotnet run --project DoctorX.API/DoctorX.API.csproj --urls http://127.0.0.1:5080
   ```
3. **Start Windows Desktop (`DoctorX.Desktop`):**
   ```powershell
   dotnet run --project DoctorX.Desktop/DoctorX.Desktop.csproj
   ```
   Or use the helper script: `.\scripts\start-dev.ps1`.

---

## 4. Packaging the Windows Desktop App
```powershell
.\scripts\package-windows.ps1
```
Output is written to `dist\DoctorX-Windows\DoctorX.Desktop.exe`.

---

## 5. Pre-Deployment Clinical & Security Checklist
- [ ] All uploaded medical documents reviewed and approved by a qualified `MedicalReviewer` (`ApprovalStatus = Approved`).
- [ ] Reviewed medical terminology verified for Amharic (`am`), Afaan Oromo (`om`), Tigrinya (`ti`), and Somali (`so`).
- [ ] HTTPS enforced on `DoctorX.API` (`ASPNETCORE_URLS=https://...`) and internal token set between `DoctorX.API` and `DoctorX.AI`.
- [ ] SQL Server backups and audit log retention configured.
- [ ] Emergency warning triggers and fallback messages tested across all 5 languages.
