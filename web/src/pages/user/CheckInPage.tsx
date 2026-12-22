import { useState } from 'react';
import { Sparkles } from 'lucide-react';
import { api } from '../../lib/api';
import { burstConfetti } from '../../components/UI';
import { Mascot } from '../../components/Mascot';
import type { TodayDashboardDto } from '../../types';

const MOODS = [
  { label: 'Happy / Relieved', emoji: '😊' },
  { label: 'Calm', emoji: '🌿' },
  { label: 'Tired', emoji: '😴' },
  { label: 'Stressed from work', emoji: '😵‍💫' },
  { label: 'Irritable / Heavy', emoji: '🌧️' },
];

const PHYSICAL_TAGS = [
  'Stomach pinch / gas',
  'Left ovary twinge',
  'Right ovary twinge',
  'Fissure felt comfortable',
  'Mild discomfort',
  'Bloating',
  'Light & pain-free',
];

/**
 * Simple, gentle mood & body comfort check-in for Her.
 * Intentionally excludes cycle predictions, ovulation dates, or phase labels.
 */
export function CheckInPage({
  data,
  onRefresh,
  onToast,
}: {
  data: TodayDashboardDto;
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
}) {
  const existing = data.checkIn;
  const [mood, setMood] = useState(existing?.mood || 'Calm');
  const [tags, setTags] = useState<string[]>(existing?.physicalTags || []);
  const [fissureComfort, setFissureComfort] = useState(existing?.fissureComfort || 4);
  const [energyLevel, setEnergyLevel] = useState(existing?.energyLevel || 3);
  const [mucusNote, setMucusNote] = useState(existing?.cervicalMucusNote || '');
  const [freeNote, setFreeNote] = useState(existing?.freeNote || '');
  const [saving, setSaving] = useState(false);

  const toggleTag = (t: string) => {
    setTags((prev) => (prev.includes(t) ? prev.filter((x) => x !== t) : [...prev, t]));
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const res = await api.post<{ message: string; xpAwarded: number }>('/api/companion/checkin', {
        mood,
        physicalTags: tags,
        fissureComfort,
        energyLevel,
        cervicalMucusNote: mucusNote || null,
        freeNote: freeNote || null,
      });
      if (res.xpAwarded > 0) burstConfetti();
      onToast(res.xpAwarded > 0 ? `${res.message} +${res.xpAwarded} XP` : res.message);
      await onRefresh();
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Failed to save check-in');
    } finally {
      setSaving(false);
    }
  };

  return (
    <form onSubmit={handleSave} className="space-y-4 pb-6">
      <div className="duo-card p-4 flex items-center gap-3">
        <Mascot mood={data.periodModeActive ? 'cozy' : 'happy'} size={70} />
        <div>
          <h2 className="font-display font-bold text-ink text-lg">Gentle Daily Check-In</h2>
          <p className="text-xs font-semibold text-muted">
            No right or wrong answers — just listen to how you feel today.
          </p>
        </div>
      </div>

      {/* Mood Picker */}
      <div className="duo-card p-4 space-y-2.5">
        <div className="text-sm font-display font-bold text-ink">How does your mood feel right now?</div>
        <div className="grid grid-cols-2 gap-2">
          {MOODS.map((m) => (
            <button
              type="button"
              key={m.label}
              onClick={() => setMood(m.label)}
              className={`p-3 rounded-2xl border-2 text-left font-bold text-xs flex items-center gap-2 transition-all active:scale-95 ${
                mood === m.label
                  ? 'bg-sage-500 text-white border-sage-600'
                  : 'bg-cream text-ink border-[#E4DACB]'
              }`}
            >
              <span className="text-lg">{m.emoji}</span>
              <span>{m.label}</span>
            </button>
          ))}
        </div>
      </div>

      {/* Energy & Fissure Comfort */}
      <div className="duo-card p-4 space-y-4">
        <div>
          <div className="flex justify-between text-sm font-display font-bold text-ink mb-2">
            <span>Energy Level</span>
            <span className="text-sage-700">{energyLevel} / 5</span>
          </div>
          <div className="grid grid-cols-5 gap-2">
            {[1, 2, 3, 4, 5].map((n) => (
              <button
                type="button"
                key={n}
                onClick={() => setEnergyLevel(n)}
                className={`py-2.5 rounded-xl font-extrabold text-sm border-2 ${
                  energyLevel === n
                    ? 'bg-amberwarm-500 text-white border-amberwarm-600'
                    : 'bg-cream text-muted border-[#E4DACB]'
                }`}
              >
                {n}
              </button>
            ))}
          </div>
        </div>

        <div>
          <div className="flex justify-between text-sm font-display font-bold text-ink mb-2">
            <span>Fissure & Tummy Comfort</span>
            <span className="text-sage-700">{fissureComfort} / 5</span>
          </div>
          <div className="grid grid-cols-5 gap-2">
            {[1, 2, 3, 4, 5].map((n) => (
              <button
                type="button"
                key={n}
                onClick={() => setFissureComfort(n)}
                className={`py-2.5 rounded-xl font-extrabold text-sm border-2 ${
                  fissureComfort === n
                    ? 'bg-sage-500 text-white border-sage-600'
                    : 'bg-cream text-muted border-[#E4DACB]'
                }`}
              >
                {n}
              </button>
            ))}
          </div>
        </div>
      </div>

      {/* Physical Comfort Tags */}
      <div className="duo-card p-4 space-y-2.5">
        <div className="text-sm font-display font-bold text-ink">Physical notes (optional)</div>
        <div className="flex flex-wrap gap-1.5">
          {PHYSICAL_TAGS.map((t) => {
            const active = tags.includes(t);
            return (
              <button
                type="button"
                key={t}
                onClick={() => toggleTag(t)}
                className={`px-3 py-1.5 rounded-full text-xs font-extrabold border-2 transition-all ${
                  active
                    ? 'bg-terracotta-500 text-white border-terracotta-600'
                    : 'bg-cream text-muted border-[#E4DACB]'
                }`}
              >
                {active ? '✓ ' : '+ '}
                {t}
              </button>
            );
          })}
        </div>

        <input
          type="text"
          value={mucusNote}
          onChange={(e) => setMucusNote(e.target.value)}
          placeholder="Optional discharge / cervical note"
          className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3.5 py-2.5 text-sm font-semibold focus:outline-none focus:border-sage-500"
        />

        <textarea
          value={freeNote}
          onChange={(e) => setFreeNote(e.target.value)}
          rows={2}
          placeholder="Anything else on your mind today?"
          className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3.5 py-2.5 text-sm font-semibold focus:outline-none focus:border-sage-500"
        />
      </div>

      <button type="submit" disabled={saving} className="btn-duo-sage w-full py-3.5 text-base">
        <Sparkles className="w-5 h-5" />
        {saving ? 'Saving...' : 'Save Check-In (+15 XP)'}
      </button>
    </form>
  );
}
