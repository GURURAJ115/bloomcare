import { useEffect, useRef, useState } from 'react';
import { MailCheck, Moon, ShieldCheck, Sparkles, Sun } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { useTheme } from '../context/ThemeContext';
import { api } from '../lib/api';
import { Mascot } from '../components/Mascot';
import type { AuthConfigDto } from '../types';

declare global {
  interface Window {
    google?: {
      accounts: {
        id: {
          initialize: (opts: { client_id: string; ux_mode?: string; callback: (res: { credential: string }) => void }) => void;
          renderButton: (el: HTMLElement, opts: Record<string, unknown>) => void;
        };
      };
    };
  }
}

const IS_DEV = import.meta.env.DEV;
const DEFAULT_GOOGLE_CLIENT_ID =
  import.meta.env.VITE_GOOGLE_CLIENT_ID ||
  '376125123706-3hrudv088o56oldmigvpfdtvglm7d6fb.apps.googleusercontent.com';

export function AuthPage() {
  const { login, register, verifyEmail, resendCode, loginWithGoogle } = useAuth();
  const { isDark, toggleTheme } = useTheme();
  const [mode, setMode] = useState<'signin' | 'signup' | 'verify'>('signin');
  const [displayName, setDisplayName] = useState('');
  const [email, setEmail] = useState(IS_DEV ? 'her@bloomcare.local' : '');
  const [password, setPassword] = useState(IS_DEV ? 'Bloom@2026' : '');
  const [otpCode, setOtpCode] = useState('');
  const [infoMsg, setInfoMsg] = useState('');
  const [devCodeHint, setDevCodeHint] = useState<string | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [authCfg, setAuthCfg] = useState<AuthConfigDto | null>({
    googleEnabled: true,
    googleClientId: DEFAULT_GOOGLE_CLIENT_ID,
  });
  const googleBtnRef = useRef<HTMLDivElement | null>(null);
  const googleLoginCbRef = useRef(loginWithGoogle);
  googleLoginCbRef.current = loginWithGoogle;

  useEffect(() => {
    api.get<AuthConfigDto>('/api/auth/config').then(setAuthCfg).catch(() => null);
  }, []);

  useEffect(() => {
    if (mode === 'verify' || !authCfg?.googleEnabled || !authCfg.googleClientId || !googleBtnRef.current) return;

    const initGsi = () => {
      if (!window.google || !googleBtnRef.current) return;
      window.google.accounts.id.initialize({
        client_id: authCfg.googleClientId!,
        ux_mode: 'popup',
        callback: async (response) => {
          setError('');
          setBusy(true);
          try {
            await googleLoginCbRef.current(response.credential);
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

    const existing = document.querySelector('script[src="https://accounts.google.com/gsi/client"]');
    if (existing) {
      existing.addEventListener('load', initGsi, { once: true });
      return;
    }

    const script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.defer = true;
    script.onload = initGsi;
    document.body.appendChild(script);
  }, [authCfg, mode]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setInfoMsg('');
    setBusy(true);
    try {
      if (mode === 'signin') {
        await login(email, password);
      } else if (mode === 'signup') {
        const res = await register(displayName, email, password);
        setInfoMsg(res.message);
        setDevCodeHint(res.devCodePreview || null);
        setMode('verify');
      } else {
        await verifyEmail(email, otpCode);
      }
    } catch (err) {
      const msg = err instanceof Error ? err.message : 'Unable to authenticate';
      if (msg.toLowerCase().includes('verify your email')) {
        setInfoMsg('Please enter the 6-digit code sent to your email.');
        setMode('verify');
      } else {
        setError(msg);
      }
    } finally {
      setBusy(false);
    }
  };

  const handleResend = async () => {
    setError('');
    setBusy(true);
    try {
      const res = await resendCode(email);
      setInfoMsg(res.message);
      setDevCodeHint(res.devCodePreview || null);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not resend code');
    } finally {
      setBusy(false);
    }
  };

  const quickLogin = async (demoEmail: string, demoPassword: string) => {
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
    <div className="min-h-screen bg-cream flex items-center justify-center p-4 relative">
      <button
        type="button"
        onClick={toggleTheme}
        title={isDark ? 'Switch to light mode' : 'Switch to dark mode'}
        className="btn-duo-soft text-xs py-2 px-3 absolute top-4 right-4"
      >
        {isDark ? <Sun className="w-4 h-4 text-sage-400" /> : <Moon className="w-4 h-4 text-sage-600" />}
        {isDark ? 'Light' : 'Dark'}
      </button>
      <div className="w-full max-w-md space-y-5">
        <div className="text-center flex flex-col items-center">
          <Mascot mood="happy" size={102} />
          <h1 className="font-display text-3xl font-bold text-ink mt-1">BloomCare</h1>
          <p className="text-muted font-semibold text-sm mt-1">
            Warm, zero-guilt daily companion for Lean PCOS
          </p>
        </div>

        {/* Demo quick-login cards ONLY shown in local development — NEVER on production! */}
        {IS_DEV && (
          <div className="space-y-1.5">
            <div className="text-[10px] font-extrabold uppercase tracking-wider text-center text-muted">
              Local Dev Only — Hidden in Production
            </div>
            <div className="grid grid-cols-2 gap-3">
              <button
                type="button"
                disabled={busy}
                onClick={() => quickLogin('her@bloomcare.local', 'Bloom@2026')}
                className="duo-card p-3.5 text-left hover:bg-sage-50 transition-colors cursor-pointer active:translate-y-0.5"
              >
                <span className="w-8 h-8 rounded-xl bg-sage-100 text-sage-700 flex items-center justify-center mb-1.5">
                  <Sparkles className="w-4 h-4" />
                </span>
                <div className="font-display font-bold text-ink text-sm">Demo Her App</div>
              </button>
              <button
                type="button"
                disabled={busy}
                onClick={() => quickLogin('partner@bloomcare.local', 'Care@2026')}
                className="duo-card p-3.5 text-left hover:bg-terracotta-50 transition-colors cursor-pointer active:translate-y-0.5"
              >
                <span className="w-8 h-8 rounded-xl bg-terracotta-100 text-terracotta-600 flex items-center justify-center mb-1.5">
                  <ShieldCheck className="w-4 h-4" />
                </span>
                <div className="font-display font-bold text-ink text-sm">Demo Care Console</div>
              </button>
            </div>
          </div>
        )}

        <form onSubmit={handleSubmit} className="duo-card p-5 space-y-4">
          {mode !== 'verify' && (
            <div className="space-y-2">
              {authCfg?.googleEnabled && (
                <>
                  <div ref={googleBtnRef} className="flex justify-center min-h-[42px]" />
                  <p className="text-[11px] font-semibold text-center text-muted">
                    One button handles <strong>Sign Up & Sign In</strong> — verified automatically by Google (name, email & photo).
                  </p>
                </>
              )}
              <div className="flex items-center gap-2 pt-1">
                <div className="h-px flex-1 bg-[#EDE4D8]" />
                <span className="text-[10px] font-extrabold uppercase text-muted">or use email</span>
                <div className="h-px flex-1 bg-[#EDE4D8]" />
              </div>
            </div>
          )}

          {mode !== 'verify' ? (
            <div className="grid grid-cols-2 gap-1.5 bg-oat p-1 rounded-2xl">
              <button
                type="button"
                onClick={() => { setMode('signin'); setError(''); setInfoMsg(''); }}
                className={`py-1.5 rounded-xl font-bold text-xs transition-all ${mode === 'signin' ? 'bg-white text-ink shadow-sm' : 'text-muted'}`}
              >
                Sign In
              </button>
              <button
                type="button"
                onClick={() => { setMode('signup'); setError(''); setInfoMsg(''); setEmail(''); setPassword(''); }}
                className={`py-1.5 rounded-xl font-bold text-xs transition-all ${mode === 'signup' ? 'bg-white text-ink shadow-sm' : 'text-muted'}`}
              >
                Create Account
              </button>
            </div>
          ) : (
            <div className="flex items-center gap-2 text-sage-700 font-display font-bold text-lg">
              <MailCheck className="w-5 h-5" />
              Verify Your Email
            </div>
          )}

          {error && (
            <div className="bg-blush-100 text-blush-600 text-sm font-bold px-3 py-2 rounded-2xl">
              {error}
            </div>
          )}

          {infoMsg && (
            <div className="bg-sage-50 border border-sage-200 text-sage-700 text-xs font-bold px-3 py-2.5 rounded-2xl">
              {infoMsg}
              {devCodeHint && (
                <div className="mt-1 font-display text-base tracking-widest text-ink">
                  Dev code: {devCodeHint}
                </div>
              )}
            </div>
          )}

          {mode === 'verify' ? (
            <>
              <div>
                <label className="block text-xs font-bold text-muted mb-1">6-Digit Code for {email}</label>
                <input
                  type="text"
                  inputMode="numeric"
                  maxLength={6}
                  value={otpCode}
                  onChange={(e) => setOtpCode(e.target.value.replace(/\D/g, ''))}
                  placeholder="123456"
                  required
                  className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-4 py-3 text-center font-display text-2xl tracking-[0.4em] focus:outline-none focus:border-sage-500"
                />
              </div>
              <button type="submit" disabled={busy || otpCode.length < 6} className="btn-duo-sage w-full py-3">
                {busy ? 'Verifying...' : 'Verify & Continue'}
              </button>
              <div className="flex justify-between text-xs font-bold">
                <button type="button" onClick={handleResend} className="text-sage-700 hover:underline">
                  Resend code
                </button>
                <button type="button" onClick={() => setMode('signin')} className="text-muted hover:underline">
                  Back to Sign In
                </button>
              </div>
            </>
          ) : (
            <>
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
                  placeholder="you@example.com"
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
                  placeholder="At least 6 characters"
                  minLength={6}
                  className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-4 py-2.5 font-semibold focus:outline-none focus:border-sage-500"
                  required
                />
              </div>

              <button type="submit" disabled={busy} className="btn-duo-sage w-full py-3 text-base">
                {busy
                  ? 'Please wait...'
                  : mode === 'signin'
                  ? 'Sign In'
                  : 'Send Verification Code'}
              </button>

              <p className="text-[11px] font-semibold text-center text-muted leading-snug">
                Joining your partner? Sign in with Google or email first — you’ll enter her <strong>6-character Invite Code</strong> on the very next screen!
              </p>
            </>
          )}
        </form>
      </div>
    </div>
  );
}
