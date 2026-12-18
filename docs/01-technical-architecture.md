# DOCTOR X – Technical Architecture & Solution Structure

**Tagline:** *Your Smart Health Assistant*  
**Platform:** Native Windows Desktop Application (WPF / .NET 10) + ASP.NET Core Web API + Python FastAPI AI/RAG Service + Microsoft SQL Server + Vector Store

---

## 1. High-Level System Architecture

DOCTOR X uses a **three-tier decoupled architecture** designed for patient safety, privacy, offline resilience, and maintainability:

```text
+-----------------------------------------------------------------------+
|  1. PRESENTATION TIER (Windows Desktop)                               |
|     DoctorX.Desktop (.NET 10, C#, WPF, XAML, MVVM)                    |
|     - Views / UserControls / ResourceDictionaries (Light & Dark)      |
|     - Multilingual UI (EN, AM, OM, TI, SO + extensible Sidama)        |
|     - Local Emergency Safety Engine (works even offline)              |
+-----------------------------------+-----------------------------------+
                                    | HTTPS / REST JSON (JWT Bearer)
                                    v
+-----------------------------------------------------------------------+
|  2. APPLICATION & SECURITY TIER (Main Backend)                        |
|     DoctorX.API (ASP.NET Core Web API, C# .NET 10)                    |
|     - Auth, RBAC (User, MedicalReviewer, Admin), Audit Logging        |
|     - Conversation & Appointment Orchestration                        |
|     - Document Approval Workflow Gatekeeper                           |
|     - Google Maps / Authorized Search Proxy (keys stay server-side)   |
+-------------------+-------------------------------+-------------------+
                    | EF Core                       | Internal HTTPS/REST
                    v                               v
+-----------------------------------+   +-------------------------------+
|  3A. RELATIONAL DATA TIER         |   |  3B. AI & DOCUMENT TIER       |
|  DoctorX.Data + SQL Server        |   |  DoctorX.AI (Python FastAPI)  |
|  - Users, Roles, Permissions      |   |  - PDF/DOCX/HTML + OCR        |
|  - Conversations & Messages       |   |  - Chunking & Embeddings      |
|  - Document Metadata & Approvals  |   |  - Hybrid/Cross-lingual RAG   |
|  - Medical Terminology Dictionary |   |  - Source Verification Engine |
|  - Facilities & Appointments      |   |  - Safety & Citation Validator|
|  - Audit Logs & Feedback          |   +---------------+---------------+
+-----------------------------------+                   |
                                                        v
                                        +-------------------------------+
                                        |  3C. VECTOR RETRIEVAL STORE   |
                                        |  pgvector (PostgreSQL)        |
                                        |  - Approved Chunk Embeddings  |
                                        |  - Filtered by ApprovalStatus |
                                        +-------------------------------+
```

### Key Architectural Principles
1. **Desktop-First Native UX:** `DoctorX.Desktop` is a genuine WPF MVVM application using `CommunityToolkit.Mvvm` / custom `ObservableObject` + `RelayCommand`, `Microsoft.Extensions.DependencyInjection`, `ResourceDictionary` theming, and `Noto Sans Ethiopic` fallback typography.
2. **No Direct DB or LLM Calls from Desktop:** The WPF desktop app never embeds database connection strings, LLM keys, or Google API keys. All external calls flow through `DoctorX.API`.
3. **Approval-Gated Knowledge Base:** Uploaded documents remain invisible to patient-facing RAG until an authorized `MedicalReviewer` explicitly approves them in SQL Server (`ApprovalStatus = Approved`), which synchronizes the approved chunks' eligibility in the vector store.
4. **Offline Emergency Safety:** Critical red-flag symptom warnings and locally cached verified emergency guidance remain accessible even when the backend or internet is unavailable.

---

## 2. Complete Solution Folder Structure

```text
DoctorX/
|-- DoctorX.sln
|-- .env.example
|-- README.md
|
|-- DoctorX.Desktop/                  # Native Windows WPF (.NET 10)
|   |-- App.xaml / App.xaml.cs        # DI container, startup, theme & language init
|   |-- MainWindow.xaml / .cs         # Root shell (sidebar, topbar, content host)
|   |-- Views/                        # XAML Pages/UserControls (Welcome, Dashboard, Chat, etc.)
|   |-- ViewModels/                   # MVVM ViewModels (no UI logic in code-behind)
|   |-- Models/                       # Desktop UI models & local safe state
|   |-- Services/                     # Navigation, Localization, Theme, Dialog, API clients
|   |-- Controls/                     # Reusable UserControls (NavItem, InfoCard, EmergencyBanner)
|   |-- Resources/
|   |   |-- Styles/                   # Typography, buttons, inputs, cards
|   |   |-- Themes/                   # LightTheme.xaml, DarkTheme.xaml
|   |   |-- Icons/                    # Vector Path geometries & app icon
|   |   |-- Languages/                # Strings.en.xaml, Strings.am.xaml, Strings.om.xaml,
|   |                                 # Strings.ti.xaml, Strings.so.xaml (+ extensible registry)
|   |-- Commands/                     # RelayCommand / AsyncRelayCommand
|   |-- Converters/                   # BoolToVisibility, NullToVisibility, Theme converters
|   |-- Helpers/                      # PasswordBoxHelper, ValidationHelpers
|
|-- DoctorX.Shared/                   # Shared C# Contracts, DTOs, Enums, Constants
|   |-- Constants/                    # LanguageCodes, Roles, EmergencyKeywords, AppPhases
|   |-- Contracts/                    # Shared interface definitions
|   |-- DTOs/                         # Request/Response models across API & Desktop
|   |-- Enums/                        # UrgencyLevel, ApprovalStatus, SourceTier, UserRole
|
|-- DoctorX.API/                      # ASP.NET Core Web API (.NET 10) [Phase 3+]
|   |-- Controllers/
|   |-- Services/
|   |-- DTOs/
|   |-- Middleware/
|   |-- Configuration/
|
|-- DoctorX.Data/                     # EF Core + SQL Server [Phase 3+]
|   |-- Entities/
|   |-- Context/
|   |-- Migrations/
|   |-- Repositories/
|
|-- DoctorX.AI/                       # Python FastAPI AI, OCR & RAG [Phase 4+]
|   |-- app/
|   |-- routers/
|   |-- services/
|   |-- rag/
|   |-- embeddings/
|   |-- document_processing/
|   |-- translation/
|   |-- safety/
|   |-- tests/
|
|-- DoctorX.Tests/                    # xUnit Automated Test Suite
|   |-- ViewModels/
|   |-- Services/
|   |-- Localization/
|   |-- Safety/
|
|-- docs/                             # Architecture, DB, API, AI/RAG, GUI & Roadmap docs
```

---

## 3. Data Privacy & Separation of Concerns

- **Public Medical Knowledge vs. Private User Data:** Patient conversations, user profiles, and appointment requests are stored in user-scoped tables with encrypted sensitive columns and strict ownership checks. They are never indexed into the vector knowledge base or used for model training.
- **No Unverified Clinical Claims:** Every phase clearly distinguishes what is implemented locally vs. what awaits backend/AI integration.
