import { createContext, useContext, useEffect, useState } from 'react';
import { api, TOKEN_KEY } from '../lib/api';
import type { AuthResponse, RegisterResponseDto, UserSummary } from '../types';

interface AuthContextValue {
  user: UserSummary | null;
  loading: boolean;
  login: (email: string, password: string) => Promise<UserSummary>;
  register: (displayName: string, email: string, password: string) => Promise<RegisterResponseDto>;
  verifyEmail: (email: string, code: string) => Promise<UserSummary>;
  resendCode: (email: string) => Promise<RegisterResponseDto>;
  loginWithGoogle: (idToken: string) => Promise<UserSummary>;
  applyAuth: (res: AuthResponse) => UserSummary;
  refreshMe: () => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<UserSummary | null>(null);
  const [loading, setLoading] = useState(true);

  const refreshMe = async () => {
    const u = await api.get<UserSummary>('/api/auth/me');
    setUser(u);
  };

  useEffect(() => {
    const token = localStorage.getItem(TOKEN_KEY);
    if (!token) {
      setLoading(false);
      return;
    }
    refreshMe()
      .catch(() => {
        localStorage.removeItem(TOKEN_KEY);
        setUser(null);
      })
      .finally(() => setLoading(false));
  }, []);

  const applyAuth = (res: AuthResponse) => {
    localStorage.setItem(TOKEN_KEY, res.token);
    setUser(res.user);
    return res.user;
  };

  const login = async (email: string, password: string) =>
    applyAuth(await api.post<AuthResponse>('/api/auth/login', { email, password }));

  const register = async (displayName: string, email: string, password: string) =>
    api.post<RegisterResponseDto>('/api/auth/register', { displayName, email, password });

  const verifyEmail = async (email: string, code: string) =>
    applyAuth(await api.post<AuthResponse>('/api/auth/verify-email', { email, code }));

  const resendCode = async (email: string) =>
    api.post<RegisterResponseDto>('/api/auth/resend-code', { email });

  const loginWithGoogle = async (idToken: string) =>
    applyAuth(await api.post<AuthResponse>('/api/auth/google', { idToken }));

  const logout = () => {
    localStorage.removeItem(TOKEN_KEY);
    setUser(null);
  };

  return (
    <AuthContext.Provider
      value={{ user, loading, login, register, verifyEmail, resendCode, loginWithGoogle, applyAuth, refreshMe, logout }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
