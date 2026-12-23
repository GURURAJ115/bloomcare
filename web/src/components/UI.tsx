import confetti from 'canvas-confetti';

export function burstConfetti() {
  confetti({
    particleCount: 55,
    spread: 68,
    origin: { y: 0.7 },
    colors: ['#5D9B7C', '#F9C45E', '#DF755A', '#F29DAA', '#A6E0BD'],
  });
}

export function ProgressBar({
  value,
  max,
  colorClass = 'bg-sage-500',
  trackClass = 'bg-oat',
  heightClass = 'h-3.5',
}: {
  value: number;
  max: number;
  colorClass?: string;
  trackClass?: string;
  heightClass?: string;
}) {
  const pct = max > 0 ? Math.min(100, Math.round((value / max) * 100)) : 0;
  return (
    <div className={`w-full rounded-full overflow-hidden ${trackClass} ${heightClass}`}>
      <div
        className={`h-full rounded-full transition-all duration-500 ${colorClass}`}
        style={{ width: `${pct}%` }}
      />
    </div>
  );
}

export function ToastBanner({ message, onClose }: { message: string | null; onClose: () => void }) {
  if (!message) return null;
  return (
    <div className="fixed inset-x-3 bottom-24 z-50 flex justify-center pointer-events-none">
      <div
        onClick={onClose}
        className="pointer-events-auto animate-pop-in bg-ink text-white px-5 py-3 rounded-2xl shadow-xl font-bold text-sm flex items-center gap-2 max-w-sm cursor-pointer"
      >
        <span>✨</span>
        <span>{message}</span>
      </div>
    </div>
  );
}
