# DOCTOR X – GUI Screen Plan, Development Roadmap & External Credentials

## 1. GUI Screen Plan (`DoctorX.Desktop`)

### Visual Design System
- **Palette:** Medical Blue (`#0D6EFD` / `#145DA0`), Clean White (`#FFFFFF`), Soft Healing Green (`#198754` / `#E6F4EA`), Warm Slate/Light Gray (`#F4F7FA`), Emergency Alert Red (`#DC3545`).
- **Themes:** Full Light Mode and Dark Mode via dynamic `ResourceDictionary` swapping.
- **Typography:** `Segoe UI` + `Noto Sans Ethiopic` fallback for crisp English, Latin-script Ethiopian languages (Afaan Oromo, Somali, Sidama), and Ethiopic script (Amharic, Tigrinya). Scalable base font sizes (`Small`, `Normal`, `Large`).

### Screens & Navigation Flow
1. **Welcome & Authentication Screen (`WelcomeView`)**
   - DOCTOR X branding, safety disclaimer ("AI health information assistant, not a doctor"), immediate language selector (5 languages), Login / Register / Password Recovery tabs with real client-side validation + password visibility toggle, and an honest **Offline Phase 1 Preview Entry** button while backend auth (Phase 3) is pending.
2. **Main Application Shell (`MainWindow`)**
   - **Collapsible Left Sidebar:** Logo, Dashboard, AI Health Chat, Symptom Checker, Medical Library, Traditional & Modern Medicine, Find Healthcare Centers, Appointment Requests, Conversation History, User Profile, Settings, Admin Portal.
   - **Top Navigation Bar:** Page title, Emergency Shortcut button, Language switcher (live), Notifications button, Theme switch (Light/Dark), Connection status badge, User profile chip.
3. **Interactive Dashboard (`DashboardView`)**
   - Personalized greeting, quick shortcuts (AI Chat, Symptom Checker, Facility Finder, Emergency Guide), local medical topic search & filter across Ethiopian priority health categories (Malaria, TB, Maternal Health, Hypertension, Diabetes, First Aid, etc.), Recent Conversations panel, and Health Center Notices (no fake patient stats).
4. **AI Health Chat (`ChatView`)**
   - Message bubbles, Enter-to-send, Stop generation button, New Conversation / Clear with confirmation, Copy response, Source Citations drawer, Language switcher mid-conversation, honest connection banner when AI backend is offline.
5. **Symptom Checker (`SymptomCheckerView`)**
   - Multi-step guided wizard (Select/describe symptoms -> Duration/Severity -> Age & context -> Review -> Safety/Urgency Guidance), with an **instant Emergency Red-Flag Override** banner if emergency signs are checked.
6. **Medical Library (`MedicalLibraryView`)**
   - Search bar, category & language filters, document metadata cards (Author, Institution, Date, Approval Status, Source Tier), document detail preview.
7. **Traditional & Modern Medicine (`TraditionalModernView`)**
   - Side-by-side separated panels: **Modern Evidence-Based Information** vs. **Ethiopian Traditional Health Knowledge** (with evidence rating & safety warnings).
8. **Find Healthcare Centers (`HealthcareFinderView`)**
   - City/region search, category filter (Hospital, Health Center, Clinic, Pharmacy, Lab), verified facility details panel & map integration placeholder until Google Maps API key is configured.
9. **Appointment Requests (`AppointmentsView`)**
   - Participating facility search, service selection, date request, status tracker (`Pending Facility Confirmation`, never claiming confirmed without facility integration).
10. **Conversation History (`HistoryView`)** – Searchable/deletable saved sessions.
11. **User Profile (`ProfileView`)** & **Settings (`SettingsView`)** – Language, theme, accessible font size, privacy/data controls.
12. **Administrator & Reviewer Portal (`AdminView`)** – Document upload, metadata review, clinical approval workflow, translation dictionary review, API/indexing health, audit log viewer.

---

## 2. 11-Phase Development Roadmap

| Phase | Scope | Status |
|---|---|---|
| **Phase 1** | Architecture, solution setup, WPF MVVM shell, design system, Welcome screen, 5-language resource foundation, interactive Dashboard & all navigation views | **In Progress (Current)** |
| **Phase 2** | Complete 5-language resource coverage, medical terminology dictionary model, Sidama extensibility, Unicode & mid-conversation language tests | Pending |
| **Phase 3** | SQL Server schema, EF Core entities & migrations, ASP.NET Core Web API, JWT Auth & RBAC, Desktop-to-API integration | Pending |
| **Phase 4** | Python FastAPI ingestion service, PDF/Word/HTML extraction, OCR, metadata & approval workflow | Pending |
| **Phase 5** | LLM API connection, embeddings, pgvector storage, cross-lingual RAG, source verification & citations | Pending |
| **Phase 6** | Full AI Health Chatbot connected to RAG backend + conversation persistence | Pending |
| **Phase 7** | AI-assisted Symptom Checker, emergency red-flag engine & safety response validator | Pending |
| **Phase 8** | Traditional & Modern Medicine knowledge modules & safety warnings | Pending |
| **Phase 9** | Google Maps API integration, verified Ethiopian facility directory & appointment requests | Pending |
| **Phase 10** | Full Admin & Medical Reviewer dashboard, translation review & audit logs | Pending |
| **Phase 11** | End-to-end clinical safety, multilingual & security QA, Windows installer packaging & deployment docs | Pending |

---

## 3. External Services & Required Credentials

All keys must reside exclusively in backend environment variables / secret stores (`.env`, Azure Key Vault, or User Secrets) — **never** in `DoctorX.Desktop` or Git.

| Service | Purpose | Required Credential / Config | Phase |
|---|---|---|---|
| **Microsoft SQL Server** | Primary relational DB | `ConnectionStrings__DefaultConnection` | Phase 3 |
| **PostgreSQL + pgvector** | Approved document chunk embeddings | `VECTOR_DB_CONNECTION_STRING` | Phase 4–5 |
| **LLM API (e.g., Gemini / OpenAI)** | Grounded RAG generation & multilingual reasoning | `LLM_API_KEY`, `LLM_MODEL_NAME` | Phase 5 |
| **Embedding Model API / Local** | Multilingual semantic embeddings | `EMBEDDING_API_KEY` or local model path | Phase 5 |
| **Google Maps Platform API** | Facility search, geocoding, directions | `GOOGLE_MAPS_API_KEY` (server-side proxy) | Phase 9 |
| **Google Custom Search API (Authorized)** | Supplementary discovery filtered by trusted domains | `GOOGLE_SEARCH_API_KEY`, `GOOGLE_SEARCH_CX` | Phase 5/9 |
| **Cloud Object Storage (Azure Blob / S3)** | Authorized medical PDFs & backups | `STORAGE_CONNECTION_STRING` | Phase 4/11 |
| **JWT Signing Secret** | Secure desktop-to-API authentication | `JWT_SIGNING_KEY` (256-bit+) | Phase 3 |
