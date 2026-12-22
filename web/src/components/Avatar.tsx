import { resolvePhotoUrl } from '../lib/api';

export function Avatar({
  name,
  url,
  size = 36,
  tone = 'sage',
}: {
  name?: string | null;
  url?: string | null;
  size?: number;
  tone?: 'sage' | 'terra' | 'blush';
}) {
  const resolved = resolvePhotoUrl(url);
  const initials = (name || 'B')
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((p) => p[0]?.toUpperCase() || '')
    .join('');

  const toneCls =
    tone === 'terra'
      ? 'bg-terracotta-100 text-terracotta-600 border-terracotta-200'
      : tone === 'blush'
      ? 'bg-blush-100 text-blush-600 border-blush-200'
      : 'bg-sage-100 text-sage-700 border-sage-200';

  if (resolved) {
    return (
      <img
        src={resolved}
        alt={name || 'Avatar'}
        referrerPolicy="no-referrer"
        style={{ width: size, height: size }}
        className="rounded-full object-cover border-2 border-white shadow-sm shrink-0"
      />
    );
  }

  return (
    <div
      style={{ width: size, height: size, fontSize: Math.max(11, Math.round(size * 0.38)) }}
      className={`rounded-full border-2 flex items-center justify-center font-display font-bold shrink-0 ${toneCls}`}
    >
      {initials || 'B'}
    </div>
  );
}
