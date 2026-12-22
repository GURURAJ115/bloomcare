import { useState } from 'react';
import { Camera, Copy, RefreshCw, X } from 'lucide-react';
import { api, compressImage } from '../lib/api';
import { useAuth } from '../context/AuthContext';
import { Avatar } from '../components/Avatar';
import type { AuthResponse } from '../types';

export function ProfileModal({
  open,
  onClose,
  onToast,
  onReopenOnboarding,
}: {
  open: boolean;
  onClose: () => void;
  onToast: (msg: string) => void;
  onReopenOnboarding: () => void;
}) {
  const { user, refreshMe, applyAuth } = useAuth();
  const [name, setName] = useState(user?.displayName || '');
  const [herEmail, setHerEmail] = useState(
    user?.linkedPartnerEmail && !user.linkedPartnerEmail.startsWith('pending-') ? user.linkedPartnerEmail : ''
  );
  const [linkCode, setLinkCode] = useState('');
  const [saving, setSaving] = useState(false);

  if (!open || !user) return null;

  const saveName = async () => {
    if (!name.trim()) return;
    setSaving(true);
    try {
      await api.put('/api/profile/name', { displayName: name.trim() });
      await refreshMe();
      onToast('Name updated! ✨');
    } finally {
      setSaving(false);
    }
  };

  const uploadAvatar = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setSaving(true);
    try {
      const compressed = await compressImage(file, 512, 0.82);
      const form = new FormData();
      form.append('file', compressed);
      await api.postForm('/api/profile/avatar', form);
      await refreshMe();
      onToast('Profile picture updated!');
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Upload failed');
    } finally {
      setSaving(false);
    }
  };

  const saveHerEmail = async () => {
    if (!herEmail.trim()) return;
    setSaving(true);
    try {
      const res = await api.put<{ message: string }>('/api/profile/companion-email', { email: herEmail.trim() });
      await refreshMe();
      onToast(res.message);
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Could not update email');
    } finally {
      setSaving(false);
    }
  };

  const copyCode = () => {
    if (!user.partnerInviteCode) return;
    navigator.clipboard.writeText(user.partnerInviteCode);
    onToast(`Invite code ${user.partnerInviteCode} copied!`);
  };

  const linkPartner = async () => {
    if (!linkCode.trim()) return;
    setSaving(true);
    try {
      const res = await api.post<AuthResponse>('/api/profile/onboarding', {
        setupRole: 'partner_link',
        partnerInviteCode: linkCode.trim().toUpperCase(),
        age: 24,
        heightCm: 162,
        maintenanceMinKg: 50,
        maintenanceMaxKg: 52,
        waterTargetMl: 2500,
        stepTarget: 4500,
        proteinTargetG: 55,
        fiberTargetG: 25,
        livingContext: '',
        goalSummary: '',
        foodStaples: '',
        dislikesOrAllergies: '',
        healthFactors: '',
      });
      applyAuth(res);
      setLinkCode('');
      onToast('Linked to partner workspace! 💛');
      onClose();
    } catch (err) {
      onToast(err instanceof Error ? err.message : 'Invite code not found');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="fixed inset-0 z-50 bg-ink/40 backdrop-blur-sm flex items-center justify-center p-4">
      <div className="duo-card w-full max-w-sm p-5 space-y-4 animate-pop-in">
        <div className="flex items-center justify-between">
          <h2 className="font-display font-bold text-lg text-ink">Profile & Partner Link</h2>
          <button onClick={onClose} className="p-1.5 rounded-xl text-muted hover:bg-oat">
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="flex items-center gap-3">
          <div className="relative">
            <Avatar name={user.displayName} url={user.avatarUrl} size={64} tone={user.role === 'CareAdmin' ? 'terra' : 'sage'} />
            <label className="absolute -bottom-1 -right-1 w-7 h-7 rounded-full bg-sage-500 text-white flex items-center justify-center cursor-pointer shadow">
              <Camera className="w-3.5 h-3.5" />
              <input type="file" accept="image/*" className="hidden" onChange={uploadAvatar} />
            </label>
          </div>
          <div className="min-w-0">
            <div className="font-display font-bold text-ink truncate">{user.displayName}</div>
            <div className="text-xs font-semibold text-muted truncate">{user.email}</div>
            <span className="inline-block mt-1 px-2 py-0.5 rounded-full bg-oat text-[10px] font-extrabold text-ink uppercase">
              {user.role === 'CareAdmin' ? 'Care Admin / Partner' : 'Companion User'}
            </span>
          </div>
        </div>

        <div>
          <label className="block text-xs font-bold text-muted mb-1">Display Name</label>
          <div className="flex gap-2">
            <input
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="flex-1 rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-semibold"
            />
            <button disabled={saving} onClick={saveName} className="btn-duo-sage text-xs px-3 py-2">
              Save
            </button>
          </div>
        </div>

        {user.linkedPartnerName && (
          <div className="bg-sage-50 rounded-2xl p-3 border border-sage-200 space-y-2">
            <div className="flex items-center gap-2.5">
              <Avatar name={user.linkedPartnerName} url={user.linkedPartnerAvatarUrl} size={34} tone="terra" />
              <div className="text-xs min-w-0">
                <div className="font-extrabold text-sage-700">
                  {user.role === 'CareAdmin' ? 'Caring for' : 'Linked Partner'}
                </div>
                <div className="font-bold text-ink truncate">{user.linkedPartnerName}</div>
                {user.linkedPartnerEmail && !user.linkedPartnerEmail.startsWith('pending-') && (
                  <div className="text-[11px] font-semibold text-muted truncate">{user.linkedPartnerEmail}</div>
                )}
              </div>
            </div>
            {user.role === 'CareAdmin' && (
              <div className="pt-1 border-t border-sage-200/70 space-y-1">
                <label className="block text-[10px] font-extrabold uppercase text-sage-700">
                  Her Companion Sign-In Email (Gmail)
                </label>
                <div className="flex gap-2">
                  <input
                    type="email"
                    value={herEmail}
                    onChange={(e) => setHerEmail(e.target.value)}
                    placeholder="hername@gmail.com"
                    className="flex-1 rounded-xl border-2 border-[#E4DACB] bg-white px-2.5 py-1.5 text-xs font-semibold"
                  />
                  <button disabled={saving || !herEmail.trim()} onClick={saveHerEmail} className="btn-duo-sage text-xs px-3 py-1.5">
                    Save
                  </button>
                </div>
              </div>
            )}
          </div>
        )}

        {user.partnerInviteCode && (
          <div className="bg-cream rounded-2xl p-3 border-2 border-[#EDE4D8] flex items-center justify-between gap-2">
            <div>
              <div className="text-[10px] font-extrabold uppercase text-muted">Couple Invite Code</div>
              <div className="font-display text-xl font-bold tracking-widest text-terracotta-600">
                {user.partnerInviteCode}
              </div>
            </div>
            <button onClick={copyCode} className="btn-duo-soft text-xs py-2 px-3">
              <Copy className="w-3.5 h-3.5" /> Copy
            </button>
          </div>
        )}

        <div className="space-y-1.5 pt-1 border-t border-[#EDE4D8]">
          <label className="block text-[10px] font-extrabold uppercase text-muted">
            Have a Partner Invite Code?
          </label>
          <div className="flex gap-2">
            <input
              value={linkCode}
              onChange={(e) => setLinkCode(e.target.value.toUpperCase())}
              placeholder="e.g. NSVXP7"
              maxLength={8}
              className="flex-1 rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-2 text-sm font-display tracking-widest uppercase"
            />
            <button disabled={saving || !linkCode.trim()} onClick={linkPartner} className="btn-duo-terra text-xs px-3 py-2">
              Link
            </button>
          </div>
        </div>

        <button
          onClick={() => {
            onClose();
            onReopenOnboarding();
          }}
          className="btn-duo-soft w-full text-xs py-2.5"
        >
          <RefreshCw className="w-3.5 h-3.5" />
          Edit Health Profile & Goals Wizard
        </button>
      </div>
    </div>
  );
}
