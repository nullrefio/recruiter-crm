/**
 * The Recruiter CRM mark: an R whose leg is a tick (the recruiter, and consent given). The colours
 * come from the theme tokens, so the same mark works in the light and dark themes. The standalone
 * files (public/logo.svg, logo-dark.svg, logo-mark.svg, favicon.svg) use the same geometry.
 */
export function LogoMark({ size = 28, className }: { size?: number; className?: string }) {
  return (
    <svg
      className={className ? `logo-mark ${className}` : 'logo-mark'}
      width={size}
      height={size}
      viewBox="0 0 64 64"
      aria-hidden="true"
      focusable="false"
    >
      <rect width="64" height="64" rx="14" fill="var(--color-accent)" />
      <g
        fill="none"
        stroke="var(--color-accent-contrast)"
        strokeWidth="6"
        strokeLinecap="round"
        strokeLinejoin="round"
      >
        <path d="M19 48V16h13a9.5 9.5 0 0 1 0 19H19" />
        <path d="M33 36l6.5 9.5L52 29" />
      </g>
    </svg>
  )
}

/** Mark plus the name as real text, so it is selectable and read aloud as "Recruiter CRM". */
export function Logo() {
  return (
    <span className="logo">
      <LogoMark />
      <span className="logo-text">Recruiter CRM</span>
    </span>
  )
}
