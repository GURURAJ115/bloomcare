import {
  CalendarHeart,
  Camera,
  Dumbbell,
  FileText,
  HeartHandshake,
  Home,
  LogOut,
  Moon,
  Pill,
  ShieldCheck,
  SmilePlus,
  Sparkles,
  Sun,
  Upload,
  Utensils,
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { useTheme } from '../context/ThemeContext';
import { Avatar } from './Avatar';

export type UserTab = 'today' | 'meals' | 'move' | 'checkin';
export type AdminTab = 'pulse' | 'cycle' | 'proxy' | 'meds' | 'rx' | 'notes';

export function UserShell({
  activeTab,
  onTabChange,
  streak,
  level,
  periodMode,
  onOpenProfile,
  children,
}: {
  activeTab: UserTab;
  onTabChange: (t: UserTab) => void;
  streak: number;
  level: number;
  periodMode: boolean;
  onOpenProfile: () => void;
  children: React.ReactNode;
}) {
  const { user, logout } = useAuth();
  const { isDark, toggleTheme } = useTheme();

  const navItems: { id: UserTab; label: string; icon: React.ReactNode }[] = [
    { id: 'today', label: 'Today', icon: <Home className="w-5 h-5" /> },
    { id: 'meals', label: 'Meals', icon: <Utensils className="w-5 h-5" /> },
    { id: 'move', label: 'Move', icon: <Dumbbell className="w-5 h-5" /> },
    { id: 'checkin', label: 'Check-In', icon: <SmilePlus className="w-5 h-5" /> },
  ];

  return (
    <div className={`min-h-screen pb-24 transition-colors duration-300 ${periodMode ? 'bg-blush-50' : 'bg-cream'}`}>
      <header className="sticky top-0 z-30 backdrop-blur-md bg-white/85 border-b-2 border-[#EDE4D8]">
        <div className="max-w-xl mx-auto px-3 h-14 flex items-center justify-between gap-2">
          <button
            onClick={onOpenProfile}
            className="flex items-center gap-2 min-w-0 hover:bg-oat/60 px-1.5 py-1 rounded-2xl transition-colors"
            title="Profile & Partner Code"
          >
            <Avatar name={user?.displayName} url={user?.avatarUrl} size={34} tone={periodMode ? 'blush' : 'sage'} />
            <div className="text-left min-w-0">
              <div className="font-display font-bold text-sm text-ink truncate leading-tight">
                {user?.displayName || 'BloomCare'}
              </div>
              <div className="text-[10px] font-bold text-muted truncate leading-tight">
                {user?.linkedPartnerName ? `w/ ${user.linkedPartnerName}` : 'BloomCare'}
              </div>
            </div>
          </button>

          <div className="flex items-center gap-1.5 shrink-0">
            <div className="flex items-center gap-1 px-2 py-1 rounded-full bg-amberwarm-100 text-amberwarm-600 font-extrabold text-xs">
              <span>🔥</span>
              <span>{streak}</span>
            </div>
            <div className="flex items-center gap-1 px-2 py-1 rounded-full bg-sage-100 text-sage-700 font-extrabold text-xs">
              <Sparkles className="w-3 h-3" />
              <span>L{level}</span>
            </div>
            <button
              onClick={toggleTheme}
              title={isDark ? 'Switch to light mode' : 'Switch to dark mode'}
              className="p-1.5 rounded-xl text-sage-600 dark:text-sage-400 hover:bg-oat transition-colors"
            >
              {isDark ? <Sun className="w-4 h-4" /> : <Moon className="w-4 h-4" />}
            </button>
            <button onClick={logout} title="Sign out" className="p-1.5 rounded-xl text-muted hover:bg-oat transition-colors">
              <LogOut className="w-4 h-4" />
            </button>
          </div>
        </div>
      </header>

      <main className="max-w-xl mx-auto px-4 pt-4">{children}</main>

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
  onOpenProfile,
  children,
}: {
  activeTab: AdminTab;
  onTabChange: (t: AdminTab) => void;
  alertCount: number;
  onOpenProfile: () => void;
  children: React.ReactNode;
}) {
  const { user, logout } = useAuth();
  const { isDark, toggleTheme } = useTheme();

  const navItems: { id: AdminTab; label: string; icon: React.ReactNode; badge?: number }[] = [
    { id: 'pulse', label: 'Pulse', icon: <HeartHandshake className="w-4 h-4" />, badge: alertCount },
    { id: 'cycle', label: 'Cycle Intel', icon: <CalendarHeart className="w-4 h-4" /> },
    { id: 'proxy', label: 'Log for Her', icon: <Upload className="w-4 h-4" /> },
    { id: 'meds', label: 'Meds & Care', icon: <Pill className="w-4 h-4" /> },
    { id: 'rx', label: 'Prescriptions', icon: <FileText className="w-4 h-4" /> },
    { id: 'notes', label: 'Notes & AI', icon: <Camera className="w-4 h-4" /> },
  ];

  return (
    <div className="min-h-screen bg-[#F8F5F0] pb-20 md:pb-8">
      <header className="sticky top-0 z-30 bg-white/90 backdrop-blur-md border-b-2 border-[#E6DDD0]">
        <div className="max-w-5xl mx-auto px-4 h-16 flex items-center justify-between gap-2">
          <div className="flex items-center gap-2.5 min-w-0">
            <span className="w-9 h-9 rounded-2xl bg-terracotta-500 text-white flex items-center justify-center shadow-duo-terra shrink-0">
              <ShieldCheck className="w-5 h-5" />
            </span>
            <div className="min-w-0">
              <div className="font-display font-bold text-ink leading-tight truncate">
                {user?.displayName || 'Care Admin'}
              </div>
              <div className="text-[11px] font-bold text-muted truncate">
                {user?.linkedPartnerName ? `Caring for ${user.linkedPartnerName}` : 'Private partner view'}
              </div>
            </div>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <button
              onClick={toggleTheme}
              title={isDark ? 'Switch to light mode' : 'Switch to dark mode'}
              className="p-2 rounded-xl text-sage-600 dark:text-sage-400 hover:bg-oat transition-colors"
            >
              {isDark ? <Sun className="w-4 h-4" /> : <Moon className="w-4 h-4" />}
            </button>
            <button onClick={onOpenProfile} className="flex items-center gap-1.5 hover:bg-oat p-1 pr-2 rounded-full transition-colors" title="Profile & Invite Code">
              <Avatar name={user?.displayName} url={user?.avatarUrl} size={32} tone="terra" />
            </button>
            <button onClick={logout} className="btn-duo-soft text-xs py-2 px-3 whitespace-nowrap shrink-0">
              <LogOut className="w-4 h-4" />
              <span className="hidden sm:inline">Sign Out</span>
            </button>
          </div>
        </div>

        <div className="hidden md:block max-w-5xl mx-auto px-4 pb-2.5">
          <div className="flex gap-2 flex-wrap">
            {navItems.map((item) => {
              const active = activeTab === item.id;
              return (
                <button
                  key={item.id}
                  onClick={() => onTabChange(item.id)}
                  className={`flex items-center gap-2 px-3.5 py-2 rounded-2xl font-bold text-sm transition-all ${
                    active ? 'bg-terracotta-500 text-white shadow-duo-terra' : 'bg-oat text-muted hover:text-ink'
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

      <nav className="md:hidden fixed bottom-0 left-0 right-0 z-40 bg-white border-t-2 border-[#E6DDD0]">
        <div className="grid grid-cols-6 gap-0.5 px-1 py-2">
          {navItems.map((item) => {
            const active = activeTab === item.id;
            return (
              <button
                key={item.id}
                onClick={() => onTabChange(item.id)}
                className={`relative flex flex-col items-center py-1 rounded-xl font-bold text-[9px] ${
                  active ? 'bg-terracotta-100 text-terracotta-600' : 'text-muted'
                }`}
              >
                {item.icon}
                <span className="mt-0.5 truncate max-w-full">{item.label.split(' ')[0]}</span>
                {item.badge && item.badge > 0 ? (
                  <span className="absolute top-0 right-1 w-3.5 h-3.5 rounded-full bg-terracotta-500 text-white text-[8px] flex items-center justify-center">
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
