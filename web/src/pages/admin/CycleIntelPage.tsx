import { useEffect, useMemo, useState } from 'react';
import { AlertTriangle, CalendarHeart, Edit3, FileDown, Lock, Plus, Trash2, X } from 'lucide-react';
import { api, TOKEN_KEY } from '../../lib/api';
import type { BoyfriendCycleIntelligenceDto, CycleRecordDto, DayPhaseForecastDto } from '../../types';

interface GroupedPhaseCard {
  phaseName: string;
  startDate: string;
  endDate: string;
  startDay: number;
  endDay: number;
  moodExpectation: string;
  careTip: string;
  isOvulationWindow: boolean;
  isPeriodWindow: boolean;
  isPrePeriodDipWindow: boolean;
  includesToday: boolean;
}

function groupForecastByPhase(days: DayPhaseForecastDto[], todayDate: string): GroupedPhaseCard[] {
  const groups: GroupedPhaseCard[] = [];
  for (const d of days) {
    const last = groups[groups.length - 1];
    if (last && last.phaseName === d.phaseName) {
      last.endDate = d.date;
      last.endDay = d.cycleDay;
      if (d.date === todayDate) last.includesToday = true;
    } else {
      groups.push({
        phaseName: d.phaseName,
        startDate: d.date,
        endDate: d.date,
        startDay: d.cycleDay,
        endDay: d.cycleDay,
        moodExpectation: d.moodExpectation,
        careTip: d.careTip,
        isOvulationWindow: d.isOvulationWindow,
        isPeriodWindow: d.isPeriodWindow,
        isPrePeriodDipWindow: d.isPrePeriodDipWindow,
        includesToday: d.date === todayDate,
      });
    }
  }
  return groups;
}

function fmtShort(iso: string) {
  const d = new Date(iso + 'T00:00:00');
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
}

