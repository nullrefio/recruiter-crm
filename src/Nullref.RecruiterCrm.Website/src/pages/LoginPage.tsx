import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { Field } from '../components/Field'
import { InlineError } from '../components/States'
import { PageHeader } from '../components/PageHeader'

// Dev-server only: pre-fills the seeded Admin login so local sign-in is one click. `import.meta.env.DEV`
// is false in production builds, so the credentials are stripped from the bundle. Vitest runs with
// DEV true, hence the MODE check, which keeps the form empty in tests.
const prefill =
  import.meta.env.DEV && import.meta.env.MODE !== 'test'
    ? { email: 'morgan.hale@example.com', password: 'Demo-password-1' }
    : { email: '', password: '' }

export default function LoginPage() {
  const { status, signIn } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [email, setEmail] = useState(prefill.email)
  const [password, setPassword] = useState(prefill.password)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const from = (location.state as { from?: string } | null)?.from ?? '/today'

  if (status === 'ready') return <Navigate to={from} replace />

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await signIn(email.trim(), password)
      navigate(from, { replace: true })
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="login-card stack">
      <PageHeader
        title="Sign in"
        subtitle="Recruiter CRM is a proof of concept. Nothing is sent by default."
      />
      <form className="panel stack" onSubmit={submit} noValidate>
        <Field label="Email">
          {(p) => (
            <input
              {...p}
              type="email"
              autoComplete="username"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
          )}
        </Field>
        <Field label="Password">
          {(p) => (
            <input
              {...p}
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          )}
        </Field>
        <InlineError error={error} />
        <button type="submit" className="btn btn-primary" disabled={busy || !email || !password}>
          {busy ? 'Signing in...' : 'Sign in'}
        </button>
      </form>
      <p>
        New here? Read <Link to="/how-it-works">how Recruiter CRM works</Link> and how it connects
        to HireHub. No sign-in needed.
      </p>
    </div>
  )
}
