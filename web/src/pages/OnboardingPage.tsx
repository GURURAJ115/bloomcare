import { useState } from 'react';
import { ArrowRight, HeartHandshake, KeyRound, Sparkles } from 'lucide-react';
import { api } from '../lib/api';
import { useAuth } from '../context/AuthContext';
import { Mascot } from '../components/Mascot';
import type { AuthResponse } from '../types';

export function OnboardingPage({
  onDone,
  onToast,
}: {
  onDone: () => void;
  onToast: (msg: string) => void;
}) {
  const { user, applyAuth } = useAuth();
  const [step, setStep] = useState<1 | 2 | 3>(1);
  const [setupRole, setSetupRole] = useState<'self' | 'partner_create'>('self');
  const [inviteCode, setInviteCode] = useState('');
  const [herName, setHerName] = useState(user?.displayName || '');
  const [herEmail, setHerEmail] = useState('');
  const [age, setAge] = useState(24);
  const [heightCm, setHeightCm] = useState(162);
  const [minKg, setMinKg] = useState(50);
  const [maxKg, setMaxKg] = useState(52);
  const [waterMl, setWaterMl] = useState(2500);
  const [steps, setSteps] = useState(4500);
  const [proteinG, setProteinG] = useState(55);
  const [fiberG, setFiberG] = useState(25);
  const [livingContext, setLivingContext] = useState('PG Accommodation + Office');
  const [goalSummary, setGoalSummary] = useState('Maintain healthy weight, steady energy, calm cortisol & lean strength');
  const [foodStaples, setFoodStaples] = useState('Eggs, sambar, chapati, idli/dosa, seeds, papaya, guava');
  const [dislikes, setDislikes] = useState('');
  const [healthFactors, setHealthFactors] = useState('Lean PCOS');
  const [busy, setBusy] = useState(false);

  const joinWithCode = async () => {
    if (!inviteCode.trim()) return;
    setBusy(true);
    try {
      const res = await api.post<AuthResponse>('/api/profile/join-code', {
        inviteCode: inviteCode.trim().toUpperCase(),
      });
      applyAuth(res);
      onToast(
        res.user.role === 'User'
          ? 'Welcome! Your companion profile is claimed & ready! 🌱'
          : `Linked as partner caring for ${res.user.linkedPartnerName || 'her'}! 💛`
      );
      onDone();
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Invite code not found');
    } finally {
      setBusy(false);
    }
  };

  const finish = async () => {
    setBusy(true);
    try {
      const res = await api.post<AuthResponse>('/api/profile/onboarding', {
        setupRole,
        herName,
        herEmail: herEmail.trim() || null,
        age,
        heightCm,
        maintenanceMinKg: minKg,
        maintenanceMaxKg: maxKg,
        waterTargetMl: waterMl,
        stepTarget: steps,
        proteinTargetG: proteinG,
        fiberTargetG: fiberG,
        livingContext,
        goalSummary,
        foodStaples,
        dislikesOrAllergies: dislikes,
        healthFactors,
      });
      applyAuth(res);
      if (setupRole === 'partner_create') {
        const emailHint =
          res.user.linkedPartnerEmail && !res.user.linkedPartnerEmail.startsWith('pending-')
            ? `Tell her to sign in with ${res.user.linkedPartnerEmail}!`
            : `Share Invite Code ${res.user.partnerInviteCode} with her (she enters it on her first screen)!`;
        onToast(`Her account is ready! ${emailHint}`);
      } else {
        onToast('Your personalized BloomCare space is ready! 🌱');
      }
      onDone();
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Could not complete setup');
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="min-h-screen bg-cream flex items-center justify-center p-4">
      <div className="w-full max-w-lg space-y-4">
        <div className="text-center flex flex-col items-center">
          <Mascot mood="happy" size={86} />
          <h1 className="font-display text-2xl font-bold text-ink mt-1">
            Welcome, {user?.displayName || 'friend'}!
          </h1>
          <p className="text-xs font-semibold text-muted">
            Step {step} of 3 · Personalize your gentle companion
          </p>
        </div>

        <div className="duo-card p-5 space-y-4">
          {step === 1 && (
            <>
              {/* SINGLE UNIVERSAL INVITE CODE BOX */}
              <div className="bg-sage-50 border-2 border-sage-200 rounded-2xl p-4 space-y-2.5">
                <div className="flex items-center gap-2 font-display font-bold text-sage-700 text-base">
                  <KeyRound className="w-5 h-5" />
                  Have an Invite Code?
                </div>
                <p className="text-xs font-semibold text-muted">
                  Works for <strong>both</strong>! Enter a code from your partner or companion — BloomCare automatically opens the right app (Companion App or Care Console).
                </p>
                <div className="flex gap-2">
                  <input
                    value={inviteCode}
                    onChange={(e) => setInviteCode(e.target.value.toUpperCase())}
                    placeholder="e.g. A7K2MP"
                    maxLength={8}
                    className="flex-1 rounded-2xl border-2 border-[#E4DACB] bg-white px-3 py-2 text-center font-display text-lg tracking-widest uppercase"
                  />
                  <button
                    disabled={busy || !inviteCode.trim()}
                    onClick={joinWithCode}
                    className="btn-duo-sage px-4 py-2 text-sm shrink-0"
                  >
                    {busy ? 'Joining...' : 'Join'}
                  </button>
                </div>
              </div>

              <div className="flex items-center gap-2">
                <div className="h-px flex-1 bg-[#EDE4D8]" />
                <span className="text-[10px] font-extrabold uppercase text-muted">or start fresh</span>
                <div className="h-px flex-1 bg-[#EDE4D8]" />
              </div>

              <div className="space-y-2.5">
                <button
                  type="button"
                  onClick={() => setSetupRole('self')}
                  className={`w-full p-4 rounded-2xl border-2 text-left flex items-center gap-3 transition-all ${
                    setupRole === 'self' ? 'bg-sage-50 border-sage-500' : 'bg-cream border-[#E4DACB]'
                  }`}
                >
                  <Sparkles className="w-5 h-5 text-sage-600 shrink-0" />
                  <div>
                    <div className="font-display font-bold text-ink text-sm">For myself (Companion App)</div>
                    <div className="text-xs font-semibold text-muted">Set up your routine, streaks & shareable invite code</div>
                  </div>
                </button>

                <button
                  type="button"
                  onClick={() => setSetupRole('partner_create')}
                  className={`w-full p-4 rounded-2xl border-2 text-left flex items-center gap-3 transition-all ${
                    setupRole === 'partner_create' ? 'bg-terracotta-50 border-terracotta-500' : 'bg-cream border-[#E4DACB]'
                  }`}
                >
                  <HeartHandshake className="w-5 h-5 text-terracotta-600 shrink-0" />
                  <div>
                    <div className="font-display font-bold text-ink text-sm">I’m her partner — set up her profile</div>
                    <div className="text-xs font-semibold text-muted">Enter her details now & give her the Invite Code (or her Gmail)</div>
                  </div>
                </button>
              </div>

              <button onClick={() => setStep(2)} className="btn-duo-sage w-full py-3">
                Next <ArrowRight className="w-4 h-4" />
              </button>
            </>
          )}

          {step === 2 && (
            <>
              <div className="font-display font-bold text-ink text-lg">Her gentle body & daily targets</div>
              <div className="grid grid-cols-2 gap-2.5 text-xs">
                <div className="col-span-2">
                  <label className="font-bold text-muted block mb-1">Her Display Name</label>
                  <input value={herName} onChange={(e) => setHerName(e.target.value)} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                {setupRole === 'partner_create' && (
                  <div className="col-span-2 bg-terracotta-50 border border-terracotta-100 rounded-2xl p-3 space-y-1.5">
                    <label className="font-extrabold text-terracotta-600 block">
                      Her Gmail / Sign-In Email (optional)
                    </label>
                    <input
                      type="email"
                      value={herEmail}
                      onChange={(e) => setHerEmail(e.target.value)}
                      placeholder="hername@gmail.com"
                      className="w-full rounded-xl border-2 border-[#E4DACB] bg-white px-3 py-2 font-semibold"
                    />
                    <p className="text-[11px] font-semibold text-muted">
                      Enter her Gmail so she logs straight in, <strong>or leave blank</strong> — we’ll give you a 6-character Invite Code she can enter on her very first screen!
                    </p>
                  </div>
                )}
                <div>
                  <label className="font-bold text-muted block mb-1">Age</label>
                  <input type="number" value={age} onChange={(e) => setAge(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Height (cm)</label>
                  <input type="number" value={heightCm} onChange={(e) => setHeightCm(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Maintain Min (kg)</label>
                  <input type="number" value={minKg} onChange={(e) => setMinKg(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Maintain Max (kg)</label>
                  <input type="number" value={maxKg} onChange={(e) => setMaxKg(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Water Goal (ml)</label>
                  <input type="number" value={waterMl} onChange={(e) => setWaterMl(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Daily Steps Baseline</label>
                  <input type="number" value={steps} onChange={(e) => setSteps(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Protein Target (g)</label>
                  <input type="number" value={proteinG} onChange={(e) => setProteinG(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Fiber Target (g)</label>
                  <input type="number" value={fiberG} onChange={(e) => setFiberG(Number(e.target.value))} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
              </div>
              <div className="flex gap-2">
                <button onClick={() => setStep(1)} className="btn-duo-soft flex-1 py-2.5 text-sm">Back</button>
                <button onClick={() => setStep(3)} className="btn-duo-sage flex-1 py-2.5 text-sm">
                  Next <ArrowRight className="w-4 h-4" />
                </button>
              </div>
            </>
          )}

          {step === 3 && (
            <>
              <div className="font-display font-bold text-ink text-lg">Food staples & health context</div>
              <div className="space-y-2.5 text-xs">
                <div>
                  <label className="font-bold text-muted block mb-1">Living / Work Setup</label>
                  <input value={livingContext} onChange={(e) => setLivingContext(e.target.value)} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Main Goal (Zero Diet-Shaming)</label>
                  <input value={goalSummary} onChange={(e) => setGoalSummary(e.target.value)} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Available Food Staples</label>
                  <textarea rows={2} value={foodStaples} onChange={(e) => setFoodStaples(e.target.value)} className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Dislikes / Allergies (optional)</label>
                  <input value={dislikes} onChange={(e) => setDislikes(e.target.value)} placeholder="e.g., lactose, fish, peanuts" className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
                <div>
                  <label className="font-bold text-muted block mb-1">Health Factors (helps AI tailor suggestions)</label>
                  <input value={healthFactors} onChange={(e) => setHealthFactors(e.target.value)} placeholder="e.g., Lean PCOS, anal fissure, low iron" className="w-full rounded-xl border-2 border-[#E4DACB] bg-cream px-3 py-2 font-semibold" />
                </div>
              </div>
              <div className="flex gap-2">
                <button onClick={() => setStep(2)} className="btn-duo-soft flex-1 py-2.5 text-sm">Back</button>
                <button disabled={busy} onClick={finish} className="btn-duo-sage flex-1 py-2.5 text-sm">
                  {busy ? 'Saving...' : 'Finish Setup ✨'}
                </button>
              </div>
            </>
          )}
        </div>
      </div>
    </div>
  );
}
