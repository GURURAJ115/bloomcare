import { useState } from 'react';
import { ShieldCheck, Sparkles } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { Mascot } from '../components/Mascot';

export function AuthPage() {
  const { login } = useAuth();
  const [email, setEmail] = useState('her@bloomcare.local');
  const [password, setPassword] = useState('Bloom@2026');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setBusy(true);
    try {
      await login(email, password);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to sign in');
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
          <Mascot mood="happy" size={108} />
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
            <div className="text-xs font-semibold text-muted mt-0.5">Partner meds & cycle</div>
          </button>
        </div>

        <form onSubmit={handleSubmit} className="duo-card p-5 space-y-4">
          <div className="text-xs font-extrabold uppercase tracking-wider text-muted">
            Or sign in with email
          </div>

          {error && (
            <div className="bg-blush-100 text-blush-600 text-sm font-bold px-3 py-2 rounded-2xl">
              {error}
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
              className="w-full rounded-2xl border-2 border-[#E4DACB] bg-cream px-4 py-2.5 font-semibold focus:outline-none focus:border-sage-500"
              required
            />
          </div>

          <button type="submit" disabled={busy} className="btn-duo-sage w-full py-3 text-base">
            {busy ? 'Opening BloomCare...' : 'Sign In'}
          </button>
        </form>
      </div>
    </div>
  );
}
