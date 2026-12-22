# BloomCare Free Cloud Deployment Guide (₹0 / month)

Everything is pre-configured to deploy cleanly on free tiers: **Neon PostgreSQL**, **Cloudinary** (no credit card required for meal photos), **Render** (Docker `.NET 8` API), **Vercel or Cloudflare Pages** (React PWA), and **GitHub Actions Cron** (reminders + nightly dual digest).

---

## Step 1: Create Free Neon PostgreSQL Database (~2 min)
1. Sign up at [neon.tech](https://neon.tech) (no credit card required).
2. Create a project named `bloomcare`.
3. Copy the connection URI (`postgres://...`). Render accepts this directly — our API auto-converts it to Npgsql format!

## Step 2: Create Free Cloudinary Account (~2 min)
1. Sign up at [cloudinary.com](https://cloudinary.com) (free tier, no credit card).
2. From the Dashboard, note:
   - **Cloud Name** (`Cloudinary__CloudName`)
   - **API Key** (`Cloudinary__ApiKey`)
   - **API Secret** (`Cloudinary__ApiSecret`)

*(Alternative: if you prefer Cloudflare R2's 10 GB free storage and don't mind card verification, add an `R2PhotoStorageService` implementing `IPhotoStorageService`.)*

## Step 3: Deploy the `.NET 8` API on Render (~4 min)
1. Sign up at [render.com](https://render.com) with GitHub.
2. Click **New → Blueprint** and select `GURURAJ115/bloomcare`.
3. Render reads [render.yaml](render.yaml) automatically. Fill in:
   - `DATABASE_URL` → your Neon URI from Step 1
   - `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret` → from Step 2
   - `CORS_ALLOWED_ORIGINS` → add your frontend URL once Step 4 finishes (e.g., `https://bloomcare.vercel.app`)
   - *(Optional)* `Google__ClientId` → your Google Cloud OAuth 2.0 Web Client ID for 1-tap Google Sign-In
4. Deploy! Verify `https://<your-api>.onrender.com/api/health` returns `"phase": 3, "db": "Postgres", "storage": "Cloudinary"`.

> **Note:** Render's free tier sleeps after inactivity. First request after sleep takes ~30–60s to wake up. Also note that `dataprotection-keys/` resets on container redeploys on Render Free — after a fresh deploy, simply re-save your optional Gemini API key once in **Care Console → Notes & AI**.

## Step 4: Deploy the Frontend PWA on Vercel or Cloudflare Pages (~2 min)
**Option A — Vercel:**
1. Import `GURURAJ115/bloomcare` at [vercel.com](https://vercel.com).
2. Set **Root Directory** to `web`.
3. Add Environment Variable: `VITE_API_URL = https://<your-api>.onrender.com`
4. Deploy! Copy your live URL and paste it into Render's `CORS_ALLOWED_ORIGINS`.

**Option B — Cloudflare Pages:**
1. Create a Pages project connected to `GURURAJ115/bloomcare`.
2. Root directory: `web`, Build command: `npm run build`, Output directory: `dist`.
3. Add Environment Variable: `VITE_API_URL = https://<your-api>.onrender.com`.

## Step 5: Enable Free Automated Reminders & Nightly Digest (~2 min)
1. Open your GitHub repo → **Settings → Secrets and variables → Actions**.
2. Add two Repository Secrets:
   - `BLOOMCARE_API_URL` → `https://<your-api>.onrender.com` (no trailing slash)
   - `BLOOMCARE_JOB_SECRET` → copy the generated `Jobs__Secret` value from Render env vars.
3. [.github/workflows/bloomcare-cron.yml](.github/workflows/bloomcare-cron.yml) automatically checks reminders every 30 min during waking IST hours (`7:00 AM – 11:00 PM IST`) and triggers the nightly dual digest at `10:00 PM IST`.

## Step 6: Install on Her Phone ("App" Experience!)
- **Android (Chrome):** Open your live Vercel/Cloudflare URL → tap **⋮ → Add to Home screen / Install app**.
- **iPhone (Safari):** Open the URL → tap **Share → Add to Home Screen**.
- **Optional Gemini AI:** Log into **Care Console → Notes & AI**, paste your Gemini API key, test connection, and save!

## Phase 4 Roadmap (Next When Ready)
- Public multi-user PCOS onboarding wizard (`self_owned` cycle mode so every woman owns her own data + optional partner invite link)
- Wrap this exact React PWA with **Capacitor** for Play Store / App Store
- Connect **Google Health Connect** (Android) & **Apple HealthKit** (iOS) automatic step sync + native push notifications
