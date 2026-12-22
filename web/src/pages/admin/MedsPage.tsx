import { useEffect, useState } from 'react';
import { Pill, Plus, Trash2 } from 'lucide-react';
import { api } from '../../lib/api';
import type { MedicationItem } from '../../types';

export function MedsPage({
  onRefresh,
  onToast,
}: {
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
}) {
  const [meds, setMeds] = useState<MedicationItem[]>([]);
  const [name, setName] = useState('');
  const [itemType, setItemType] = useState<'oral' | 'topical'>('oral');
  const [timeWindow, setTimeWindow] = useState('night');
  const [scheduledTime, setScheduledTime] = useState('21:45');
  const [instructions, setInstructions] = useState('');
  const [grace, setGrace] = useState(25);
  const [remainingDays, setRemainingDays] = useState('30');

  const load = async () => {
    const res = await api.get<MedicationItem[]>('/api/admin/medications');
    setMeds(res);
  };

  useEffect(() => {
    load();
  }, []);

  const addMed = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!name.trim()) return;
    await api.post('/api/admin/medications', {
      name,
      itemType,
      timeWindow,
      scheduledTime,
      instructions: instructions || 'Take gently as scheduled.',
      graceMinutesBeforePartnerAlert: grace,
      remainingDays: remainingDays ? Number(remainingDays) : null,
    });
    setName('');
    setInstructions('');
    onToast('Medicine / care item added! Both of you will see reminders.');
    await Promise.all([load(), onRefresh()]);
  };

  const remove = async (id: number) => {
    await api.delete(`/api/admin/medications/${id}`);
    await Promise.all([load(), onRefresh()]);
    onToast('Removed.');
  };

  return (
    <div className="grid md:grid-cols-2 gap-4">
      <form onSubmit={addMed} className="duo-card p-5 space-y-3 h-fit">
        <h1 className="font-display text-xl font-bold text-ink flex items-center gap-2">
          <Plus className="w-5 h-5 text-terracotta-500" />
          Add Medicine or Topical Care
        </h1>
        <p className="text-xs font-semibold text-muted">
          When she opens the app at the scheduled window, she gets a warm reminder card. If not marked done within the grace period, it alerts you too!
        </p>

        <div>
          <label className="block text-xs font-bold text-muted mb-1">Name</label>
          <input
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="e.g., Vitamin D3 / Night Soothing Cream"
            required
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
          />
        </div>

        <div className="grid grid-cols-2 gap-2">
          <div>
            <label className="block text-xs font-bold text-muted mb-1">Type</label>
            <select
              value={itemType}
              onChange={(e) => setItemType(e.target.value as 'oral' | 'topical')}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
            >
              <option value="oral">Oral Medicine / Supplement</option>
              <option value="topical">Topical / Apply Care</option>
            </select>
          </div>
          <div>
            <label className="block text-xs font-bold text-muted mb-1">Window</label>
            <select
              value={timeWindow}
              onChange={(e) => setTimeWindow(e.target.value)}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
            >
              <option value="morning">Morning</option>
              <option value="afternoon">Afternoon</option>
              <option value="evening">Evening</option>
              <option value="night">Night</option>
            </select>
          </div>
        </div>

        <div className="grid grid-cols-3 gap-2">
          <div>
            <label className="block text-xs font-bold text-muted mb-1">Time</label>
            <input
              type="time"
              value={scheduledTime}
              onChange={(e) => setScheduledTime(e.target.value)}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-2.5 py-2 text-sm font-semibold"
            />
          </div>
          <div>
            <label className="block text-xs font-bold text-muted mb-1">Alert me after</label>
            <input
              type="number"
              min={5}
              max={180}
              value={grace}
              onChange={(e) => setGrace(Number(e.target.value))}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-2.5 py-2 text-sm font-semibold"
            />
          </div>
          <div>
            <label className="block text-xs font-bold text-muted mb-1">Days left</label>
            <input
              type="number"
              min={0}
              value={remainingDays}
              onChange={(e) => setRemainingDays(e.target.value)}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-2.5 py-2 text-sm font-semibold"
            />
          </div>
        </div>

        <div>
          <label className="block text-xs font-bold text-muted mb-1">Instructions</label>
          <textarea
            rows={2}
            value={instructions}
            onChange={(e) => setInstructions(e.target.value)}
            placeholder="e.g., After dinner with a glass of water / Apply gently before sleep"
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
          />
        </div>

        <button type="submit" className="btn-duo-terra w-full py-2.5">
          Save Care Reminder
        </button>
      </form>

      <div className="duo-card p-5 space-y-3 h-fit">
        <h2 className="font-display text-lg font-bold text-ink flex items-center gap-2">
          <Pill className="w-5 h-5 text-amberwarm-600" />
          Active Medicines & Topical Items
        </h2>
        <div className="space-y-2.5">
          {meds.map((m) => (
            <div key={m.id} className="bg-cream rounded-2xl border border-[#EDE4D8] p-3.5 flex justify-between gap-2">
              <div>
                <div className="flex items-center gap-1.5 flex-wrap">
                  <span className="font-bold text-sm text-ink">{m.name}</span>
                  <span className="text-[10px] font-extrabold uppercase px-2 py-0.5 rounded-full bg-amberwarm-100 text-amberwarm-600">
                    {m.itemType}
                  </span>
                </div>
                <div className="text-xs font-semibold text-muted mt-0.5">
                  {m.timeWindow} · {m.scheduledTime} · Alerts you after {m.graceMinutesBeforePartnerAlert} min
                  {m.remainingDays != null ? ` · ${m.remainingDays}d refill left` : ''}
                </div>
                <div className="text-xs font-semibold text-ink/80 mt-1">{m.instructions}</div>
              </div>
              <button onClick={() => remove(m.id)} className="text-muted hover:text-blush-600 p-1 h-fit">
                <Trash2 className="w-4 h-4" />
              </button>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
