# BloomCare — Personalized Lean PCOS Companion (Phase 1)

Warm, mobile-first, Duolingo-style companion built with **ASP.NET Core 8 Web API**, **EF Core** (SQLite locally, Neon PostgreSQL-ready), and **React + TypeScript + Tailwind CSS (PWA)**.

## Demo Accounts (Local Seed)
- **Her Companion App (`User`):** `her@bloomcare.local` / `Bloom@2026`
- **Boyfriend Care Console (`CareAdmin`):** `partner@bloomcare.local` / `Care@2026`

## Run Locally

### 1. Start the .NET 8 Web API
```powershell
cd api
dotnet run --urls http://localhost:5128
```
- Health check: `http://localhost:5128/api/health`
- Swagger UI: `http://localhost:5128/swagger`

### 2. Start the React PWA
```powershell
cd web
npm run dev
```
- Open `http://localhost:5173`

## Architecture Highlights
- **Role-enforced privacy:** `/api/admin/cycle`, medications admin, AI settings, and dual alerts require `[Authorize(Roles = "CareAdmin")]`. Cycle predictions and ovulation estimates are **never** returned to Her Companion endpoints.
- **Built-in Nutrition Estimator:** Seeded Indian PG & office food catalog estimates protein, fiber, healthy fats & fissure comfort even without an AI API key.
- **Swap-ready interfaces:** `IPhotoStorageService` (local disk → Cloudflare R2 in Phase 3) and `AppDbContext` (`Sqlite` → `Postgres`/Neon in Phase 3).
