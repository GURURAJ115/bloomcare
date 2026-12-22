import { useCallback, useEffect, useState } from 'react';
import { AuthProvider, useAuth } from './context/AuthContext';
import { api } from './lib/api';
import { AdminShell, type AdminTab, UserShell, type UserTab } from './components/Layout';
import { ToastBanner } from './components/UI';
import { AuthPage } from './pages/AuthPage';
import { HomePage } from './pages/user/HomePage';
import { MealsPage } from './pages/user/MealsPage';
import { MovePage } from './pages/user/MovePage';
import { CheckInPage } from './pages/user/CheckInPage';
import { CarePulsePage } from './pages/admin/CarePulsePage';
import { CycleIntelPage } from './pages/admin/CycleIntelPage';
import { ProxyLogPage } from './pages/admin/ProxyLogPage';
import { MedsPage } from './pages/admin/MedsPage';
import { NotesSettingsPage } from './pages/admin/NotesSettingsPage';
import type { CarePulseDashboardDto, TodayDashboardDto } from './types';

function UserApp({ onToast }: { onToast: (msg: string) => void }) {
  const [tab, setTab] = useState<UserTab>('today');
  const [data, setData] = useState<TodayDashboardDto | null>(null);

  const load = useCallback(async () => {
    const res = await api.get<TodayDashboardDto>('/api/companion/today');
    setData(res);
  }, []);

  useEffect(() => {
    load();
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

function AdminApp({ onToast }: { onToast: (msg: string) => void }) {
  const [tab, setTab] = useState<AdminTab>('pulse');
  const [data, setData] = useState<CarePulseDashboardDto | null>(null);

  const load = useCallback(async () => {
    const res = await api.get<CarePulseDashboardDto>('/api/admin/dashboard');
    setData(res);
  }, []);

  useEffect(() => {
    load();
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
    >
      {tab === 'pulse' && (
        <CarePulsePage data={data} onRefresh={load} onToast={onToast} onGoCycle={() => setTab('cycle')} />
      )}
      {tab === 'cycle' && <CycleIntelPage onToast={onToast} />}
      {tab === 'proxy' && <ProxyLogPage onRefresh={load} onToast={onToast} />}
      {tab === 'meds' && <MedsPage onRefresh={load} onToast={onToast} />}
      {tab === 'notes' && <NotesSettingsPage onToast={onToast} />}
    </AdminShell>
  );
}

function AppRouter() {
  const { user, loading } = useAuth();
  const [toast, setToast] = useState<string | null>(null);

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

  return (
    <>
      {!user ? (
        <AuthPage />
      ) : user.role === 'CareAdmin' ? (
        <AdminApp onToast={showToast} />
      ) : (
        <UserApp onToast={showToast} />
      )}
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
