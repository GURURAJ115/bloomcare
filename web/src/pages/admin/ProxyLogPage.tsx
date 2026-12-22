import { useEffect, useState } from 'react';
import { Camera, Droplets, Footprints, Upload } from 'lucide-react';
import { api, compressImage } from '../../lib/api';
import { burstConfetti } from '../../components/UI';
import type { CreateMealResultDto, FoodCatalogItem } from '../../types';

export function ProxyLogPage({
  onRefresh,
  onToast,
}: {
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
}) {
  const [catalog, setCatalog] = useState<FoodCatalogItem[]>([]);
  const [intervalTag, setIntervalTag] = useState('afternoon');
  const [description, setDescription] = useState('');
  const [selectedFoods, setSelectedFoods] = useState<string[]>([]);
  const [saladFirst, setSaladFirst] = useState(false);
  const [fissureFiber, setFissureFiber] = useState(false);
  const [photoFile, setPhotoFile] = useState<File | null>(null);
  const [photoPreview, setPhotoPreview] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    api.get<FoodCatalogItem[]>('/api/meals/catalog').then(setCatalog);
  }, []);

  const handlePhoto = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    const c = await compressImage(f);
    setPhotoFile(c);
    setPhotoPreview(URL.createObjectURL(c));
  };

  const submitProxyMeal = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!description.trim() && selectedFoods.length === 0 && !photoFile) {
      onToast('Attach the WhatsApp photo or add a quick note!');
      return;
    }
    setBusy(true);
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
      onToast(`Logged for her! ${res.meal.highlightNote}`);
      setDescription('');
      setSelectedFoods([]);
      setPhotoFile(null);
      setPhotoPreview(null);
      await onRefresh();
    } finally {
      setBusy(false);
    }
  };

  const quickWater = async (amountMl: number) => {
    await api.post('/api/activity/water', { amountMl });
    onToast(`Logged +${amountMl} ml water for her.`);
    await onRefresh();
  };

  const quickWalk = async (steps: number, label: string) => {
    await api.post('/api/activity/walks', { steps, label });
    onToast(`Logged +${steps} steps for her.`);
    await onRefresh();
  };

  return (
    <div className="space-y-4">
      <div className="duo-card p-5">
        <h1 className="font-display text-2xl font-bold text-ink">Log on Her Behalf (WhatsApp Photo Proxy)</h1>
        <p className="text-sm font-semibold text-muted mt-0.5">
          Did she send a meal photo on WhatsApp or mention what she ate? Upload it right here — it updates her protein, fiber, streak, and XP automatically (labeled transparently as uploaded by partner).
        </p>
      </div>

      <div className="grid md:grid-cols-3 gap-4">
        <form onSubmit={submitProxyMeal} className="md:col-span-2 duo-card p-4 space-y-3">
          <div className="grid grid-cols-4 gap-1.5">
            {(['morning', 'afternoon', 'evening', 'night'] as const).map((slot) => (
              <button
                type="button"
                key={slot}
                onClick={() => setIntervalTag(slot)}
                className={`py-2 rounded-xl text-xs font-extrabold capitalize border-2 ${
                  intervalTag === slot
                    ? 'bg-terracotta-500 text-white border-terracotta-600'
                    : 'bg-cream text-muted border-[#E4DACB]'
                }`}
              >
                {slot}
              </button>
            ))}
          </div>

          <label className="block cursor-pointer">
            <div className="rounded-2xl border-2 border-dashed border-terracotta-400 bg-terracotta-50/60 p-5 text-center">
              {photoPreview ? (
                <img src={photoPreview} alt="WhatsApp meal" className="max-h-52 mx-auto rounded-2xl object-cover" />
              ) : (
                <div className="flex flex-col items-center gap-1 text-terracotta-600">
                  <Camera className="w-7 h-7" />
                  <span className="font-bold text-sm">Upload meal photo from WhatsApp</span>
                </div>
              )}
            </div>
            <input type="file" accept="image/*" className="hidden" onChange={handlePhoto} />
          </label>

          <textarea
            rows={2}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            placeholder="What did she have? (e.g., Office lunch: 2 chapati, chicken, salad, sambar)"
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3.5 py-2.5 text-sm font-semibold"
          />

          <div className="flex flex-wrap gap-1.5 max-h-28 overflow-y-auto">
            {catalog.map((c) => {
              const active = selectedFoods.includes(c.name);
              return (
                <button
                  type="button"
                  key={c.id}
                  onClick={() =>
                    setSelectedFoods((prev) => (active ? prev.filter((x) => x !== c.name) : [...prev, c.name]))
                  }
                  className={`px-2.5 py-1 rounded-full text-xs font-bold border-2 ${
                    active ? 'bg-sage-500 text-white border-sage-600' : 'bg-white text-ink border-[#E4DACB]'
                  }`}
                >
                  {active ? '✓ ' : '+ '}
                  {c.name}
                </button>
              );
            })}
          </div>

          <div className="flex gap-2 flex-wrap">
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
              {fissureFiber ? '✓ ' : ''}🍈 Fissure-Friendly Fiber
            </button>
          </div>

          <button type="submit" disabled={busy} className="btn-duo-terra w-full py-3">
            <Upload className="w-4 h-4" />
            {busy ? 'Uploading...' : 'Save Meal for Her'}
          </button>
        </form>

        {/* Quick Water & Walk Proxy */}
        <div className="duo-card p-4 space-y-4 h-fit">
          <div className="space-y-2">
            <div className="font-display font-bold text-ink flex items-center gap-1.5">
              <Droplets className="w-4 h-4 text-[#3A9AD9]" /> Quick Water Log
            </div>
            <button onClick={() => quickWater(250)} className="btn-duo-soft w-full text-xs">
              +250 ml Glass for Her
            </button>
            <button onClick={() => quickWater(500)} className="btn-duo-sage w-full text-xs">
              +500 ml Bottle for Her
            </button>
          </div>

          <div className="space-y-2 pt-2 border-t border-[#EDE4D8]">
            <div className="font-display font-bold text-ink flex items-center gap-1.5">
              <Footprints className="w-4 h-4 text-sage-600" /> Quick Walk Log
            </div>
            <button onClick={() => quickWalk(1500, 'Office Commute')} className="btn-duo-soft w-full text-xs">
              +1,500 Commute Steps
            </button>
            <button onClick={() => quickWalk(2500, 'Campus Walk')} className="btn-duo-soft w-full text-xs">
              +2,500 Campus Steps
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
