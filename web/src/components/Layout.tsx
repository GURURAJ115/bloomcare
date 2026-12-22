import {
  CalendarHeart,
  Camera,
  Dumbbell,
  HeartHandshake,
  Home,
  LogOut,
  Pill,
  ShieldCheck,
  SmilePlus,
  Sparkles,
  Upload,
  Utensils,
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';

export type UserTab = 'today' | 'meals' | 'move' | 'checkin';
export type AdminTab = 'pulse' | 'cycle' | 'proxy' | 'meds' | 'notes';

export function UserShell({
  activeTab,
  onTabChange,
  streak,
  level,
  periodMode,
  children,
}: {
  activeTab: UserTab;
  onTabChange: (t: UserTab) => void;
  streak: number;
  level: number;
  periodMode: boolean;
  children: React.ReactNode;
}) {
  const { logout } = useAuth();

  const navItems: { id: UserTab; label: string; icon: React.ReactNode }[] = [
    { id: 'today', label: 'Today', icon: <Home className="w-5 h-5" /> },
    { id: 'meals', label: 'Meals', icon: <Utensils className="w-5 h-5" /> },
    { id: 'move', label: 'Move', icon: <Dumbbell className="w-5 h-5" /> },
    { id: 'checkin', label: 'Check-In', icon: <SmilePlus className="w-5 h-5" /> },
  ];

  return (
    <div className={`min-h-screen pb-24 transition-colors duration-300 ${periodMode ? 'bg-blush-50' : 'bg-cream'}`}>
      {/* Compact Sticky Top Bar */}
      <header className="sticky top-0 z-30 backdrop-blur-md bg-white/80 border-b-2 border-[#EDE4D8]">
        <div className="max-w-xl mx-auto px-4 h-14 flex items-center justify-between">
          <div className="flex items-center gap-2">
            <span className="w-9 h-9 rounded-2xl bg-sage-500 text-white flex items-center justify-center font-display text-lg shadow-duo-sage">
              🌱
            </span>
            <span className="font-display font-bold text-lg text-ink">BloomCare</span>
          </div>

          <div className="flex items-center gap-2">
            <div className="flex items-center gap-1 px-2.5 py-1 rounded-full bg-amberwarm-100 text-amberwarm-600 font-extrabold text-sm">
              <span>🔥</span>
              <span>{streak}</span>
            </div>
            <div className="flex items-center gap-1 px-2.5 py-1 rounded-full bg-sage-100 text-sage-700 font-extrabold text-sm">
              <Sparkles className="w-3.5 h-3.5" />
              <span>L{level}</span>
            </div>
            <button
              onClick={logout}
              title="Sign out"
              className="p-2 rounded-xl text-muted hover:bg-oat transition-colors"
            >
              <LogOut className="w-4 h-4" />
            </button>
          </div>
        </div>
      </header>

      <main className="max-w-xl mx-auto px-4 pt-4">{children}</main>

      {/* Mobile-first Bottom Navigation */}
      <nav className="fixed bottom-0 left-0 right-0 z-40 bg-white/95 backdrop-blur-md border-t-2 border-[#EDE4D8]">
        <div className="max-w-xl mx-auto px-2 py-2 grid grid-cols-4 gap-1">
          {navItems.map((item) => {
            const active = activeTab === item.id;
            return (
              <button
                key={item.id}
                onClick={() => onTabChange(item.id)}
                className={`flex flex-col items-center justify-center py-1.5 rounded-2xl font-bold text-xs transition-all ${
                  active
                    ? periodMode
                      ? 'bg-blush-100 text-blush-600 scale-[1.03]'
                      : 'bg-sage-100 text-sage-700 scale-[1.03]'
                    : 'text-muted hover:bg-oat/60'
                }`}
              >
                {item.icon}
                <span className="mt-0.5">{item.label}</span>
              </button>
            );
          })}
        </div>
      </nav>
    </div>
  );
}

export function AdminShell({
  activeTab,
  onTabChange,
  alertCount,
  children,
}: {
  activeTab: AdminTab;
  onTabChange: (t: AdminTab) => void;
  alertCount: number;
  children: React.ReactNode;
}) {
  const { logout } = useAuth();

  const navItems: { id: AdminTab; label: string; icon: React.ReactNode; badge?: number }[] = [
    { id: 'pulse', label: 'Pulse', icon: <HeartHandshake className="w-4 h-4" />, badge: alertCount },
    { id: 'cycle', label: 'Cycle Intel', icon: <CalendarHeart className="w-4 h-4" /> },
    { id: 'proxy', label: 'Log for Her', icon: <Upload className="w-4 h-4" /> },
    { id: 'meds', label: 'Meds & Care', icon: <Pill className="w-4 h-4" /> },
    { id: 'notes', label: 'Notes & AI', icon: <Camera className="w-4 h-4" /> },
  ];

  return (
    <div className="min-h-screen bg-[#F8F5F0] pb-20 md:pb-8">
      <header className="sticky top-0 z-30 bg-white/90 backdrop-blur-md border-b-2 border-[#E6DDD0]">
        <div className="max-w-5xl mx-auto px-4 h-16 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <span className="w-9 h-9 rounded-2xl bg-terracotta-500 text-white flex items-center justify-center shadow-duo-terra shrink-0">
              <ShieldCheck className="w-5 h-5" />
            </span>
            <div>
              <div className="font-display font-bold text-ink leading-tight">Care Admin Console</div>
              <div className="text-[11px] font-bold text-muted">Private partner view · Boyfriend-only cycle intel</div>
            </div>
          </div>

          <button onClick={logout} className="btn-duo-soft text-xs py-2 px-3 whitespace-nowrap shrink-0">
            <LogOut className="w-4 h-4" />
            Sign Out
          </button>
        </div>

        {/* Desktop & Tablet Horizontal Tabs */}
        <div className="hidden md:block max-w-5xl mx-auto px-4 pb-2.5">
          <div className="flex gap-2">
            {navItems.map((item) => {
              const active = activeTab === item.id;
              return (
                <button
                  key={item.id}
                  onClick={() => onTabChange(item.id)}
                  className={`flex items-center gap-2 px-4 py-2 rounded-2xl font-bold text-sm transition-all ${
                    active
                      ? 'bg-terracotta-500 text-white shadow-duo-terra'
                      : 'bg-oat text-muted hover:text-ink'
                  }`}
                >
                  {item.icon}
                  <span>{item.label}</span>
                  {item.badge && item.badge > 0 ? (
                    <span className="ml-1 px-1.5 py-0.5 text-[10px] rounded-full bg-amberwarm-400 text-ink font-extrabold">
                      {item.badge}
                    </span>
                  ) : null}
                </button>
              );
            })}
          </div>
        </div>
      </header>

      <main className="max-w-5xl mx-auto px-4 pt-5">{children}</main>

      {/* Mobile Bottom Nav */}
      <nav className="md:hidden fixed bottom-0 left-0 right-0 z-40 bg-white border-t-2 border-[#E6DDD0]">
        <div className="grid grid-cols-5 gap-1 px-1 py-2">
          {navItems.map((item) => {
            const active = activeTab === item.id;
            return (
              <button
                key={item.id}
                onClick={() => onTabChange(item.id)}
                className={`relative flex flex-col items-center py-1 rounded-xl font-bold text-[10px] ${
                  active ? 'bg-terracotta-100 text-terracotta-600' : 'text-muted'
                }`}
              >
                {item.icon}
                <span className="mt-0.5 truncate max-w-full">{item.label.split(' ')[0]}</span>
                {item.badge && item.badge > 0 ? (
                  <span className="absolute top-0 right-2 w-4 h-4 rounded-full bg-terracotta-500 text-white text-[9px] flex items-center justify-center">
                    {item.badge}
                  </span>
                ) : null}
              </button>
            );
          })}
        </div>
      </nav>
    </div>
  );
}
