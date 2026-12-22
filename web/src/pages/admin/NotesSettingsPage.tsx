import { useEffect, useState } from 'react';
import { Heart, Send, Sparkles, Trash2 } from 'lucide-react';
import { api } from '../../lib/api';
import type { AiConfigStatusDto, ComfortNoteRecord } from '../../types';

export function NotesSettingsPage({ onToast }: { onToast: (msg: string) => void }) {
  const [notes, setNotes] = useState<ComfortNoteRecord[]>([]);
  const [aiCfg, setAiCfg] = useState<AiConfigStatusDto | null>(null);
  const [message, setMessage] = useState('');
  const [moodContext, setMoodContext] = useState('any');
  const [modelName, setModelName] = useState('gemini-2.5-flash');
  const [dailyLimit, setDailyLimit] = useState(25);

  const load = async () => {
    const [n, a] = await Promise.all([
      api.get<ComfortNoteRecord[]>('/api/admin/notes'),
      api.get<AiConfigStatusDto>('/api/admin/ai-config'),
    ]);
    setNotes(n);
    setAiCfg(a);
    setModelName(a.modelName);
    setDailyLimit(a.dailyCallLimit);
  };

  useEffect(() => {
    load();
  }, []);

  const sendNote = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!message.trim()) return;
    await api.post('/api/admin/notes', { message, moodContext });
    setMessage('');
    onToast('Comfort Note pinned to her home banner today! 💛');
    await load();
  };

  const deleteNote = async (id: number) => {
    await api.delete(`/api/admin/notes/${id}`);
    await load();
  };

  const saveAiPrefs = async () => {
    const updated = await api.put<AiConfigStatusDto>('/api/admin/ai-config', {
      modelName,
      isEnabled: false,
      dailyCallLimit: dailyLimit,
    });
    setAiCfg(updated);
    onToast('AI preferences saved (live encrypted key lands in Phase 2).');
  };

  return (
    <div className="grid md:grid-cols-2 gap-4">
      {/* Send Comfort Note */}
      <div className="space-y-4">
        <form onSubmit={sendNote} className="duo-card p-5 space-y-3">
          <h1 className="font-display text-xl font-bold text-ink flex items-center gap-2">
            <Heart className="w-5 h-5 text-terracotta-500 fill-terracotta-500" />
            Send a Comfort Note
          </h1>
          <p className="text-xs font-semibold text-muted">
            Shows up immediately at the top of her BloomCare home screen. Keep it warm, never lecturing!
          </p>
          <textarea
            rows={3}
            value={message}
            onChange={(e) => setMessage(e.target.value)}
            placeholder="e.g., Hope office isn't too crazy today! Grab your seed laddoo & sip water — proud of you always."
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3.5 py-2.5 text-sm font-semibold"
          />
          <select
            value={moodContext}
            onChange={(e) => setMoodContext(e.target.value)}
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
          >
            <option value="any">Pin for Today (Any mood)</option>
            <option value="stressed">For stressed office days</option>
            <option value="pre_period">For heavy pre-period days</option>
            <option value="period">For cozy Period Mode days</option>
          </select>
          <button type="submit" className="btn-duo-terra w-full py-2.5">
            <Send className="w-4 h-4" />
            Pin Note to Her Banner
          </button>
        </form>

        <div className="duo-card p-4 space-y-2">
          <div className="font-display font-bold text-ink text-sm">Saved Notes</div>
          <div className="space-y-2 max-h-60 overflow-y-auto pr-1">
            {notes.map((n) => (
              <div key={n.id} className="bg-cream rounded-2xl p-3 border border-[#EDE4D8] flex justify-between gap-2">
                <div>
                  <div className="text-xs font-bold text-ink">“{n.message}”</div>
                  <div className="text-[10px] font-extrabold text-muted mt-1 uppercase">
                    {n.isSystemSeed ? 'Built-in rotation' : 'From you'} · {n.moodContext}
                  </div>
                </div>
                {!n.isSystemSeed && (
                  <button onClick={() => deleteNote(n.id)} className="text-muted hover:text-blush-600 p-1 h-fit">
                    <Trash2 className="w-4 h-4" />
                  </button>
                )}
              </div>
            ))}
          </div>
        </div>
      </div>

      {/* Gemini BYOK Phase 2 Ready Card */}
      <div className="duo-card p-5 space-y-3 h-fit">
        <div className="flex items-center justify-between">
          <h2 className="font-display text-xl font-bold text-ink flex items-center gap-2">
            <Sparkles className="w-5 h-5 text-sage-600" />
            Gemini AI Settings
          </h2>
          <span className="px-2.5 py-0.5 rounded-full bg-sage-100 text-sage-700 font-extrabold text-[11px]">
            Phase 2 Ready
          </span>
        </div>
        <p className="text-xs font-semibold text-muted leading-relaxed">
          Optional & completely hidden from her app. Right now the built-in <strong>Indian PG Nutrition Catalog</strong> estimates protein & fiber with zero API key needed. In Phase 2, you'll paste your Gemini key here (encrypted server-side in `.NET`) to unlock live meal photo analysis & nightly dual insights.
        </p>

        <div>
          <label className="block text-xs font-bold text-muted mb-1">Preferred Gemini Model</label>
          <input
            value={modelName}
            onChange={(e) => setModelName(e.target.value)}
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
          />
        </div>
        <div>
          <label className="block text-xs font-bold text-muted mb-1">Daily AI Call Limit (Quota Guardrail)</label>
          <input
            type="number"
            min={5}
            max={200}
            value={dailyLimit}
            onChange={(e) => setDailyLimit(Number(e.target.value))}
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
          />
        </div>

        <button onClick={saveAiPrefs} className="btn-duo-sage w-full py-2.5 text-sm">
          Save AI Preferences
        </button>

        {aiCfg && (
          <div className="text-[11px] font-bold text-muted bg-oat rounded-2xl p-3">
            Status: {aiCfg.hasKeyConfigured ? 'Key configured' : 'Using built-in Nutrition Catalog (No key required)'}
          </div>
        )}
      </div>
    </div>
  );
}
