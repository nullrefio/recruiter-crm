import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { useMessagingStatus } from '../lib/queries'
import { roleLabels } from '../lib/labels'
import { useTheme } from '../lib/theme'
import { visibleRoutes } from '../routes'
import { Footer } from './Footer'
import { Logo } from './Logo'

/** Says, on every signed-in page, whether anything can actually be sent. From the API, never assumed. */
export function MessagingBanner() {
  const status = useMessagingStatus()
  if (status.isLoading) return null
  if (status.isError || !status.data) {
    return (
      <div className="banner" role="status">
        Messaging status is unavailable right now.
      </div>
    )
  }
  const { smsEnabled, emailEnabled, smsProvider, emailProvider } = status.data
  const live = smsEnabled || emailEnabled
  return (
    <div className={live ? 'banner banner-live' : 'banner'} role="status">
      {live
        ? `Real sending is switched on: text ${smsEnabled ? `via ${smsProvider}` : 'off'}, email ${emailEnabled ? `via ${emailProvider}` : 'off'}.`
        : 'Log-only mode: nothing is actually sent. Messages are written to the outbox so you can see what would have gone out.'}
    </div>
  )
}

/** Sun while dark (click for light), moon while light (click for dark), as on the therapy site. */
function ThemeIcon({ dark }: { dark: boolean }) {
  return (
    <svg
      width={18}
      height={18}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.8}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {dark ? (
        <>
          <circle cx="12" cy="12" r="4" />
          <path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41" />
        </>
      ) : (
        <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79Z" />
      )}
    </svg>
  )
}

export function Shell() {
  const { status, user, signOut } = useAuth()
  const { theme, toggleTheme } = useTheme()
  const navigate = useNavigate()
  const signedIn = status === 'ready' && user !== null

  return (
    <div className="app">
      <a className="skip-link" href="#main">
        Skip to content
      </a>
      <header className="header">
        <NavLink to={signedIn ? '/today' : '/'} className="brand">
          <Logo />
        </NavLink>
        <nav aria-label="Main">
          <ul className="nav">
            {signedIn &&
              visibleRoutes(user).map((r) => (
                <li key={r.path}>
                  <NavLink to={r.path}>{r.label}</NavLink>
                </li>
              ))}
            <li>
              <NavLink to="/how-it-works">How it works</NavLink>
            </li>
          </ul>
        </nav>
        <div className="header-tools">
          <button
            type="button"
            className="theme-toggle"
            onClick={toggleTheme}
            aria-pressed={theme === 'dark'}
            aria-label={theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
            title={theme === 'dark' ? 'Light mode' : 'Dark mode'}
          >
            <ThemeIcon dark={theme === 'dark'} />
          </button>
          {signedIn ? (
            <>
              <span className="whoami">
                {user.firstName} {user.lastName}
                <small>{roleLabels[user.role]}</small>
              </span>
              <button
                type="button"
                className="btn"
                onClick={() => {
                  signOut()
                  navigate('/login')
                }}
              >
                Sign out
              </button>
            </>
          ) : (
            <NavLink to="/login" className="btn btn-primary">
              Sign in
            </NavLink>
          )}
        </div>
      </header>
      {signedIn && <MessagingBanner />}
      <main id="main" className="main" tabIndex={-1}>
        <Outlet />
      </main>
      <Footer />
    </div>
  )
}
