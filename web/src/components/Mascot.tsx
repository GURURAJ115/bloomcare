interface MascotProps {
  mood?: 'happy' | 'water' | 'cozy' | 'celebrate' | 'remind' | string;
  size?: number;
}

/**
 * Cute expressive SVG sprout companion ("Bloom") that adapts to her day & Period Mode.
 */
export function Mascot({ mood = 'happy', size = 86 }: MascotProps) {
  const isCozy = mood === 'cozy';
  const isWater = mood === 'water';
  const isCelebrate = mood === 'celebrate';
  const isRemind = mood === 'remind';

  const bodyColor = isCozy ? '#FFE8EC' : '#F3FBF6';
  const ringColor = isCozy ? '#F29DAA' : '#5D9B7C';

  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 120 120"
      className="animate-floaty shrink-0 select-none"
      aria-label="Bloom companion mascot"
    >
      {/* Soft ground shadow */}
      <ellipse cx="60" cy="108" rx="28" ry="6" fill="#2F3A34" opacity="0.08" />

      {/* Sparkles when celebrating */}
      {isCelebrate && (
        <>
          <circle cx="18" cy="30" r="4" fill="#F9C45E" />
          <circle cx="102" cy="26" r="3.5" fill="#E57A8C" />
          <circle cx="96" cy="52" r="2.8" fill="#5D9B7C" />
          <path d="M22 50 L25 42 L28 50 L36 53 L28 56 L25 64 L22 56 L14 53 Z" fill="#F9C45E" />
        </>
      )}

      {/* Sprout leaf on top */}
      <path d="M60 32 C46 18, 42 8, 58 12 C74 8, 72 18, 60 32Z" fill={isCozy ? '#F29DAA' : '#7BC49B'} />
      <path d="M60 32 C69 20, 79 16, 78 26 C77 32, 68 32, 60 32Z" fill={isCozy ? '#FFD1D8' : '#A6E0BD'} />

      {/* Cozy body */}
      <circle cx="60" cy="68" r="34" fill={bodyColor} stroke={ringColor} strokeWidth="4.5" />

      {/* Rosy cheeks */}
      <ellipse cx="41" cy="72" rx="6.5" ry="4.5" fill="#F9B8C0" opacity="0.85" />
      <ellipse cx="79" cy="72" rx="6.5" ry="4.5" fill="#F9B8C0" opacity="0.85" />

      {/* Eyes */}
      {isCozy || isCelebrate ? (
        <>
          <path d="M44 63 Q49 57 54 63" stroke="#2F3A34" strokeWidth="3.8" fill="none" strokeLinecap="round" />
          <path d="M66 63 Q71 57 76 63" stroke="#2F3A34" strokeWidth="3.8" fill="none" strokeLinecap="round" />
        </>
      ) : (
        <>
          <circle cx="48" cy="62" r="4.5" fill="#2F3A34" />
          <circle cx="72" cy="62" r="4.5" fill="#2F3A34" />
          <circle cx="49.5" cy="60.5" r="1.6" fill="#FFFFFF" />
          <circle cx="73.5" cy="60.5" r="1.6" fill="#FFFFFF" />
        </>
      )}

      {/* Smile */}
      {isCelebrate ? (
        <path d="M51 73 Q60 84 69 73 Z" fill="#DF755A" stroke="#2F3A34" strokeWidth="2.5" strokeLinejoin="round" />
      ) : (
        <path d="M52 74 Q60 80 68 74" stroke="#2F3A34" strokeWidth="3.5" fill="none" strokeLinecap="round" />
      )}

      {/* Cozy mug in Period Mode */}
      {isCozy && (
        <g transform="translate(76, 72)">
          <rect x="0" y="6" width="20" height="18" rx="5" fill="#DF755A" stroke="#2F3A34" strokeWidth="2.5" />
          <path d="M20 10 C27 10, 27 19, 20 19" fill="none" stroke="#2F3A34" strokeWidth="2.5" />
          <path d="M6 2 Q4 -3 7 -6" stroke="#BA543C" strokeWidth="2" fill="none" strokeLinecap="round" />
          <path d="M13 2 Q11 -3 14 -6" stroke="#BA543C" strokeWidth="2" fill="none" strokeLinecap="round" />
        </g>
      )}

      {/* Water drop when reminding to hydrate */}
      {isWater && (
        <path
          d="M94 52 C94 52, 83 66, 83 73 A11 11 0 1 0 105 73 C105 66, 94 52, 94 52Z"
          fill="#6EC1E4"
          stroke="#2F3A34"
          strokeWidth="2.5"
        />
      )}

      {/* Tiny heart bubble for gentle reminder */}
      {isRemind && (
        <g transform="translate(82, 24)">
          <circle cx="14" cy="14" r="14" fill="#FFECC2" stroke="#F0A435" strokeWidth="2.5" />
          <text x="14" y="19" textAnchor="middle" fontSize="14">💛</text>
        </g>
      )}
    </svg>
  );
}
