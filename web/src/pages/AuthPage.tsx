import { useEffect, useRef, useState } from 'react';
import { ShieldCheck, Sparkles } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { api } from '../lib/api';
import { Mascot } from '../components/Mascot';
import type { AuthConfigDto } from '../types';

declare global {
  interface Window {
    google?: {
      accounts: {
        id: {
          initialize: (opts: { client_id: string; callback: (res: { credential: string }) => void }) => void;
          renderButton: (el: HTMLElement, opts: Record<string, unknown>) => void;
        };
      };
    };
  }
}

export function AuthPage() {
  const { login, register, loginWithGoogle } = useAuth();
  const [mode, setMode] = useState<'signin' | 'signup'>('signin');
  const [displayName, setDisplayName] = useState('');
  const [email, setEmail] = useState('her@bloomcare.local');
  const [password, setPassword] = useState('Bloom@2026');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [authCfg, setAuthCfg] = useState<AuthConfigDto | null>(null);
  const googleBtnRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    api.get<AuthConfigDto>('/api/auth/config').then(setAuthCfg).catch(() => null);
  }, []);

  useEffect(() => {
    if (!authCfg?.googleEnabled || !authCfg.googleClientId || !googleBtnRef.current) return;

    const initGsi = () => {
      if (!window.google || !googleBtnRef.current) return;
      window.google.accounts.id.initialize({
        client_id: authCfg.googleClientId!,
        callback: async (response) => {
          setError('');
          setBusy(true);
          try {
            await loginWithGoogle(response.credential);
          } catch (err) {
            setError(err instanceof Error ? err.message : 'Google sign-in failed');
          } finally {
            setBusy(false);
          }
        },
      });
      googleBtnRef.current.innerHTML = '';
      window.google.accounts.id.renderButton(googleBtnRef.current, {
        theme: 'outline',
        size: 'large',
        shape: 'pill',
        text: 'continue_with',
        width: 320,
      });
    };

    if (window.google) {
      initGsi();
      return;
    }

    const script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.defer = true;
    script.onload = initGsi;
    document.body.appendChild(script);
  }, [authCfg, loginWithGoogle]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setBusy(true);
    try {
      if (mode === 'signin') await login(email, password);
      else await register(displayName, email, password);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to authenticate');
    } finally {
      setBusy(false);
    }
  };

  const quickLogin = async (demoEmail: string, demoPassword: string) => {
    setEmail(demoEmail);
    setPassword(demoPassword);
    setError('');
    setBusy(true);
    try {
      await login(demoEmail, demoPassword);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to sign in');
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="min-h-screen bg-cream flex items-center justify-center p-4">
      <div className="w-full max-w-md space-y-5">
        <div className="text-center flex flex-col items-center">
          <Mascot mood="happy" size={102} />
          <h1 className="font-display text-3xl font-bold text-ink mt-1">BloomCare</h1>
          <p className="text-muted font-semibold text-sm mt-1">
            Warm, zero-guilt daily companion for Lean PCOS
          </p>
        </div>

        {/* One-Tap Local Demo Cards */}
        <div className="grid grid-cols-2 gap-3">
          <button
            type="button"
            disabled={busy}
            onClick={() => quickLogin('her@bloomcare.local', 'Bloom@2026')}
            className="duo-card p-4 text-left hover:bg-sage-50 transition-colors cursor-pointer active:translate-y-0.5"
          >
            <span className="w-9 h-9 rounded-2xl bg-sage-100 text-sage-700 flex items-center justify-center mb-2">
              <Sparkles className="w-5 h-5" />
            </span>
            <div className="font-display font-bold text-ink text-base">Her App</div>
            <div className="text-xs font-semibold text-muted mt-0.5">Cozy streaks & routine</div>
          </button>

          <button
            type="button"
            disabled={busy}
            onClick={() => quickLogin('partner@bloomcare.local', 'Care@2026')}
            className="duo-card p-4 text-left hover:bg-terracotta-50 transition-colors cursor-pointer active:translate-y-0.5"
          >
            <span className="w-9 h-9 rounded-2xl bg-terracotta-100 text-terracotta-600 flex items-center justify-center mb-2">
              <ShieldCheck className="w-5 h-5" />
            </span>
            <div className="font-display font-bold text-ink text-base">Care Console</div>
            <div className="text-xs font-semibold text-muted mt-0.5">Partner meds, AI & PDF</div>
          </button>
        </div>

        <form onSubmit={handleSubmit} className="duo-card p-5 space-y-4">
          {/* Seamless Google Sign-In / Sign-Up */}
          <div className="space-y-2">
            {authCfg?.googleEnabled ? (
              <div ref={googleBtnRef} className="flex justify-center min-h-[42px]" />
            ) : (
              <div className="rounded-2xl border-2 border-[#E4DACB] bg-oat/50 px-3.5 py-2.5 text-center text-xs font-bold text-muted">
                Google Sign-In ready — add <code className="text-ink">Google:ClientId</code> in server config to enable one-tap Google login (name + email only).
              </div>
            )}
          </div>

          {/* Mode Toggle */}
          <div className="grid grid-cols-2 gap-1.5 bg-oat p-1 rounded-2xl">
            <button
              type="button"
              onClick={() => { setMode('signin'); setError(''); }}
              className={`py-1.5 rounded-xl font-bold text-xs transition-all ${mode === 'signin' ? 'bg-white text-ink shadow-sm' : 'text-muted'}`}
            >
              Sign In
            </button>
            <button
              type="button"
              onClick={() => { setMode('signup'); setEmail(''); setPassword(''); setError(''); }}
              className={`py-1.5 rounded-xl font-bold text-xs transition-all ${mode === 'signup' ? 'bg-white text-ink shadow-sm' : 'text-muted'}`}
            >
              Create Account
            </button>
          </div>

          {error && (
            <div className="bg-blush-100 text-blush-600 text-sm font-bold px-3 py-2 rounded-2xl">
              {error}
            </div>
          )}

          {mode === 'signup' && (
            <div>
              <label className="block text-xs font-bold text-muted mb-1">Your Name</label>
              <input
                type="text"
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                placeholder="First name or nickname"
                required
                className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-4 py-2.5 font-semibold focus:outline-none focus:border-sage-500"
              />
            </div>
          )}

          <div>
            <label className="block text-xs font-bold text-muted mb-1">Email</label>
            <input
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-4 py-2.5 font-semibold focus:outline-none focus:border-sage-500"
              required
            />
          </div>

          <div>
            <label className="block text-xs font-bold text-muted mb-1">Password</label>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              minLength={6}
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-4 py-2.5 font-semibold focus:outline-none focus:border-sage-500"
              required
            />
          </div>

          <button type="submit" disabled={busy} className="btn-duo-sage w-full py-3 text-base">
            {busy ? 'Opening BloomCare...' : mode === 'signin' ? 'Sign In' : 'Create My BloomCare Profile'}
          </button>
        </form>
      </div>
    </div>
  );
}
