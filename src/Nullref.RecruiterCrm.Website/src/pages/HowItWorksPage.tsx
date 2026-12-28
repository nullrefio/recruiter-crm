import { Link } from 'react-router-dom'
import { EcosystemStrip } from '../components/EcosystemStrip'
import { PageHeader } from '../components/PageHeader'
import { useAuth } from '../auth/auth'
import { companions, honesty, steps, values, whySeparate } from './howItWorksContent'

/** Public: reachable without signing in, linked from the nav, the footer and the login page. */
export default function HowItWorksPage() {
  const { status } = useAuth()
  return (
    <article className="prose">
      <PageHeader
        title="How Recruiter CRM works"
        subtitle="The step before the application: find clinicians, reach them with their consent, and hand the interested ones to HireHub."
      />

      <EcosystemStrip />

      <section aria-labelledby="funnel-h">
        <h2 id="funnel-h">Where it sits in the funnel</h2>
        <p>
          Recruiter CRM works <strong>before</strong> a person applies. It holds prospects: people
          you have found but who have not asked for anything yet. It handles sourcing, staying in
          touch, and logging every contact.
        </p>
        <p>
          HireHub, the applicant tracking system, works <strong>after</strong>. It holds candidates
          tied to jobs, and handles screening, the pipeline and hiring. A prospect who shows
          interest is handed to HireHub as a candidate.
        </p>
      </section>

      <section aria-labelledby="why-h">
        <h2 id="why-h">Why it is separate from HireHub</h2>
        <ul className="card-list">
          {whySeparate.map((r) => (
            <li key={r.title}>
              <h3>{r.title}</h3>
              <p>{r.body}</p>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="companions-h">
        <h2 id="companions-h">The companion sites</h2>
        <ul className="card-list">
          {companions.map((c) => (
            <li key={c.name}>
              <h3>
                {c.name} <small>{c.role}</small>
              </h3>
              <p>
                <span
                  className={`badge ${c.availability === 'Planned, optional' ? 'tone-muted' : 'tone-info'}`}
                >
                  {c.availability}
                </span>
              </p>
              <p>{c.detail}</p>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="steps-h">
        <h2 id="steps-h">Step by step</h2>
        <ol className="steps">
          {steps.map((s) => (
            <li key={s.title}>
              <h3>{s.title}</h3>
              <p>{s.body}</p>
            </li>
          ))}
        </ol>
      </section>

      <section aria-labelledby="value-h">
        <h2 id="value-h">What it adds</h2>
        <ul className="card-list">
          {values.map((v) => (
            <li key={v.title}>
              <h3>{v.title}</h3>
              <p>{v.body}</p>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="honest-h" className="notice notice-info">
        <h2 id="honest-h">What this is today</h2>
        <ul>
          {honesty.map((line) => (
            <li key={line}>{line}</li>
          ))}
        </ul>
      </section>

      {status === 'signed-out' && (
        <p>
          <Link className="btn btn-primary" to="/login">
            Sign in
          </Link>
        </p>
      )}
    </article>
  )
}
