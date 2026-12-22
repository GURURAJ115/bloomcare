import { useEffect, useRef, useState } from 'react';
import {
  Apple,
  Check,
  Clock,
  Droplets,
  Egg,
  Heart,
  Moon,
  Pill,
  Salad,
  Shield,
  Sparkles,
  Sun,
  Utensils,
} from 'lucide-react';
import { Mascot } from '../../components/Mascot';
import { Avatar } from '../../components/Avatar';
import { burstConfetti, ProgressBar } from '../../components/UI';
import { api } from '../../lib/api';
import type { TodayDashboardDto } from '../../types';

function SlotIcon({ name }: { name: string }) {
  const cls = 'w-6 h-6';
  switch (name) {
    case 'droplets': return <Droplets className={cls} />;
    case 'egg': return <Egg className={cls} />;
    case 'utensils': return <Utensils className={cls} />;
    case 'apple': return <Apple className={cls} />;
    case 'salad': return <Salad className={cls} />;
    case 'sparkles': return <Sparkles className={cls} />;
    case 'moon': return <Moon className={cls} />;
    case 'heart': return <Heart className={cls} />;
    default: return <Sun className={cls} />;
  }
}

export function HomePage({
  data,
  onRefresh,
  onToast,
  onGoMeals,
}: {
  data: TodayDashboardDto;
  onRefresh: () => Promise<void>;
  onToast: (msg: string) => void;
  onGoMeals: () => void;
}) {
  // Rock-solid optimistic UI: never lets stale server responses revert rapid taps!
  const [view, setView] = useState<TodayDashboardDto>(data);
  const pendingWritesRef = useRef(0);
  const syncTimerRef = useRef<number | null>(null);

  useEffect(() => {
    // Only accept incoming server snapshot when NO write is currently in flight
    if (pendingWritesRef.current === 0) {
      setView(data);
    }
  }, [data]);

  useEffect(() => {
    return () => {
      if (syncTimerRef.current) window.clearTimeout(syncTimerRef.current);
    };
  }, []);

  const scheduleServerSync = () => {
    if (syncTimerRef.current) window.clearTimeout(syncTimerRef.current);
    syncTimerRef.current = window.setTimeout(async () => {
      if (pendingWritesRef.current === 0) {
        await onRefresh();
      }
    }, 900);
  };

  const { gamification: g, waterFiber: wf, nutrition: n } = view;
  const doneCount = view.routineSlots.filter((r) => r.completed).length;

  const toggleSlot = async (slotId: number) => {
    let nextDone = true;
    setView((prev) => {
      const target = prev.routineSlots.find((s) => s.id === slotId);
      nextDone = target ? !target.completed : true;
      return {
        ...prev,
        routineSlots: prev.routineSlots.map((s) =>
          s.id === slotId ? { ...s, completed: nextDone } : s
        ),
      };
    });
    if (nextDone) burstConfetti();

    pendingWritesRef.current += 1;
    try {
      const res = await api.post<{ completed: boolean; xpAwarded: number; message: string }>(
        `/api/companion/routine/${slotId}/toggle`
      );
      // Confirm exact server boolean for ONLY this slot (never wipes other taps)
      setView((prev) => ({
        ...prev,
        routineSlots: prev.routineSlots.map((s) =>
          s.id === slotId ? { ...s, completed: res.completed } : s
        ),
      }));
      onToast(res.message);
    } catch {
      // Roll back ONLY this slot if the request genuinely failed
      setView((prev) => ({
        ...prev,
        routineSlots: prev.routineSlots.map((s) =>
          s.id === slotId ? { ...s, completed: !nextDone } : s
        ),
      }));
      onToast('Sync failed — please try again.');
    } finally {
      pendingWritesRef.current = Math.max(0, pendingWritesRef.current - 1);
      scheduleServerSync();
    }
  };

  const addWater = async (amountMl: number) => {
    setView((prev) => ({
      ...prev,
      waterFiber: { ...prev.waterFiber, totalWaterMl: prev.waterFiber.totalWaterMl + amountMl },
    }));
    onToast(`+${amountMl} ml logged!`);

    pendingWritesRef.current += 1;
    try {
      const res = await api.post<{ totalWaterMl: number; xpAwarded: number; message: string }>(
        '/api/activity/water',
        { amountMl }
      );
      if (res.xpAwarded > 0) {
        burstConfetti();
        onToast(`${res.message} · +${res.xpAwarded} XP`);
      }
    } catch {
      setView((prev) => ({
        ...prev,
        waterFiber: {
          ...prev.waterFiber,
          totalWaterMl: Math.max(0, prev.waterFiber.totalWaterMl - amountMl),
        },
      }));
      onToast('Could not save water — check connection.');
    } finally {
      pendingWritesRef.current = Math.max(0, pendingWritesRef.current - 1);
      scheduleServerSync();
    }
  };

  const toggleFiber = async (field: 'hadPapaya' | 'hadGuava' | 'hadSalad' | 'hadFlaxseed' | 'hadSeeds') => {
    let payloadSnapshot = {
      hadPapaya: wf.hadPapaya,
      hadGuava: wf.hadGuava,
      hadSalad: wf.hadSalad,
      hadFlaxseed: wf.hadFlaxseed,
      hadSeeds: wf.hadSeeds,
      avoidedDryTriggers: wf.avoidedDryTriggers,
    };

    setView((prev) => {
      const cur = prev.waterFiber;
      const next = {
        hadPapaya: cur.hadPapaya,
        hadGuava: cur.hadGuava,
        hadSalad: cur.hadSalad,
        hadFlaxseed: cur.hadFlaxseed,
        hadSeeds: cur.hadSeeds,
        avoidedDryTriggers: cur.avoidedDryTriggers,
        [field]: !cur[field],
      };
      payloadSnapshot = next;
      const nextCount =
        (next.hadPapaya ? 1 : 0) +
        (next.hadGuava ? 1 : 0) +
        (next.hadSalad ? 1 : 0) +
        (next.hadFlaxseed ? 1 : 0) +
        (next.hadSeeds ? 1 : 0);
      return { ...prev, waterFiber: { ...cur, ...next, fiberChecksDone: nextCount } };
    });

    pendingWritesRef.current += 1;
    try {
      const res = await api.put<{ xpAwarded: number }>('/api/activity/fiber', payloadSnapshot);
      if (res.xpAwarded > 0) {
        burstConfetti();
        onToast(`Tummy comfort fiber logged! +${res.xpAwarded} XP`);
      }
    } catch {
      onToast('Could not update fiber check.');
    } finally {
      pendingWritesRef.current = Math.max(0, pendingWritesRef.current - 1);
      scheduleServerSync();
    }
  };

  const actMed = async (medId: number, action: 'complete' | 'snooze') => {
    if (action === 'complete') {
      setView((prev) => ({
        ...prev,
        pendingMeds: prev.pendingMeds.map((m) =>
          m.id === medId ? { ...m, completedToday: true } : m
        ),
      }));
      burstConfetti();
    }

    pendingWritesRef.current += 1;
    try {
      const res = await api.post<{ message: string; xpAwarded: number }>(
        `/api/companion/medications/${medId}/action`,
        { action }
      );
      onToast(res.message);
    } catch {
      if (action === 'complete') {
        setView((prev) => ({
          ...prev,
          pendingMeds: prev.pendingMeds.map((m) =>
            m.id === medId ? { ...m, completedToday: false } : m
          ),
        }));
      }
      onToast('Could not update reminder.');
    } finally {
      pendingWritesRef.current = Math.max(0, pendingWritesRef.current - 1);
      scheduleServerSync();
    }
  };

  const activeMeds = view.pendingMeds.filter((m) => !m.completedToday);

  return (
    <div className="space-y-4 pb-6">
      {/* Mascot + Level & Streak Card */}
      <div className={`${data.periodModeActive ? 'duo-card-cozy' : 'duo-card'} p-4`}>
        <div className="flex items-center gap-3">
          <Mascot mood={data.mascotMood} size={84} />
          <div className="flex-1 min-w-0">
            <div className="flex flex-wrap items-center gap-1.5 mb-1">
              <span className="px-2.5 py-0.5 rounded-full bg-amberwarm-100 text-amberwarm-600 font-extrabold text-xs">
                🔥 {g.currentStreak}-day streak
              </span>
              {g.periodShieldActiveToday && (
                <span className="px-2.5 py-0.5 rounded-full bg-blush-100 text-blush-600 font-extrabold text-xs inline-flex items-center gap-1">
                  <Shield className="w-3 h-3" /> Period Shield ON
                </span>
              )}
            </div>
            <p className="font-bold text-ink text-sm leading-snug">{data.mascotMessage}</p>
            <div className="mt-2.5">
              <div className="flex justify-between text-[11px] font-extrabold text-muted mb-1">
                <span>Level {g.level} Garden</span>
                <span>{g.xpIntoLevel} / {g.xpForNextLevel} XP</span>
              </div>
              <ProgressBar
                value={g.xpIntoLevel}
                max={g.xpForNextLevel}
                colorClass={data.periodModeActive ? 'bg-blush-500' : 'bg-sage-500'}
                heightClass="h-2.5"
              />
            </div>
          </div>
        </div>
      </div>

      {/* Boyfriend's Comfort Note Banner */}
      {view.activeComfortNote && (
        <div className="rounded-3xl border-2 border-terracotta-100 bg-terracotta-50 px-4 py-3.5 shadow-sm flex items-start gap-2.5">
          {view.partnerDisplayName ? (
            <Avatar name={view.partnerDisplayName} url={view.partnerAvatarUrl} size={34} tone="terra" />
          ) : null}
          <div className="min-w-0">
            <div className="flex items-center gap-1.5 text-[11px] font-extrabold uppercase tracking-wider text-terracotta-600 mb-0.5">
              <Heart className="w-3.5 h-3.5 fill-terracotta-500 text-terracotta-500" />
              <span>{view.activeComfortNote.senderLabel || 'Comfort Note'}</span>
            </div>
            <p className="text-sm font-bold text-ink leading-relaxed">
              “{view.activeComfortNote.message}”
            </p>
          </div>
        </div>
      )}

      {/* Gentle Evening Recap (only her warm summary — never partner text) */}
      {data.latestDigest && (
        <div className="rounded-3xl border-2 border-sage-200 bg-sage-50 px-4 py-3.5 shadow-sm">
          <div className="flex items-center justify-between mb-1">
            <span className="text-[11px] font-extrabold uppercase tracking-wider text-sage-700">
              ✨ Evening Recap ({data.latestDigest.digestDate})
            </span>
            <span className="text-[10px] font-extrabold px-2 py-0.5 rounded-full bg-white text-sage-700">
              {data.latestDigest.generatedBy === 'gemini' ? 'Gemini ✨' : 'Bloom Summary'}
            </span>
          </div>
          <p className="text-sm font-bold text-ink leading-relaxed">{data.latestDigest.summaryForHer}</p>
        </div>
      )}

      {/* Pending Medicine / Topical Care Cards */}
      {activeMeds.length > 0 && (
        <div className="space-y-2.5">
          {activeMeds.map((med) => (
            <div
              key={med.id}
              className={`rounded-3xl border-2 p-4 ${
                med.needsGentleAttention
                  ? 'bg-amberwarm-50 border-amberwarm-400'
                  : 'bg-white border-[#EBE2D5]'
              }`}
            >
              <div className="flex items-start justify-between gap-2">
                <div className="flex gap-2.5">
                  <span className="w-10 h-10 rounded-2xl bg-amberwarm-100 text-amberwarm-600 flex items-center justify-center shrink-0">
                    <Pill className="w-5 h-5" />
                  </span>
                  <div>
                    <div className="text-[11px] font-extrabold uppercase text-amberwarm-600">
                      {med.itemType === 'topical' ? 'Care Application' : 'Medicine / Supplement'} · {med.scheduledTime}
                    </div>
                    <div className="font-display font-bold text-ink">{med.name}</div>
                    <div className="text-xs font-semibold text-muted">{med.instructions}</div>
                  </div>
                </div>
              </div>
              <div className="flex gap-2 mt-3">
                <button
                  onClick={() => actMed(med.id, 'complete')}
                  className="btn-duo-sage flex-1 text-sm py-2"
                >
                  <Check className="w-4 h-4" />
                  {med.itemType === 'topical' ? 'Applied! ✨' : 'Taken! ✨'}
                </button>
                <button
                  onClick={() => actMed(med.id, 'snooze')}
                  className="btn-duo-soft text-xs py-2 px-3"
                >
                  <Clock className="w-3.5 h-3.5" />
                  30m later
                </button>
              </div>
            </div>
          ))}
        </div>
      )}

      {/* Quick Water & Fissure-Friendly Fiber Card */}
      <div className="duo-card p-4 space-y-3">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="font-display font-bold text-ink text-lg">Water & Tummy Comfort</h2>
            <p className="text-xs font-semibold text-muted">
              Steady sips & soft fiber keep energy & fissure comfort happy
            </p>
          </div>
          <div className="text-right">
            <div className="font-display font-bold text-sage-700 text-lg">
              {(wf.totalWaterMl / 1000).toFixed(2)} L
            </div>
            <div className="text-[11px] font-bold text-muted">of {(wf.targetMl / 1000).toFixed(1)} L</div>
          </div>
        </div>

        <ProgressBar
          value={wf.totalWaterMl}
          max={wf.targetMl}
          colorClass="bg-[#56B4E9]"
          trackClass="bg-[#E6F4FB]"
          heightClass="h-4"
        />

        <div className="grid grid-cols-2 gap-2.5">
          <button onClick={() => addWater(250)} className="btn-duo-soft text-sm py-2.5">
            <Droplets className="w-4 h-4 text-[#3A9AD9]" />
            +250 ml Glass
          </button>
          <button onClick={() => addWater(500)} className="btn-duo-sage text-sm py-2.5">
            <Droplets className="w-4 h-4" />
            +500 ml Bottle
          </button>
        </div>

        <div className="pt-1">
          <div className="text-xs font-extrabold text-muted mb-2">
            Gentle fiber check today ({wf.fiberChecksDone}/5)
          </div>
          <div className="flex flex-wrap gap-1.5">
            {(
              [
                ['hadPapaya', 'Papaya'],
                ['hadGuava', 'Guava'],
                ['hadSalad', 'Salad'],
                ['hadFlaxseed', 'Flaxseed'],
                ['hadSeeds', 'Seeds'],
              ] as const
            ).map(([key, label]) => {
              const active = wf[key];
              return (
                <button
                  key={key}
                  onClick={() => toggleFiber(key)}
                  className={`px-3 py-1.5 rounded-full text-xs font-extrabold border-2 transition-all active:scale-95 ${
                    active
                      ? 'bg-sage-500 border-sage-600 text-white'
                      : 'bg-cream border-[#E4DACB] text-muted hover:border-sage-400'
                  }`}
                >
                  {active ? '✓ ' : '+ '}
                  {label}
                </button>
              );
            })}
          </div>
        </div>
      </div>

      {/* Mini Nourishment Snapshot */}
      <div className="duo-card p-4">
        <div className="flex items-center justify-between mb-3">
          <h2 className="font-display font-bold text-ink text-base">Today's Nourishment</h2>
          <button onClick={onGoMeals} className="text-xs font-extrabold text-sage-600 hover:underline">
            + Upload meal photo
          </button>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <div>
            <div className="flex justify-between text-xs font-bold mb-1">
              <span className="text-muted">Protein</span>
              <span className="text-ink">{n.proteinG} / {n.proteinTargetG}g</span>
            </div>
            <ProgressBar value={n.proteinG} max={n.proteinTargetG} colorClass="bg-terracotta-500" heightClass="h-3" />
          </div>
          <div>
            <div className="flex justify-between text-xs font-bold mb-1">
              <span className="text-muted">Fiber</span>
              <span className="text-ink">{n.fiberG} / {n.fiberTargetG}g</span>
            </div>
            <ProgressBar value={n.fiberG} max={n.fiberTargetG} colorClass="bg-sage-500" heightClass="h-3" />
          </div>
        </div>
      </div>

      {/* Duolingo-Style Winding Daily Routine Path */}
      <div className="duo-card p-4">
        <div className="flex items-center justify-between mb-4">
          <div>
            <h2 className="font-display font-bold text-ink text-lg">Your Daily Path</h2>
            <p className="text-xs font-semibold text-muted">
              {doneCount} of {view.routineSlots.length} gentle moments checked · Tap any circle!
            </p>
          </div>
          <span className="px-3 py-1 rounded-full bg-sage-100 text-sage-700 font-extrabold text-xs">
            Maintain {view.profile.maintenanceMinKg}–{view.profile.maintenanceMaxKg} kg
          </span>
        </div>

        <div className="relative space-y-3">
          {view.routineSlots.map((slot, idx) => {
            // Subtle zig-zag offset like Duolingo path
            const offsets = ['ml-0 mr-4', 'ml-4 mr-0', 'ml-2 mr-2', 'ml-6 mr-0', 'ml-0 mr-6', 'ml-4 mr-0', 'ml-1 mr-3', 'ml-0 mr-0'];
            const offsetCls = offsets[idx % offsets.length];
            return (
              <div
                key={slot.id}
                className={`flex items-center gap-3 p-3 rounded-3xl border-2 transition-all ${offsetCls} ${
                  slot.completed
                    ? 'bg-sage-50 border-sage-200'
                    : 'bg-cream border-[#EDE4D8]'
                }`}
              >
                <button
                  onClick={() => toggleSlot(slot.id)}
                  className={`w-14 h-14 rounded-full flex items-center justify-center shrink-0 transition-all active:translate-y-1 active:shadow-none ${
                    slot.completed
                      ? 'bg-sage-500 text-white shadow-duo-sage'
                      : 'bg-white text-terracotta-500 border-2 border-[#E4DACB]'
                  }`}
                  style={!slot.completed ? { boxShadow: '0 4px 0 0 #E4DACB' } : undefined}
                >
                  {slot.completed ? <Check className="w-7 h-7 stroke-[3]" /> : <SlotIcon name={slot.iconName} />}
                </button>
                <div className="flex-1 min-w-0">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-[11px] font-extrabold text-terracotta-600">{slot.displayTime}</span>
                    <span className="text-[11px] font-extrabold text-amberwarm-600">+{slot.xpReward} XP</span>
                  </div>
                  <div className={`font-display font-bold text-sm leading-tight ${slot.completed ? 'text-sage-700' : 'text-ink'}`}>
                    {slot.title}
                  </div>
                  <p className="text-xs font-semibold text-muted mt-0.5 leading-snug">{slot.description}</p>
                  {slot.tipText && !slot.completed && (
                    <p className="text-[11px] font-bold text-sage-700 mt-1 bg-sage-100/70 inline-block px-2 py-0.5 rounded-lg">
                      💡 {slot.tipText}
                    </p>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      </div>

      {/* Unlocked Badges Strip */}
      <div className="duo-card p-4">
        <h3 className="font-display font-bold text-ink text-base mb-2.5">Garden Badges</h3>
        <div className="flex gap-2 overflow-x-auto pb-1">
          {g.badges.map((b) => (
            <div
              key={b.key}
              className={`min-w-[112px] p-2.5 rounded-2xl border-2 text-center shrink-0 ${
                b.unlocked ? 'bg-amberwarm-50 border-amberwarm-400' : 'bg-oat/50 border-[#E4DACB] opacity-55'
              }`}
            >
              <div className="text-2xl">{b.emoji}</div>
              <div className="font-display font-bold text-xs text-ink mt-1">{b.title}</div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
