# BloomCare — Personalized Lean PCOS Companion (Phase 2)

Warm, mobile-first, Duolingo-style companion built with **ASP.NET Core 8 Web API**, **EF Core** (SQLite locally, Neon PostgreSQL-ready), and **React + TypeScript + Tailwind CSS (PWA)**.

## Demo Accounts (Local Seed)
- **Her Companion App (`User`):** `her@bloomcare.local` / `Bloom@2026`
- **Boyfriend Care Console (`CareAdmin`):** `partner@bloomcare.local` / `Care@2026`

## Phase 2 Features Added
- **Seamless Google Sign-Up / Sign-In + Email Registration:**
  - Verified server-side via `Google.Apis.Auth` (`POST /api/auth/google`), auto-creates a full PCOS profile from just Google **name + email**.
  - Set `Google:ClientId` in `api/appsettings.json` (or `Google__ClientId` env var) to activate the one-tap Google button on the Sign-In page.
- **Encrypted Gemini BYOK (Care Admin Only):**
  - Paste/test/pause/remove your Gemini API key in **Care Console → Notes & AI**.
  - Keys are encrypted at rest with ASP.NET Core Data Protection (`dataprotection-keys/` is gitignored) and never sent back to the frontend.
  - Multimodal meal photo analysis & nightly dual digest automatically fall back to the built-in **Indian PG Nutrition Catalog** when no key is set or quota is hit.
- **End-of-Day Dual Digest:**
  - Warm recap card for Her (`summaryForHer`) + practical care insight for Boyfriend (`summaryForPartner`).
- **1-Click Gynecologist / Doctor Visit Summary (PDF):**
  - Download 3-month or 6-month PDF reports directly from **Care Console → Cycle Intel** (powered by QuestPDF).
- **External Cron Reminder Hooks:**
  - `POST /api/jobs/run-checks` and `POST /api/jobs/eod-digest` (protected by `X-Job-Secret` header, configured via `Jobs:Secret`).

## Run Locally
### 1. Start the .NET 8 Web API
```powershell
cd api
dotnet run --urls http://localhost:5128
```
- Health: `http://localhost:5128/api/health`
- Swagger UI: `http://localhost:5128/swagger`

### 2. Start the React PWA
```powershell
cd web
npm run dev
```
- Open `http://localhost:5173`