export function CycleIntelPage({ onToast }: { onToast: (msg: string) => void }) {
  const [data, setData] = useState<BoyfriendCycleIntelligenceDto | null>(null);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [flowDays, setFlowDays] = useState(7);
  const [approx, setApprox] = useState(false);
  const [delayed, setDelayed] = useState(false);
  const [activateCozy, setActivateCozy] = useState(false);
  const [notes, setNotes] = useState('');

  const load = async () => {
    const res = await api.get<BoyfriendCycleIntelligenceDto>('/api/admin/cycle');
    setData(res);
  };

  useEffect(() => {
    load();
  }, []);

  const groupedPhases = useMemo(
    () => (data ? groupForecastByPhase(data.upcomingDays, data.todayDate) : []),
    [data]
  );

  const resetForm = () => {
    setEditingId(null);
    setStartDate('');
    setEndDate('');
    setFlowDays(7);
    setApprox(false);
    setDelayed(false);
    setActivateCozy(false);
    setNotes('');
  };

  const beginEdit = (rec: CycleRecordDto) => {
    setEditingId(rec.id);
    setStartDate(rec.periodStartDate);
    setEndDate(rec.periodEndDate || '');
    setFlowDays(rec.estimatedFlowDays);
    setApprox(rec.isApproximateDate);
    setDelayed(rec.wasDelayed);
    setNotes(rec.notes || '');
    setActivateCozy(false);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  };

  const submitForm = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!startDate) return;
    try {
      let updated: BoyfriendCycleIntelligenceDto;
      if (editingId != null) {
        updated = await api.put<BoyfriendCycleIntelligenceDto>(`/api/admin/cycle/${editingId}`, {
          periodStartDate: startDate,
          periodEndDate: endDate || null,
          estimatedFlowDays: flowDays,
          isApproximateDate: approx,
          wasDelayed: delayed,
          notes,
        });
        onToast('Period record updated & predictions refreshed!');
      } else {
        updated = await api.post<BoyfriendCycleIntelligenceDto>('/api/admin/cycle', {
          periodStartDate: startDate,
          periodEndDate: endDate || null,
          estimatedFlowDays: flowDays,
          isApproximateDate: approx,
          wasDelayed: delayed,
          notes,
          activateHerPeriodMode: activateCozy,
        });
        onToast('Period record logged & phase estimates refreshed.');
      }
      setData(updated);
      resetForm();
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Failed to save period record');
    }
  };

  const markLatestDelayed = async () => {
    const latest = data?.history[0];
    if (!latest) return;
    const updated = await api.put<BoyfriendCycleIntelligenceDto>(`/api/admin/cycle/${latest.id}`, {
      periodStartDate: latest.periodStartDate,
      periodEndDate: latest.periodEndDate || null,
      estimatedFlowDays: latest.estimatedFlowDays,
      isApproximateDate: latest.isApproximateDate,
      wasDelayed: true,
      notes: latest.notes ? `${latest.notes} (next cycle marked delayed)` : 'Next cycle marked delayed',
    });
    setData(updated);
    onToast('Marked as delayed — keep offering gentle warmth & zero stress!');
  };

  const deleteRecord = async (id: number) => {
    await api.delete(`/api/admin/cycle/${id}`);
    if (editingId === id) resetForm();
    await load();
    onToast('Cycle record removed.');
  };

  const downloadDoctorPdf = async (months: number) => {
    try {
      const apiBase = import.meta.env.VITE_API_URL || 'http://localhost:5128';
      const token = localStorage.getItem(TOKEN_KEY);
      const res = await fetch(`${apiBase}/api/admin/report/doctor-pdf?months=${months}`, {
        headers: token ? { Authorization: `Bearer ${token}` } : {},
      });
      if (!res.ok) throw new Error('Could not generate PDF');
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `BloomCare_Doctor_Summary_${months}mo.pdf`;
      a.click();
      URL.revokeObjectURL(url);
      onToast(`Downloaded ${months}-month Gynecologist Summary PDF!`);
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'PDF download failed');
    }
  };

  if (!data) return <div className="text-center text-muted font-bold py-10">Loading private cycle intel...</div>;

  return (
    <div className="space-y-4">
      {/* Privacy Lock + PCOS Disclaimer */}
      <div className="rounded-3xl bg-amberwarm-50 border-2 border-amberwarm-400 p-4 space-y-1.5">
        <div className="flex items-center gap-2 font-display font-bold text-amberwarm-600 text-sm">
          <Lock className="w-4 h-4" />
          Private Partner View Only (Hidden From Her App)
        </div>
        <p className="text-xs font-bold text-ink/80 flex items-start gap-2">
          <AlertTriangle className="w-4 h-4 text-amberwarm-600 shrink-0 mt-0.5" />
          <span>{data.medicalDisclaimer}</span>
        </p>
      </div>

      {/* Today's Phase & Mood Care Guide */}
      <div className="duo-card p-5 space-y-3">
        <div className="flex items-start justify-between gap-3 flex-wrap">
          <div>
            <span className="px-2.5 py-0.5 rounded-full bg-terracotta-100 text-terracotta-600 font-extrabold text-xs">
              Today · {data.todayDate} {data.currentCycleDay ? `· Cycle Day ${data.currentCycleDay}` : ''}
            </span>
            <h1 className="font-display text-2xl font-bold text-ink mt-1.5 flex items-center gap-2">
              <CalendarHeart className="w-6 h-6 text-terracotta-500" />
              {data.currentPhaseName}
            </h1>
            <p className="text-sm font-semibold text-muted mt-0.5">{data.currentPhaseSummary}</p>
          </div>
          {data.currentCycleDay && data.currentCycleDay >= data.averageCycleLengthDays - 2 && (
            <button onClick={markLatestDelayed} className="btn-duo-soft text-xs py-2 px-3">
              Not started yet? Mark delayed
            </button>
          )}
        </div>

        <div className="grid md:grid-cols-2 gap-3 pt-1">
          <div className="bg-blush-50 border-2 border-blush-100 rounded-2xl p-3.5">
            <div className="text-[11px] font-extrabold uppercase text-blush-600 mb-1">
              Likely Mood & Body Pattern Today
            </div>
            <p className="text-sm font-bold text-ink">{data.moodGuideForToday}</p>
          </div>

          <div className="bg-sage-50 border-2 border-sage-200 rounded-2xl p-3.5">
            <div className="text-[11px] font-extrabold uppercase text-sage-700 mb-1">
              How You Can Support Her Today
            </div>
            <p className="text-sm font-bold text-ink">{data.actionableCareTip}</p>
          </div>
        </div>

        <div className="grid sm:grid-cols-3 gap-2.5 text-xs">
          <div className="bg-cream rounded-2xl p-3 border border-[#EDE4D8]">
            <div className="font-extrabold text-muted">Estimated Egg Release Window</div>
            <div className="font-bold text-ink mt-0.5">{data.estimatedOvulationWindowLabel || 'Need period start date'}</div>
          </div>
          <div className="bg-cream rounded-2xl p-3 border border-[#EDE4D8]">
            <div className="font-extrabold text-muted">Next Period Estimate</div>
            <div className="font-bold text-ink mt-0.5">{data.nextPeriodEstimateLabel || '—'}</div>
          </div>
          <div className="bg-cream rounded-2xl p-3 border border-[#EDE4D8]">
            <div className="font-extrabold text-muted">Cycle Avg Used</div>
            <div className="font-bold text-ink mt-0.5">~{data.averageCycleLengthDays} days (adapts as months log)</div>
          </div>
        </div>
      </div>

      {/* Grouped Upcoming Phase Windows (NO repetitive daily cards!) */}
      <div className="duo-card p-4 space-y-3">
        <div className="flex items-center justify-between flex-wrap gap-2">
          <h2 className="font-display font-bold text-ink text-base">Upcoming Phase Windows (Grouped)</h2>
          <span className="text-[11px] font-bold text-muted">Active window highlighted automatically</span>
        </div>
        <div className="grid md:grid-cols-2 gap-3">
          {groupedPhases.map((g, idx) => (
            <div
              key={`${g.phaseName}-${idx}`}
              className={`rounded-2xl p-4 border-2 space-y-1.5 transition-all ${
                g.includesToday
                  ? 'border-sage-500 bg-sage-50 shadow-sm'
                  : g.isPeriodWindow
                  ? 'bg-blush-50 border-blush-100'
                  : g.isOvulationWindow
                  ? 'bg-sage-50/70 border-sage-200'
                  : g.isPrePeriodDipWindow
                  ? 'bg-amberwarm-50 border-amberwarm-100'
                  : 'bg-cream border-[#EDE4D8]'
              }`}
            >
              <div className="flex items-center justify-between gap-2 flex-wrap">
                <span className="text-xs font-extrabold text-ink">
                  {fmtShort(g.startDate)} {g.endDate !== g.startDate ? `– ${fmtShort(g.endDate)}` : ''}
                </span>
                <div className="flex items-center gap-1.5">
                  <span className="text-[11px] font-extrabold text-terracotta-600">
                    Day{g.endDay !== g.startDay ? `s ${g.startDay}–${g.endDay}` : ` ${g.startDay}`}
                  </span>
                  {g.includesToday && (
                    <span className="px-2 py-0.5 rounded-full bg-sage-500 text-white text-[10px] font-extrabold">
                      Current
                    </span>
                  )}
                </div>
              </div>
              <div className="font-display font-bold text-base text-ink">{g.phaseName}</div>
              <p className="text-xs font-semibold text-muted">{g.moodExpectation}</p>
              <p className="text-xs font-bold text-sage-700 pt-0.5">💛 {g.careTip}</p>
            </div>
          ))}
        </div>
      </div>

      {/* Add / Edit Monthly Period + History */}
      <div className="grid md:grid-cols-2 gap-4">
        <form onSubmit={submitForm} className="duo-card p-4 space-y-3">
          <div className="flex items-center justify-between">
            <h2 className="font-display font-bold text-ink text-base flex items-center gap-1.5">
              {editingId ? <Edit3 className="w-4 h-4 text-terracotta-500" /> : <Plus className="w-4 h-4 text-terracotta-500" />}
              {editingId ? 'Edit Period Record' : 'Log Monthly Period (Day 1)'}
            </h2>
            {editingId && (
              <button type="button" onClick={resetForm} className="text-xs font-bold text-muted flex items-center gap-1 hover:text-ink">
                <X className="w-3.5 h-3.5" /> Cancel
              </button>
            )}
          </div>

          <div className="grid grid-cols-2 gap-2.5">
            <div>
              <label className="block text-xs font-bold text-muted mb-1">Start Date (Day 1)</label>
              <input
                type="date"
                value={startDate}
                onChange={(e) => setStartDate(e.target.value)}
                required
                className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
              />
            </div>
            <div>
              <label className="block text-xs font-bold text-muted mb-1">End Date (optional)</label>
              <input
                type="date"
                value={endDate}
                onChange={(e) => setEndDate(e.target.value)}
                className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
              />
            </div>
          </div>

          <div>
            <label className="block text-xs font-bold text-muted mb-1">Flow Duration (days)</label>
            <input
              type="number"
              min={2}
              max={12}
              value={flowDays}
              onChange={(e) => setFlowDays(Number(e.target.value))}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
            />
          </div>

          <div className="flex flex-wrap gap-2 text-xs font-bold">
            <label className="flex items-center gap-1.5 bg-cream px-3 py-1.5 rounded-xl border border-[#EDE4D8] cursor-pointer">
              <input type="checkbox" checked={approx} onChange={(e) => setApprox(e.target.checked)} />
              Approximate date
            </label>
            <label className="flex items-center gap-1.5 bg-cream px-3 py-1.5 rounded-xl border border-[#EDE4D8] cursor-pointer">
              <input type="checkbox" checked={delayed} onChange={(e) => setDelayed(e.target.checked)} />
              Felt delayed
            </label>
            {!editingId && (
              <label className="flex items-center gap-1.5 bg-blush-50 px-3 py-1.5 rounded-xl border border-blush-100 cursor-pointer">
                <input type="checkbox" checked={activateCozy} onChange={(e) => setActivateCozy(e.target.checked)} />
                Turn on her Cozy Period Mode
              </label>
            )}
          </div>

          <textarea
            rows={2}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            placeholder="Optional note (e.g., started at night, pain-free, light flow)"
            className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
          />

          <button type="submit" className="btn-duo-terra w-full py-2.5 text-sm">
            {editingId ? 'Save Changes' : 'Save Period Record'}
          </button>
        </form>

        <div className="duo-card p-4 space-y-3">
          <div className="flex items-center justify-between gap-2 flex-wrap">
            <h2 className="font-display font-bold text-ink text-base">Logged Period History</h2>
            <div className="flex gap-1.5">
              <button type="button" onClick={() => downloadDoctorPdf(3)} className="btn-duo-soft text-[11px] py-1.5 px-2.5">
                <FileDown className="w-3.5 h-3.5" /> 3m PDF
              </button>
              <button type="button" onClick={() => downloadDoctorPdf(6)} className="btn-duo-sage text-[11px] py-1.5 px-2.5">
                <FileDown className="w-3.5 h-3.5" /> 6m Doctor PDF
              </button>
            </div>
          </div>
          <div className="space-y-2 max-h-72 overflow-y-auto pr-1">
            {data.history.map((rec) => (
              <div key={rec.id} className="bg-cream rounded-2xl p-3 border border-[#EDE4D8] flex justify-between gap-2">
                <div>
                  <div className="font-bold text-sm text-ink">
                    {rec.periodStartDate}
                    {rec.periodEndDate ? ` → ${rec.periodEndDate}` : ''}
                    {rec.isApproximateDate && <span className="text-[10px] text-amberwarm-600 ml-1">(approx)</span>}
                  </div>
                  <div className="text-xs font-semibold text-muted">
                    ~{rec.estimatedFlowDays} days flow
                    {rec.cycleLengthDaysToNext ? ` · Gap to next: ${rec.cycleLengthDaysToNext}d` : ''}
                    {rec.wasDelayed ? ' · Delayed' : ''}
                  </div>
                  {rec.notes && <div className="text-[11px] font-semibold text-ink/80 mt-0.5">{rec.notes}</div>}
                </div>
                <div className="flex items-start gap-1">
                  <button
                    onClick={() => beginEdit(rec)}
                    title="Edit date or note"
                    className="text-muted hover:text-sage-600 p-1"
                  >
                    <Edit3 className="w-4 h-4" />
                  </button>
                  <button
                    onClick={() => deleteRecord(rec.id)}
                    title="Delete record"
                    className="text-muted hover:text-blush-600 p-1"
                  >
                    <Trash2 className="w-4 h-4" />
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
