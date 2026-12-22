import { useEffect, useState } from 'react';
import { Camera, Cookie, Sparkles, Trash2, Utensils } from 'lucide-react';
import { api, compressImage, resolvePhotoUrl } from '../../lib/api';
import { burstConfetti, ProgressBar } from '../../components/UI';
import type {
  CravingCard,
  CreateMealResultDto,
  FoodCatalogItem,
  MealLogDto,
  MealSuggestionsResponseDto,
  TodayDashboardDto,
} from '../../types';

export function MealsPage({
  data,
  onRefresh,
  onToast,
}: {
  data: TodayDashboardDto;
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
}) {
  const [subTab, setSubTab] = useState<'log' | 'cravings'>('log');
  const [catalog, setCatalog] = useState<FoodCatalogItem[]>([]);
  const [cravings, setCravings] = useState<CravingCard[]>([]);
  const [history, setHistory] = useState<MealLogDto[]>([]);

  const [intervalTag, setIntervalTag] = useState('afternoon');
  const [description, setDescription] = useState('');
  const [selectedFoods, setSelectedFoods] = useState<string[]>([]);
  const [saladFirst, setSaladFirst] = useState(false);
  const [fissureFiber, setFissureFiber] = useState(false);
  const [photoFile, setPhotoFile] = useState<File | null>(null);
  const [photoPreview, setPhotoPreview] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [suggestions, setSuggestions] = useState<MealSuggestionsResponseDto | null>(null);
  const [loadingSuggest, setLoadingSuggest] = useState(false);

  const askSuggestions = async () => {
    setLoadingSuggest(true);
    try {
      const res = await api.post<MealSuggestionsResponseDto>(`/api/meals/suggest?intervalTag=${encodeURIComponent(intervalTag)}`);
      setSuggestions(res);
    } finally {
      setLoadingSuggest(false);
    }
  };

  const loadMeta = async () => {
    const [cat, crv, hist] = await Promise.all([
      api.get<FoodCatalogItem[]>('/api/meals/catalog'),
      api.get<CravingCard[]>('/api/meals/cravings'),
      api.get<MealLogDto[]>('/api/meals/history?days=7'),
    ]);
    setCatalog(cat);
    setCravings(crv);
    setHistory(hist);
  };

  useEffect(() => {
    loadMeta();
  }, []);

  const handlePhotoChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const compressed = await compressImage(file);
    setPhotoFile(compressed);
    setPhotoPreview(URL.createObjectURL(compressed));
  };

  const toggleFood = (name: string) => {
    setSelectedFoods((prev) =>
      prev.includes(name) ? prev.filter((f) => f !== name) : [...prev, name]
    );
  };

  const submitMeal = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!description.trim() && selectedFoods.length === 0 && !photoFile) {
      onToast('Add a quick note, pick a food, or attach a photo!');
      return;
    }

    setSubmitting(true);
    try {
      const form = new FormData();
      form.append('intervalTag', intervalTag);
      form.append('description', description);
      form.append('selectedFoodsJson', JSON.stringify(selectedFoods));
      form.append('saladProteinFirst', String(saladFirst));
      form.append('fissureFriendlyFiber', String(fissureFiber));
      if (photoFile) form.append('photo', photoFile);

      const res = await api.postForm<CreateMealResultDto>('/api/meals', form);
      burstConfetti();
      onToast(res.mascotToast);
      setDescription('');
      setSelectedFoods([]);
      setSaladFirst(false);
      setFissureFiber(false);
      setPhotoFile(null);
      setPhotoPreview(null);
      await Promise.all([loadMeta(), onRefresh()]);
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Could not save meal');
    } finally {
      setSubmitting(false);
    }
  };

  const deleteMeal = async (id: number) => {
    await api.delete(`/api/meals/${id}`);
    await Promise.all([loadMeta(), onRefresh()]);
    onToast('Meal removed.');
  };

  const n = data.nutrition;

  return (
    <div className="space-y-4 pb-6">
      {/* Sub-tab switch */}
      <div className="grid grid-cols-2 gap-2 bg-oat p-1.5 rounded-2xl">
        <button
          onClick={() => setSubTab('log')}
          className={`py-2 rounded-xl font-bold text-sm flex items-center justify-center gap-1.5 transition-all ${
            subTab === 'log' ? 'bg-white text-ink shadow-sm' : 'text-muted'
          }`}
        >
          <Utensils className="w-4 h-4" /> Log & Upload
        </button>
        <button
          onClick={() => setSubTab('cravings')}
          className={`py-2 rounded-xl font-bold text-sm flex items-center justify-center gap-1.5 transition-all ${
            subTab === 'cravings' ? 'bg-white text-ink shadow-sm' : 'text-muted'
          }`}
        >
          <Cookie className="w-4 h-4" /> Cravings Guide
        </button>
      </div>

      {subTab === 'log' ? (
        <>
          {/* Nourishment Estimate Bars */}
          <div className="duo-card p-4 space-y-2.5">
            <div className="flex items-center justify-between">
              <h2 className="font-display font-bold text-ink text-base">Today's Nourishment Bars</h2>
              <span className="text-[11px] font-extrabold px-2 py-0.5 rounded-full bg-sage-100 text-sage-700">
                {n.dataSourceLabel}
              </span>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <div className="flex justify-between text-xs font-bold mb-1">
                  <span className="text-muted">Protein</span>
                  <span>{n.proteinG}g / {n.proteinTargetG}g</span>
                </div>
                <ProgressBar value={n.proteinG} max={n.proteinTargetG} colorClass="bg-terracotta-500" />
              </div>
              <div>
                <div className="flex justify-between text-xs font-bold mb-1">
                  <span className="text-muted">Fiber</span>
                  <span>{n.fiberG}g / {n.fiberTargetG}g</span>
                </div>
                <ProgressBar value={n.fiberG} max={n.fiberTargetG} colorClass="bg-sage-500" />
              </div>
            </div>
            <p className="text-[11px] font-semibold text-muted">
              No calorie counting here — just gentle fuel to maintain {data.profile.maintenanceMinKg}–{data.profile.maintenanceMaxKg} kg & steady mood!
            </p>
            <button
              type="button"
              disabled={loadingSuggest}
              onClick={askSuggestions}
              className="btn-duo-amber w-full text-xs py-2"
            >
              <Sparkles className="w-4 h-4" />
              {loadingSuggest ? 'Finding gentle ideas...' : `What should I eat for ${intervalTag}?`}
            </button>
            {suggestions && (
              <div className="space-y-2 pt-1 animate-pop-in">
                <div className="text-[11px] font-bold text-sage-700 bg-sage-50 rounded-xl px-3 py-1.5 flex justify-between gap-2">
                  <span>{suggestions.summaryNote}</span>
                  <span className="shrink-0 uppercase text-[10px]">
                    {suggestions.source === 'gemini' ? 'Gemini ✨' : 'Smart Picks'}
                  </span>
                </div>
                {suggestions.suggestions.map((s, i) => (
                  <div key={i} className="bg-cream rounded-2xl p-3 border border-[#EDE4D8] space-y-1">
                    <div className="flex justify-between gap-2">
                      <span className="font-display font-bold text-xs text-ink">{s.title}</span>
                      <span className="text-[10px] font-extrabold text-terracotta-600 shrink-0">
                        ~{s.approxProteinG}g P · ~{s.approxFiberG}g F
                      </span>
                    </div>
                    <p className="text-[11px] font-semibold text-muted">{s.whyItFits}</p>
                    <p className="text-[11px] font-bold text-sage-700">💡 {s.quickTip}</p>
                  </div>
                ))}
              </div>
            )}
          </div>

          {/* Upload & Log Form */}
          <form onSubmit={submitMeal} className="duo-card p-4 space-y-3.5">
            <h2 className="font-display font-bold text-ink text-lg">Upload What You Ate</h2>

            {/* Interval selector */}
            <div className="grid grid-cols-4 gap-1.5">
              {(['morning', 'afternoon', 'evening', 'night'] as const).map((slot) => (
                <button
                  type="button"
                  key={slot}
                  onClick={() => setIntervalTag(slot)}
                  className={`py-2 rounded-xl text-xs font-extrabold capitalize border-2 transition-all ${
                    intervalTag === slot
                      ? 'bg-sage-500 text-white border-sage-600'
                      : 'bg-cream text-muted border-[#E4DACB]'
                  }`}
                >
                  {slot}
                </button>
              ))}
            </div>

            {/* Photo Upload */}
            <label className="block cursor-pointer">
              <div className="rounded-2xl border-2 border-dashed border-sage-400 bg-sage-50/70 p-4 text-center hover:bg-sage-50 transition-colors">
                {photoPreview ? (
                  <img
                    src={photoPreview}
                    alt="Meal preview"
                    className="max-h-48 mx-auto rounded-2xl object-cover"
                  />
                ) : (
                  <div className="flex flex-col items-center gap-1 text-sage-700">
                    <Camera className="w-7 h-7" />
                    <span className="font-bold text-sm">Snap or upload meal photo</span>
                    <span className="text-[11px] font-semibold text-muted">Auto-compressed for fast upload</span>
                  </div>
                )}
              </div>
              <input
                type="file"
                accept="image/*"
                capture="environment"
                className="hidden"
                onChange={handlePhotoChange}
              />
            </label>

            {/* Quick text description */}
            <textarea
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              rows={2}
              placeholder="e.g., 2 idli, sambar, 1 boiled egg (or office lunch chapati + chicken)"
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3.5 py-2.5 text-sm font-semibold focus:outline-none focus:border-sage-500"
            />

            {/* Quick-pick PG staples */}
            <div>
              <div className="text-xs font-extrabold text-muted mb-1.5">Quick-tap staples (auto-calculates protein & fiber)</div>
              <div className="flex flex-wrap gap-1.5 max-h-32 overflow-y-auto pr-1">
                {catalog.map((item) => {
                  const active = selectedFoods.includes(item.name);
                  return (
                    <button
                      type="button"
                      key={item.id}
                      onClick={() => toggleFood(item.name)}
                      className={`px-2.5 py-1 rounded-full text-xs font-bold border-2 transition-all ${
                        active
                          ? 'bg-terracotta-500 text-white border-terracotta-600'
                          : 'bg-white text-ink border-[#E4DACB]'
                      }`}
                    >
                      {active ? '✓ ' : '+ '}
                      {item.name}
                    </button>
                  );
                })}
              </div>
            </div>

            {/* Gentle toggles */}
            <div className="flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => setSaladFirst(!saladFirst)}
                className={`px-3 py-1.5 rounded-xl text-xs font-extrabold border-2 ${
                  saladFirst ? 'bg-sage-500 text-white border-sage-600' : 'bg-cream text-muted border-[#E4DACB]'
                }`}
              >
                {saladFirst ? '✓ ' : ''}🥗 Salad & Protein First
              </button>
              <button
                type="button"
                onClick={() => setFissureFiber(!fissureFiber)}
                className={`px-3 py-1.5 rounded-xl text-xs font-extrabold border-2 ${
                  fissureFiber ? 'bg-sage-500 text-white border-sage-600' : 'bg-cream text-muted border-[#E4DACB]'
                }`}
              >
                {fissureFiber ? '✓ ' : ''}🍈 Soft Fissure-Friendly Fiber
              </button>
            </div>

            <button type="submit" disabled={submitting} className="btn-duo-sage w-full py-3">
              <Sparkles className="w-4 h-4" />
              {submitting ? 'Saving & Estimating...' : 'Save Meal & Earn XP'}
            </button>
          </form>

          {/* Recent Meal Timeline */}
          <div className="space-y-3">
            <h3 className="font-display font-bold text-ink text-base px-1">Recent Meals</h3>
            {history.length === 0 ? (
              <div className="duo-card p-6 text-center text-muted font-semibold text-sm">
                No meals logged yet — snap your next snack or lunch to earn +25 XP!
              </div>
            ) : (
              history.map((m) => (
                <div key={m.id} className="duo-card p-3.5 space-y-2">
                  <div className="flex items-start justify-between gap-2">
                    <div>
                      <div className="flex items-center gap-1.5 flex-wrap">
                        <span className="px-2 py-0.5 rounded-full bg-oat text-ink font-extrabold text-[10px] uppercase">
                          {m.intervalTag}
                        </span>
                        <span className="text-[11px] font-bold text-muted">{m.logDate}</span>
                        {m.source === 'partner_proxy' && (
                          <span className="px-2 py-0.5 rounded-full bg-terracotta-100 text-terracotta-600 font-extrabold text-[10px]">
                            Uploaded by partner
                          </span>
                        )}
                      </div>
                      <div className="font-bold text-ink text-sm mt-1">
                        {m.description || m.selectedFoods.join(', ') || 'Meal Photo'}
                      </div>
                    </div>
                    <button onClick={() => deleteMeal(m.id)} className="text-muted hover:text-blush-600 p-1">
                      <Trash2 className="w-4 h-4" />
                    </button>
                  </div>

                  {m.photoUrl && (
                    <img
                      src={resolvePhotoUrl(m.photoUrl) || undefined}
                      alt="Logged meal"
                      className="w-full max-h-56 object-cover rounded-2xl"
                    />
                  )}

                  <div className="flex flex-wrap gap-1.5 text-[11px] font-extrabold">
                    <span className="px-2 py-0.5 rounded-lg bg-terracotta-50 text-terracotta-600">
                      ~{m.estimatedProteinG}g protein
                    </span>
                    <span className="px-2 py-0.5 rounded-lg bg-sage-50 text-sage-700">
                      ~{m.estimatedFiberG}g fiber
                    </span>
                    {m.saladProteinFirst && (
                      <span className="px-2 py-0.5 rounded-lg bg-sage-100 text-sage-700">
                        🥗 Protein First
                      </span>
                    )}
                  </div>

                  <p className="text-xs font-bold text-sage-700 bg-sage-50 px-3 py-2 rounded-xl">
                    {m.highlightNote} {m.gentleSuggestion}
                  </p>
                </div>
              ))
            )}
          </div>
        </>
      ) : (
        /* Zero-Guilt Cravings & Snack Card Library */
        <div className="space-y-3">
          <div className="duo-card-cozy p-4">
            <h2 className="font-display font-bold text-ink text-lg">Zero-Guilt Cravings Guide</h2>
            <p className="text-xs font-semibold text-muted mt-0.5">
              Enjoying street food or sweets with colleagues is totally okay! Here are gentle upgrades that keep your energy calm.
            </p>
          </div>
          {cravings.map((c) => (
            <div key={c.id} className="duo-card p-4 space-y-1.5">
              <div className="flex items-center justify-between">
                <span className="font-display font-bold text-ink text-base">{c.title}</span>
                <span className="px-2.5 py-0.5 rounded-full bg-oat text-ink text-[11px] font-extrabold">
                  {c.category}
                </span>
              </div>
              <p className="text-sm font-semibold text-ink">{c.zeroGuiltTip}</p>
              <div className="text-xs font-bold text-sage-700 bg-sage-50 px-3 py-2 rounded-xl flex justify-between gap-2">
                <span>💛 {c.smartPairing}</span>
                <span className="shrink-0 text-muted">{c.bestTime}</span>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
