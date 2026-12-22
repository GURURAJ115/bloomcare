import { useEffect, useState } from 'react';
import { Check, Footprints, Heart, Play, Sparkles, Square } from 'lucide-react';
import { api } from '../../lib/api';
import { burstConfetti, ProgressBar } from '../../components/UI';
import type { TodayDashboardDto, WorkoutSummaryDto } from '../../types';

const DAY_NAMES = ['Period', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];

export function MovePage({
  data,
  onRefresh,
  onToast,
}: {
  data: TodayDashboardDto;
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
}) {
  const [plan, setPlan] = useState<WorkoutSummaryDto[]>([]);
  const [customSteps, setCustomSteps] = useState('');
  const [timerSec, setTimerSec] = useState(0);
  const [running, setRunning] = useState(false);

  useEffect(() => {
    api.get<WorkoutSummaryDto[]>('/api/activity/workouts/plan').then(setPlan);
  }, []);

  useEffect(() => {
    if (!running) return;
    const id = setInterval(() => setTimerSec((s) => s + 1), 1000);
    return () => clearInterval(id);
  }, [running]);

  const addWalk = async (steps: number, label: string) => {
    const res = await api.post<{ totalSteps: number; xpAwarded: number }>('/api/activity/walks', {
      steps,
      label,
    });
    if (res.xpAwarded > 0) burstConfetti();
    onToast(`+${steps.toLocaleString()} steps logged! Total: ${res.totalSteps.toLocaleString()}`);
    await onRefresh();
  };

  const togglePeriodMode = async () => {
    const next = !data.periodModeActive;
    const res = await api.post<{ message: string }>('/api/activity/period-mode', { active: next });
    if (next) burstConfetti();
    onToast(res.message);
    await onRefresh();
  };

  const completeWorkout = async () => {
    const w = data.todayWorkout;
    const mins = timerSec > 30 ? Math.ceil(timerSec / 60) : w.durationMinutes || 15;
    const res = await api.post<{ message: string }>('/api/activity/workouts/complete', {
      workoutTemplateId: w.templateId,
      durationMinutes: mins,
      periodModeUsed: data.periodModeActive,
      energyAfter: 'good',
    });
    setRunning(false);
    setTimerSec(0);
    burstConfetti();
    onToast(res.message);
    await onRefresh();
  };

  const formatTimer = (sec: number) => {
    const m = Math.floor(sec / 60);
    const s = sec % 60;
    return `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
  };

  const tw = data.todayWorkout;

  return (
    <div className="space-y-4 pb-6">
      {/* Period Mode Cozy Toggle */}
      <div className={`${data.periodModeActive ? 'duo-card-cozy border-blush-400' : 'duo-card'} p-4`}>
        <div className="flex items-center justify-between gap-3">
          <div>
            <div className="flex items-center gap-1.5 font-display font-bold text-ink text-base">
              <Heart className={`w-4 h-4 ${data.periodModeActive ? 'fill-blush-500 text-blush-500' : 'text-blush-400'}`} />
              <span>Period Mode (Cozy Days 1–3)</span>
            </div>
            <p className="text-xs font-semibold text-muted mt-0.5">
              Swaps workouts to gentle stretching + Legs Up the Wall & turns on your streak shield.
            </p>
          </div>
          <button
            onClick={togglePeriodMode}
            className={data.periodModeActive ? 'btn-duo-blush text-xs py-2 px-3 shrink-0' : 'btn-duo-soft text-xs py-2 px-3 shrink-0'}
          >
            {data.periodModeActive ? 'Cozy ON' : 'Turn ON'}
          </button>
        </div>
      </div>

      {/* Walk & Tech Park Steps Card */}
      <div className="duo-card p-4 space-y-3">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="font-display font-bold text-ink text-lg flex items-center gap-1.5">
              <Footprints className="w-5 h-5 text-sage-600" />
              Tech Park Walk Tracker
            </h2>
            <p className="text-xs font-semibold text-muted">
              Cardio is already covered by your daily campus walks!
            </p>
          </div>
          <div className="text-right">
            <div className="font-display font-bold text-sage-700 text-lg">
              {data.walk.totalSteps.toLocaleString()}
            </div>
            <div className="text-[11px] font-bold text-muted">of {data.walk.targetSteps.toLocaleString()}</div>
          </div>
        </div>

        <ProgressBar value={data.walk.totalSteps} max={data.walk.targetSteps} colorClass="bg-sage-500" heightClass="h-4" />

        <div className="grid grid-cols-2 gap-2">
          <button onClick={() => addWalk(1500, 'Office Commute')} className="btn-duo-soft text-xs py-2.5">
            +1,500 Commute
          </button>
          <button onClick={() => addWalk(2500, 'Campus Walk')} className="btn-duo-sage text-xs py-2.5">
            +2,500 Campus
          </button>
        </div>

        <div className="flex gap-2">
          <input
            type="number"
            value={customSteps}
            onChange={(e) => setCustomSteps(e.target.value)}
            placeholder="Custom steps (e.g., 1200)"
            className="flex-1 rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold focus:outline-none focus:border-sage-500"
          />
          <button
            onClick={() => {
              const s = parseInt(customSteps, 10);
              if (!isNaN(s) && s >= 100) {
                addWalk(s, 'Extra Walk');
                setCustomSteps('');
              }
            }}
            className="btn-duo-soft text-xs px-4"
          >
            Add
          </button>
        </div>
      </div>

      {/* Today's PG Workout Card */}
      <div className={`${tw.isPeriodMode ? 'duo-card-cozy' : 'duo-card'} p-4 space-y-3`}>
        <div className="flex items-start justify-between gap-2">
          <div>
            <span className="px-2.5 py-0.5 rounded-full bg-oat text-ink text-[11px] font-extrabold">
              {tw.isPeriodMode ? 'Cozy Swap Active' : 'Today · Zero Equipment'}
            </span>
            <h2 className="font-display font-bold text-ink text-lg mt-1">{tw.title}</h2>
            <p className="text-xs font-semibold text-muted">{tw.subtitle}</p>
          </div>
          {tw.completedToday && (
            <span className="px-3 py-1 rounded-full bg-sage-500 text-white font-extrabold text-xs inline-flex items-center gap-1">
              <Check className="w-3.5 h-3.5" /> Done!
            </span>
          )}
        </div>

        <div className="space-y-2">
          {tw.exercises.map((ex, i) => (
            <div key={i} className="flex items-center justify-between bg-cream rounded-2xl px-3.5 py-2.5 border border-[#EDE4D8]">
              <div>
                <div className="font-bold text-sm text-ink">{ex.name}</div>
                <div className="text-[11px] font-semibold text-muted">{ex.note}</div>
              </div>
              <span className="text-xs font-extrabold text-terracotta-600 bg-terracotta-50 px-2.5 py-1 rounded-xl shrink-0">
                {ex.reps}
              </span>
            </div>
          ))}
        </div>

        {!tw.isRestDay && (
          <div className="flex gap-2 pt-1">
            <button
              onClick={() => setRunning(!running)}
              className="btn-duo-soft flex-1 text-sm"
            >
              {running ? <Square className="w-4 h-4 fill-ink" /> : <Play className="w-4 h-4 fill-ink" />}
              {running ? `Pause ${formatTimer(timerSec)}` : timerSec > 0 ? `Resume ${formatTimer(timerSec)}` : 'Start Timer'}
            </button>
            <button onClick={completeWorkout} className="btn-duo-sage flex-1 text-sm">
              <Sparkles className="w-4 h-4" />
              {tw.completedToday ? 'Log Again' : 'Complete +30 XP'}
            </button>
          </div>
        )}
      </div>

      {/* Weekly Schedule Overview */}
      <div className="duo-card p-4 space-y-2.5">
        <h3 className="font-display font-bold text-ink text-base">Weekly Lean PCOS Planner</h3>
        <div className="space-y-2">
          {plan
            .filter((p) => !p.isPeriodMode)
            .map((p) => (
              <div
                key={p.templateId}
                className={`rounded-2xl px-3 py-2.5 border-2 flex items-center justify-between ${
                  p.dayOfWeekNumber === tw.dayOfWeekNumber
                    ? 'bg-sage-50 border-sage-400'
                    : 'bg-cream border-[#EDE4D8]'
                }`}
              >
                <div className="flex items-center gap-2.5">
                  <span className="w-10 text-xs font-extrabold text-terracotta-600">
                    {DAY_NAMES[p.dayOfWeekNumber]}
                  </span>
                  <div>
                    <div className="font-bold text-xs text-ink">{p.title}</div>
                    <div className="text-[11px] font-semibold text-muted">{p.subtitle}</div>
                  </div>
                </div>
                {p.durationMinutes > 0 && (
                  <span className="text-[11px] font-extrabold text-sage-700">{p.durationMinutes}m</span>
                )}
              </div>
            ))}
        </div>
      </div>
    </div>
  );
}
