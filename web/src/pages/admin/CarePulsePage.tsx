import { AlertTriangle, Bell, CheckCircle2, Droplets, Footprints, Heart, MessageCircle, Pill, Utensils } from 'lucide-react';
import { api, resolvePhotoUrl } from '../../lib/api';
import { ProgressBar } from '../../components/UI';
import type { CarePulseDashboardDto } from '../../types';

export function CarePulsePage({
  data,
  onRefresh,
  onToast,
  onGoCycle,
}: {
  data: CarePulseDashboardDto;
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
  onGoCycle: () => void;
}) {
  const ackSignal = async (id: number) => {
    await api.post(`/api/admin/period-signals/${id}/ack`);
    onToast('Signal acknowledged.');
    await onRefresh();
  };

  const remindInChat = async (medId: number, medName: string) => {
    await api.post(`/api/admin/medications/${medId}/remind-chat`);
    onToast(`Sent gentle reminder for ${medName} in chat! 💬`);
  };

  return (
    <div className="space-y-4">
      {/* Period Day 1 Sweet Signal Banner */}
      {data.unreadPeriodSignals.map((sig) => (
        <div
          key={sig.id}
          className="rounded-3xl bg-blush-100 border-2 border-blush-400 p-4 flex items-center justify-between gap-3 flex-wrap"
        >
          <div className="flex items-center gap-3">
            <span className="w-10 h-10 rounded-2xl bg-blush-500 text-white flex items-center justify-center shrink-0">
              <Heart className="w-5 h-5 fill-white" />
            </span>
            <div>
              <div className="font-display font-bold text-blush-600 text-base">
                {sig.message}
              </div>
              <div className="text-xs font-bold text-ink/70">
                Triggered on {sig.signalDate} when she enabled Cozy Period Mode.
              </div>
            </div>
          </div>
          <div className="flex gap-2">
            <button onClick={onGoCycle} className="btn-duo-blush text-xs py-2 px-3">
              Log Day 1
            </button>
            <button onClick={() => ackSignal(sig.id)} className="btn-duo-soft text-xs py-2 px-3">
              Got it
            </button>
          </div>
        </div>
      ))}

      {/* Overview Header Card */}
      <div className="duo-card p-5 grid md:grid-cols-3 gap-4 items-center">
        <div className="md:col-span-2 space-y-1.5">
          <div className="flex items-center gap-2 flex-wrap">
            <span className="px-2.5 py-0.5 rounded-full bg-sage-100 text-sage-700 font-extrabold text-xs">
              🔥 {data.gamification.currentStreak}-day streak
            </span>
            {data.periodModeActive && (
              <span className="px-2.5 py-0.5 rounded-full bg-blush-100 text-blush-600 font-extrabold text-xs">
                Cozy Period Mode ON
              </span>
            )}
            <span className="px-2.5 py-0.5 rounded-full bg-terracotta-100 text-terracotta-600 font-extrabold text-xs">
              🔒 {data.currentCycleDay ? `Day ${data.currentCycleDay} · ` : ''}{data.currentPhaseShortLabel}
            </span>
          </div>
          <h1 className="font-display text-2xl font-bold text-ink">Today's Care Pulse</h1>
          <p className="text-sm font-semibold text-muted">{data.dailyPartnerSummary}</p>
        </div>

        <div className="bg-cream rounded-2xl p-3.5 border-2 border-[#EDE4D8] space-y-1">
          <div className="text-[11px] font-extrabold uppercase text-muted">Latest Check-In</div>
          {data.checkIn ? (
            <>
              <div className="font-display font-bold text-ink text-lg">{data.checkIn.mood}</div>
              <div className="text-xs font-bold text-muted">
                Energy {data.checkIn.energyLevel}/5 · Fissure comfort {data.checkIn.fissureComfort}/5
              </div>
              {data.checkIn.physicalTags.length > 0 && (
                <div className="text-[11px] font-bold text-terracotta-600">
                  {data.checkIn.physicalTags.join(', ')}
                </div>
              )}
            </>
          ) : (
            <div className="text-xs font-bold text-muted">No mood check-in logged yet today.</div>
          )}
        </div>
      </div>

      {/* Key Metrics Row */}
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
        <div className="duo-card p-4 space-y-2">
          <div className="flex items-center gap-2 text-terracotta-600 font-bold text-xs">
            <Utensils className="w-4 h-4" /> Protein
          </div>
          <div className="font-display text-xl font-bold text-ink">
            {data.nutrition.proteinG}g <span className="text-xs text-muted">/ {data.nutrition.proteinTargetG}g</span>
          </div>
          <ProgressBar value={data.nutrition.proteinG} max={data.nutrition.proteinTargetG} colorClass="bg-terracotta-500" heightClass="h-2.5" />
        </div>

        <div className="duo-card p-4 space-y-2">
          <div className="flex items-center gap-2 text-sage-600 font-bold text-xs">
            <Utensils className="w-4 h-4" /> Fiber
          </div>
          <div className="font-display text-xl font-bold text-ink">
            {data.nutrition.fiberG}g <span className="text-xs text-muted">/ {data.nutrition.fiberTargetG}g</span>
          </div>
          <ProgressBar value={data.nutrition.fiberG} max={data.nutrition.fiberTargetG} colorClass="bg-sage-500" heightClass="h-2.5" />
        </div>

        <div className="duo-card p-4 space-y-2">
          <div className="flex items-center gap-2 text-[#3A9AD9] font-bold text-xs">
            <Droplets className="w-4 h-4" /> Water
          </div>
          <div className="font-display text-xl font-bold text-ink">
            {(data.waterFiber.totalWaterMl / 1000).toFixed(2)}L{' '}
            <span className="text-xs text-muted">/ {(data.waterFiber.targetMl / 1000).toFixed(1)}L</span>
          </div>
          <ProgressBar value={data.waterFiber.totalWaterMl} max={data.waterFiber.targetMl} colorClass="bg-[#56B4E9]" heightClass="h-2.5" />
        </div>

        <div className="duo-card p-4 space-y-2">
          <div className="flex items-center gap-2 text-amberwarm-600 font-bold text-xs">
            <Footprints className="w-4 h-4" /> Walk & Routine
          </div>
          <div className="font-display text-xl font-bold text-ink">
            {data.walk.totalSteps.toLocaleString()}{' '}
            <span className="text-xs text-muted">steps</span>
          </div>
          <div className="text-[11px] font-bold text-muted">
            Routine {data.routineDoneCount}/{data.routineTotalCount} · Workout {data.workoutCompleted ? 'Done ✓' : 'Pending'}
          </div>
        </div>
      </div>

      {/* Dual Alerts + Today's Meds Status */}
      <div className="grid md:grid-cols-2 gap-4">
        <div className="duo-card p-4 space-y-3">
          <div className="flex items-center gap-2 font-display font-bold text-ink text-base">
            <Bell className="w-4 h-4 text-terracotta-500" />
            Gentle Alerts for You
          </div>
          {data.alerts.length === 0 ? (
            <div className="bg-sage-50 text-sage-700 rounded-2xl p-3 text-xs font-bold flex items-center gap-2">
              <CheckCircle2 className="w-4 h-4" />
              All clear — no missed reminders right now!
            </div>
          ) : (
            <div className="space-y-2">
              {data.alerts.map((a) => (
                <div
                  key={a.id}
                  className={`rounded-2xl p-3 border-2 text-xs ${
                    a.severity === 'high'
                      ? 'bg-blush-50 border-blush-100'
                      : a.severity === 'medium'
                      ? 'bg-amberwarm-50 border-amberwarm-100'
                      : 'bg-cream border-[#EDE4D8]'
                  }`}
                >
                  <div className="font-extrabold text-ink flex items-center gap-1.5">
                    <AlertTriangle className="w-3.5 h-3.5 text-terracotta-500 shrink-0" />
                    {a.title}
                  </div>
                  <div className="text-muted font-semibold mt-0.5">{a.detail}</div>
                </div>
              ))}
            </div>
          )}
        </div>

        <div className="duo-card p-4 space-y-3">
          <div className="flex items-center gap-2 font-display font-bold text-ink text-base">
            <Pill className="w-4 h-4 text-amberwarm-600" />
            Today's Medicines & Care
          </div>
          <div className="space-y-2">
            {data.medications.map((m) => (
              <div
                key={m.id}
                className="flex items-center justify-between gap-2 bg-cream rounded-2xl px-3.5 py-2.5 border border-[#EDE4D8]"
              >
                <div>
                  <div className="font-bold text-sm text-ink">{m.name}</div>
                  <div className="text-[11px] font-semibold text-muted">
                    {m.itemType === 'topical' ? 'Topical' : 'Oral'} · {m.scheduledTime}
                    {m.remainingDays != null ? ` · ${m.remainingDays}d left` : ''}
                  </div>
                </div>
                <div className="flex items-center gap-1.5 shrink-0">
                  {!m.completedToday && (
                    <button
                      onClick={() => remindInChat(m.id, m.name)}
                      title="Send reminder right into her chat window"
                      className="btn-duo-soft text-[10px] py-1 px-2"
                    >
                      <MessageCircle className="w-3 h-3" /> Chat
                    </button>
                  )}
                  <span
                    className={`px-2.5 py-1 rounded-full text-[11px] font-extrabold ${
                      m.completedToday
                        ? 'bg-sage-100 text-sage-700'
                        : m.partnerAlertDue
                        ? 'bg-blush-100 text-blush-600'
                        : 'bg-amberwarm-100 text-amberwarm-600'
                    }`}
                  >
                    {m.completedToday ? 'Done ✓' : m.partnerAlertDue ? 'Remind her' : 'Upcoming'}
                  </span>
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>

      {/* Today's Uploaded Meals */}
      <div className="duo-card p-4 space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="font-display font-bold text-ink text-base">Today's Meals & Photos</h2>
          <span className="text-[11px] font-extrabold text-muted">{data.nutrition.dataSourceLabel}</span>
        </div>
        {data.todayMeals.length === 0 ? (
          <div className="text-sm font-semibold text-muted py-4 text-center">
            No meals logged today yet. You can also upload a photo she sent on WhatsApp in the "Log for Her" tab!
          </div>
        ) : (
          <div className="grid sm:grid-cols-2 gap-3">
            {data.todayMeals.map((m) => (
              <div key={m.id} className="bg-cream rounded-2xl border border-[#EDE4D8] p-3 space-y-2">
                <div className="flex justify-between text-[11px] font-extrabold">
                  <span className="uppercase text-terracotta-600">{m.intervalTag}</span>
                  <span className="text-muted">~{m.estimatedProteinG}g P · ~{m.estimatedFiberG}g F</span>
                </div>
                {m.photoUrl && (
                  <img
                    src={resolvePhotoUrl(m.photoUrl) || undefined}
                    alt="Meal"
                    className="w-full h-36 object-cover rounded-xl"
                  />
                )}
                <div className="font-bold text-sm text-ink">
                  {m.description || m.selectedFoods.join(', ') || 'Photo meal'}
                </div>
                {m.partnerAlertNote && (
                  <div className="text-[11px] font-bold text-terracotta-600 bg-terracotta-50 px-2.5 py-1.5 rounded-xl">
                    💡 {m.partnerAlertNote}
                  </div>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
