import { useEffect, useState } from 'react';
import { CheckCircle2, Heart, KeyRound, Send, Sparkles, Trash2, XCircle } from 'lucide-react';
import { api } from '../../lib/api';
import type { AiConfigStatusDto, ComfortNoteRecord, DailyDigestDto, TestAiKeyResultDto } from '../../types';

export function NotesSettingsPage({ onToast }: { onToast: (msg: string) => void }) {
  const [notes, setNotes] = useState<ComfortNoteRecord[]>([]);
  const [aiCfg, setAiCfg] = useState<AiConfigStatusDto | null>(null);
  const [digests, setDigests] = useState<DailyDigestDto[]>([]);
  const [message, setMessage] = useState('');
  const [moodContext, setMoodContext] = useState('any');

  const [apiKeyInput, setApiKeyInput] = useState('');
  const [modelName, setModelName] = useState('gemini-3.5-flash-lite');
  const [dailyLimit, setDailyLimit] = useState(25);
  const [isEnabled, setIsEnabled] = useState(false);
  const [testResult, setTestResult] = useState<TestAiKeyResultDto | null>(null);
  const [busyAi, setBusyAi] = useState(false);
  const [busyDigest, setBusyDigest] = useState(false);

  const load = async () => {
    const [n, a, d] = await Promise.all([
      api.get<ComfortNoteRecord[]>('/api/admin/notes'),
      api.get<AiConfigStatusDto>('/api/admin/ai-config'),
      api.get<DailyDigestDto[]>('/api/admin/digest/latest'),
    ]);
    setNotes(n);
    setAiCfg(a);
    setDigests(d);
    setModelName(a.modelName);
    setDailyLimit(a.dailyCallLimit);
    setIsEnabled(a.isEnabled);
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

  const saveAiConfig = async () => {
    setBusyAi(true);
    try {
      const updated = await api.put<AiConfigStatusDto>('/api/admin/ai-config', {
        apiKey: apiKeyInput.trim() || null,
        modelName,
        isEnabled: apiKeyInput.trim() ? true : isEnabled,
        dailyCallLimit: dailyLimit,
      });
      setAiCfg(updated);
      setIsEnabled(updated.isEnabled);
      setApiKeyInput('');
      onToast(updated.hasKeyConfigured ? 'Gemini key encrypted & saved server-side!' : 'AI preferences updated.');
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Failed to save AI config');
    } finally {
      setBusyAi(false);
    }
  };

  const testConnection = async () => {
    setBusyAi(true);
    setTestResult(null);
    try {
      const res = await api.post<TestAiKeyResultDto>('/api/admin/ai-config/test', {
        apiKey: apiKeyInput.trim() || null,
        modelName,
      });
      setTestResult(res);
      await load();
    } catch (err) {
      setTestResult({ success: false, message: err instanceof Error ? err.message : 'Test failed', latencyMs: 0 });
    } finally {
      setBusyAi(false);
    }
  };

  const removeKey = async () => {
    const updated = await api.delete('/api/admin/ai-config/key').then(() =>
      api.get<AiConfigStatusDto>('/api/admin/ai-config')
    );
    setAiCfg(updated);
    setIsEnabled(false);
    setTestResult(null);
    onToast('Gemini key removed — switched back to built-in Nutrition Catalog.');
  };

  const generateDigest = async () => {
    setBusyDigest(true);
    try {
      const d = await api.post<DailyDigestDto>('/api/admin/digest/generate');
      onToast(d.generatedBy === 'gemini' ? 'Gemini daily digest generated! ✨' : 'Daily care digest generated!');
      await load();
    } finally {
      setBusyDigest(false);
    }
  };

  return (
    <div className="space-y-4">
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
            <div className="space-y-2 max-h-56 overflow-y-auto pr-1">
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

        {/* Encrypted Gemini BYOK Settings */}
        <div className="duo-card p-5 space-y-3 h-fit">
          <div className="flex items-center justify-between gap-2">
            <h2 className="font-display text-xl font-bold text-ink flex items-center gap-2">
              <KeyRound className="w-5 h-5 text-sage-600" />
              Gemini AI Key (Optional BYOK)
            </h2>
            <span className={`px-2.5 py-0.5 rounded-full font-extrabold text-[11px] ${aiCfg?.isEnabled ? 'bg-sage-500 text-white' : 'bg-oat text-muted'}`}>
              {aiCfg?.isEnabled ? 'Active' : 'Fallback Mode'}
            </span>
          </div>
          <p className="text-xs font-semibold text-muted leading-relaxed">
            Completely hidden from her app. Your key is <strong>encrypted at rest server-side</strong> (ASP.NET Data Protection) and never sent back to the browser. Leave blank anytime to use the free built-in <strong>Indian PG Nutrition Catalog</strong>.
          </p>

          <div>
            <label className="block text-xs font-bold text-muted mb-1">
              Gemini API Key {aiCfg?.keyPreview ? `(Saved: ${aiCfg.keyPreview})` : ''}
            </label>
            <input
              type="password"
              value={apiKeyInput}
              onChange={(e) => setApiKeyInput(e.target.value)}
              placeholder={aiCfg?.hasKeyConfigured ? 'Enter new key to replace saved key' : 'Paste AIza... key from Google AI Studio'}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
            />
          </div>

          <div className="grid grid-cols-2 gap-2.5">
            <div>
              <label className="block text-xs font-bold text-muted mb-1">Model</label>
              <input
                list="gemini-model-options"
                value={modelName}
                onChange={(e) => setModelName(e.target.value)}
                placeholder="gemini-3.5-flash-lite"
                className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-2.5 py-2 text-sm font-semibold"
              />
              <datalist id="gemini-model-options">
                <option value="gemini-3.5-flash-lite" />
                <option value="gemini-3.5-flash" />
                <option value="gemini-3.0-flash" />
                <option value="gemini-2.5-pro" />
              </datalist>
            </div>
            <div>
              <label className="block text-xs font-bold text-muted mb-1">Daily Call Cap</label>
              <input
                type="number"
                min={5}
                max={200}
                value={dailyLimit}
                onChange={(e) => setDailyLimit(Number(e.target.value))}
                className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
              />
            </div>
          </div>

          {aiCfg?.hasKeyConfigured && (
            <label className="flex items-center gap-2 text-xs font-bold text-ink bg-cream px-3 py-2 rounded-xl border border-[#EDE4D8] cursor-pointer">
              <input type="checkbox" checked={isEnabled} onChange={(e) => setIsEnabled(e.target.checked)} />
              Enable live Gemini photo analysis & end-of-day digest
            </label>
          )}

          <div className="flex gap-2">
            <button type="button" disabled={busyAi} onClick={testConnection} className="btn-duo-soft flex-1 text-xs py-2.5">
              Test Connection
            </button>
            <button type="button" disabled={busyAi} onClick={saveAiConfig} className="btn-duo-sage flex-1 text-xs py-2.5">
              Save Encrypted
            </button>
          </div>

          {aiCfg?.hasKeyConfigured && (
            <button type="button" onClick={removeKey} className="text-xs font-bold text-blush-600 hover:underline">
              Remove saved API key
            </button>
          )}

          {testResult && (
            <div className={`rounded-2xl p-3 text-xs font-bold flex items-start gap-2 ${testResult.success ? 'bg-sage-50 text-sage-700' : 'bg-blush-50 text-blush-600'}`}>
              {testResult.success ? <CheckCircle2 className="w-4 h-4 shrink-0" /> : <XCircle className="w-4 h-4 shrink-0" />}
              <span>{testResult.message} {testResult.latencyMs > 0 ? `(${testResult.latencyMs} ms)` : ''}</span>
            </div>
          )}

          {aiCfg && (
            <div className="text-[11px] font-bold text-muted bg-oat rounded-2xl p-3">
              {aiCfg.statusNote}
              {aiCfg.lastTestStatus ? ` · Last test: ${aiCfg.lastTestStatus}` : ''}
            </div>
          )}
        </div>
      </div>

      {/* End-of-Day Dual Digest Generator */}
      <div className="duo-card p-5 space-y-3">
        <div className="flex items-center justify-between gap-2 flex-wrap">
          <div>
            <h2 className="font-display text-lg font-bold text-ink flex items-center gap-2">
              <Sparkles className="w-5 h-5 text-amberwarm-600" />
              End-of-Day Dual Digest
            </h2>
            <p className="text-xs font-semibold text-muted">
              Generates a warm recap for her app AND a caring action summary for you (uses Gemini when active, or built-in rule engine).
            </p>
          </div>
          <button type="button" disabled={busyDigest} onClick={generateDigest} className="btn-duo-amber text-xs py-2.5 px-4">
            <Sparkles className="w-4 h-4" />
            {busyDigest ? 'Generating...' : 'Generate Today’s Digest'}
          </button>
        </div>

        {digests.length > 0 ? (
          <div className="space-y-3">
            {digests.slice(0, 3).map((d) => (
              <div key={d.digestDate} className="grid md:grid-cols-2 gap-3 bg-cream rounded-2xl p-3.5 border border-[#EDE4D8]">
                <div>
                  <div className="text-[10px] font-extrabold uppercase text-sage-700 mb-1">
                    For Her · {d.digestDate} ({d.generatedBy === 'gemini' ? 'Gemini ✨' : 'Rule Engine'})
                  </div>
                  <p className="text-xs font-bold text-ink leading-relaxed">{d.summaryForHer}</p>
                </div>
                <div>
                  <div className="text-[10px] font-extrabold uppercase text-terracotta-600 mb-1">
                    For You (Partner Insight)
                  </div>
                  <p className="text-xs font-bold text-ink leading-relaxed">{d.summaryForPartner}</p>
                </div>
              </div>
            ))}
          </div>
        ) : (
          <div className="text-xs font-semibold text-muted bg-oat/50 rounded-2xl p-3 text-center">
            No daily digests generated yet — click “Generate Today’s Digest” to preview right now!
          </div>
        )}
      </div>
    </div>
  );
}
