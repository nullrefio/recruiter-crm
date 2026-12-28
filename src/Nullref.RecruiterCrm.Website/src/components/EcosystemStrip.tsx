import { Link } from 'react-router-dom'
import { ecosystemFunnel } from '../pages/howItWorksContent'

/**
 * A short strip that places Recruiter CRM in the funnel next to its companion sites. The wording
 * lives in `howItWorksContent.ts`, shared with the "How it works" page.
 */
export function EcosystemStrip() {
  return (
    <section className="ecosystem-strip" aria-labelledby="ecosystem-strip-title">
      <h2 id="ecosystem-strip-title">Where Recruiter CRM fits</h2>
      <ol className="funnel">
        {ecosystemFunnel.map((stage) => (
          <li key={stage.name} className={stage.current ? 'funnel-current' : undefined}>
            <strong>{stage.name}</strong>
            <span>{stage.summary}</span>
          </li>
        ))}
      </ol>
      <p>
        <Link to="/how-it-works">See how it works and how it connects to HireHub</Link>
      </p>
    </section>
  )
}
