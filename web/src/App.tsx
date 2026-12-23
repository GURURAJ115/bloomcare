import { useCallback, useEffect, useRef, useState } from 'react';
import { AuthProvider, useAuth } from './context/AuthContext';
import { api } from './lib/api';
import { AdminShell, type AdminTab, UserShell, type UserTab } from './components/Layout';
import { FloatingChat } from './components/FloatingChat';
import { ToastBanner } from './components/UI';
import { AuthPage } from './pages/AuthPage';
import { OnboardingPage } from './pages/OnboardingPage';
import { ProfileModal } from './pages/ProfileModal';
import { HomePage } from './pages/user/HomePage';
import { MealsPage } from './pages/user/MealsPage';
import { MovePage } from './pages/user/MovePage';
import { CheckInPage } from './pages/user/CheckInPage';
import { CarePulsePage } from './pages/admin/CarePulsePage';
import { CycleIntelPage } from './pages/admin/CycleIntelPage';
import { ProxyLogPage } from './pages/admin/ProxyLogPage';
import { MedsPage } from './pages/admin/MedsPage';
import { PrescriptionsPage } from './pages/admin/PrescriptionsPage';
import { NotesSettingsPage } from './pages/admin/NotesSettingsPage';
import type { CarePulseDashboardDto, TodayDashboardDto } from './types';

function UserApp({
  onToast,
  onOpenProfile,
}: {
  onToast: (msg: string) => void;
  onOpenProfile: () => void;
}) {
  const [tab, setTab] = useState<UserTab>('today');
  const [data, setData] = useState<TodayDashboardDto | null>(null);
  const loadSeqRef = useRef(0);

  const load = useCallback(async () => {
    const seq = ++loadSeqRef.current;
    const res = await api.get<TodayDashboardDto>('/api/companion/today');
    // Drop any out-of-order stale response from an earlier request
    if (seq === loadSeqRef.current) setData(res);
  }, []);

  useEffect(() => {
    load();
    // Auto-sync when she returns to the tab/app (instant fresh Comfort Notes, meds & proxy meals)
    const onFocusOrVisible = () => {
      if (document.visibilityState === 'visible') load();
    };
    window.addEventListener('focus', onFocusOrVisible);
    document.addEventListener('visibilitychange', onFocusOrVisible);
    // Gentle 30s background poll ONLY while the tab is visible (pauses when phone is locked)
    const poll = window.setInterval(() => {
      if (document.visibilityState === 'visible') load();
    }, 30_000);
    return () => {
      window.removeEventListener('focus', onFocusOrVisible);
      document.removeEventListener('visibilitychange', onFocusOrVisible);
      window.clearInterval(poll);
    };
  }, [load]);

  if (!data) {
    return (
      <div className="min-h-screen bg-cream flex items-center justify-center font-display font-bold text-sage-700">
        Opening your cozy space...
      </div>
    );
  }

  return (
    <UserShell
      activeTab={tab}
      onTabChange={setTab}
      streak={data.gamification.currentStreak}
      level={data.gamification.level}
      periodMode={data.periodModeActive}
      onOpenProfile={onOpenProfile}
    >
      {tab === 'today' && (
        <HomePage data={data} onRefresh={load} onToast={onToast} onGoMeals={() => setTab('meals')} />
      )}
      {tab === 'meals' && <MealsPage data={data} onRefresh={load} onToast={onToast} />}
      {tab === 'move' && <MovePage data={data} onRefresh={load} onToast={onToast} />}
      {tab === 'checkin' && <CheckInPage data={data} onRefresh={load} onToast={onToast} />}
    </UserShell>
  );
}

function AdminApp({
  onToast,
  onOpenProfile,
}: {
  onToast: (msg: string) => void;
  onOpenProfile: () => void;
}) {
  const [tab, setTab] = useState<AdminTab>('pulse');
  const [data, setData] = useState<CarePulseDashboardDto | null>(null);
  const loadSeqRef = useRef(0);

  const load = useCallback(async () => {
    const seq = ++loadSeqRef.current;
    const res = await api.get<CarePulseDashboardDto>('/api/admin/dashboard');
    if (seq === loadSeqRef.current) setData(res);
  }, []);

  useEffect(() => {
    load();
    // Auto-sync when she returns to the tab/app (instant fresh Comfort Notes, meds & proxy meals)
    const onFocusOrVisible = () => {
      if (document.visibilityState === 'visible') load();
    };
    window.addEventListener('focus', onFocusOrVisible);
    document.addEventListener('visibilitychange', onFocusOrVisible);
    // Gentle 30s background poll ONLY while the tab is visible (pauses when phone is locked)
    const poll = window.setInterval(() => {
      if (document.visibilityState === 'visible') load();
    }, 30_000);
    return () => {
      window.removeEventListener('focus', onFocusOrVisible);
      document.removeEventListener('visibilitychange', onFocusOrVisible);
      window.clearInterval(poll);
    };
  }, [load]);

  if (!data) {
    return (
      <div className="min-h-screen bg-[#F8F5F0] flex items-center justify-center font-display font-bold text-terracotta-600">
        Loading Care Admin Console...
      </div>
    );
  }

  return (
    <AdminShell
      activeTab={tab}
      onTabChange={setTab}
      alertCount={data.alerts.length + data.unreadPeriodSignals.length}
      onOpenProfile={onOpenProfile}
    >
      {tab === 'pulse' && (
        <CarePulsePage data={data} onRefresh={load} onToast={onToast} onGoCycle={() => setTab('cycle')} />
      )}
      {tab === 'cycle' && <CycleIntelPage onToast={onToast} />}
      {tab === 'proxy' && <ProxyLogPage onRefresh={load} onToast={onToast} />}
      {tab === 'meds' && <MedsPage onRefresh={load} onToast={onToast} />}
      {tab === 'rx' && <PrescriptionsPage onRefresh={load} onToast={onToast} />}
      {tab === 'notes' && <NotesSettingsPage onToast={onToast} />}
    </AdminShell>
  );
}

function AppRouter() {
  const { user, loading } = useAuth();
  const [toast, setToast] = useState<string | null>(null);
  const [profileOpen, setProfileOpen] = useState(false);
  const [editOnboarding, setEditOnboarding] = useState(false);

  const showToast = useCallback((msg: string) => {
    setToast(msg);
    setTimeout(() => setToast((cur) => (cur === msg ? null : cur)), 3200);
  }, []);

  if (loading) {
    return (
      <div className="min-h-screen bg-cream flex items-center justify-center font-display font-bold text-sage-700">
        🌱 Waking up BloomCare...
      </div>
    );
  }

  const showOnboarding = user && (editOnboarding || user.onboardingCompleted === false);

  return (
    <>
      {!user ? (
        <AuthPage />
      ) : showOnboarding ? (
        <OnboardingPage onDone={() => setEditOnboarding(false)} onToast={showToast} />
      ) : user.role === 'CareAdmin' ? (
        <AdminApp onToast={showToast} onOpenProfile={() => setProfileOpen(true)} />
      ) : (
        <UserApp onToast={showToast} onOpenProfile={() => setProfileOpen(true)} />
      )}

      <ProfileModal
        open={profileOpen}
        onClose={() => setProfileOpen(false)}
        onToast={showToast}
        onReopenOnboarding={() => setEditOnboarding(true)}
      />
      {user && !showOnboarding && <FloatingChat />}
      <ToastBanner message={toast} onClose={() => setToast(null)} />
    </>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <AppRouter />
    </AuthProvider>
  );
}
