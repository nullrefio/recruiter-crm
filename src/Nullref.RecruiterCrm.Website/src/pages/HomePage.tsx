import { Link } from 'react-router-dom'
import { LogoMark } from '../components/Logo'
import {
  caseIntro,
  contrasts,
  controls,
  flow,
  gateExamples,
  hero,
  measures,
  nextStep,
  outcomes,
  pilotIntro,
  status,
} from './homeContent'

function statusTone(s: (typeof status)[number]['status']): string {
  if (s === 'Built') return 'tone-success'
  if (s === 'Built, not yet run live') return 'tone-info'
  return 'tone-warning'
}

/**
 * The public home page: the case for Recruiter CRM, written for executives and stakeholders. Signed-in
 * users never see it (`/` sends them to Today). The mechanics live on the How it works page.
 */
export default function HomePage() {
  return (
    <div className="home">
      <section className="home-hero" aria-labelledby="home-title">
        <LogoMark size={460} className="home-watermark" />
        <div className="home-hero-copy">
          <LogoMark size={56} className="home-hero-mark" />
          <h1 id="home-title">{hero.title}</h1>
          <p className="home-lead">{hero.lead}</p>
          <p className="home-actions">
            <Link className="btn btn-primary" to="/how-it-works">
              See how it works
            </Link>
            <Link className="btn" to="/login">
              Sign in
            </Link>
          </p>
          <p className="home-note">{hero.note}</p>
        </div>

        <figure className="gate" aria-labelledby="gate-title">
          <figcaption id="gate-title">The contact gate answers before every message</figcaption>
          <ul className="gate-list">
            {gateExamples.map((e) => (
              <li key={e.person} className={e.allowed ? 'gate-ok' : 'gate-no'}>
                <div className="gate-head">
                  <div>
                    <strong>{e.person}</strong>
                    <small>{e.channel}</small>
                  </div>
                  <span className={`badge ${e.allowed ? 'tone-success' : 'tone-warning'}`}>
                    {e.allowed ? 'Can contact' : 'Cannot contact'}
                  </span>
                </div>
                <p>{e.reason}</p>
              </li>
            ))}
          </ul>
          <p className="gate-note">
            An illustration with made-up people. In the product, each prospect’s profile shows this
            answer and its reason for every channel.
          </p>
        </figure>
      </section>

      <section className="home-section" aria-labelledby="case-h">
        <h2 id="case-h">The case for it</h2>
        <p className="home-intro">{caseIntro}</p>
        <ul className="outcomes">
          {outcomes.map((o) => (
            <li key={o.title}>
              <h3>{o.title}</h3>
              <p>{o.body}</p>
            </li>
          ))}
        </ul>
      </section>

      <section className="home-section" aria-labelledby="flow-h">
        <h2 id="flow-h">How it works</h2>
        <ol className="flow">
          {flow.map((s) => (
            <li key={s.title}>
              <h3>{s.title}</h3>
              <p>{s.line}</p>
            </li>
          ))}
        </ol>
        <p>
          <Link to="/how-it-works">Read the full walkthrough</Link>, including how it connects to
          NpiData and HireHub.
        </p>
      </section>

      <section className="home-section" aria-labelledby="change-h">
        <h2 id="change-h">What changes for the business</h2>
        <div className="table-wrap">
          <table>
            <caption className="sr-only">
              Outreach by spreadsheet and personal inboxes compared with Recruiter CRM
            </caption>
            <thead>
              <tr>
                <th scope="col">Topic</th>
                <th scope="col">Spreadsheets and personal inboxes</th>
                <th scope="col">Recruiter CRM</th>
              </tr>
            </thead>
            <tbody>
              {contrasts.map((c) => (
                <tr key={c.topic}>
                  <th scope="row">{c.topic}</th>
                  <td>{c.before}</td>
                  <td>{c.after}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section className="home-section" aria-labelledby="control-h">
        <h2 id="control-h">What leadership controls</h2>
        <dl className="controls">
          {controls.map((c) => (
            <div key={c.title}>
              <dt>{c.title}</dt>
              <dd>{c.body}</dd>
            </div>
          ))}
        </dl>
      </section>

      <section className="home-section" aria-labelledby="pilot-h">
        <h2 id="pilot-h">How a pilot would show it works</h2>
        <p className="home-intro">{pilotIntro}</p>
        <ul className="measures">
          {measures.map((m) => (
            <li key={m}>{m}</li>
          ))}
        </ul>
      </section>

      <section className="home-section" aria-labelledby="status-h">
        <h2 id="status-h">Where it stands today</h2>
        <ul className="readiness">
          {status.map((s) => (
            <li key={s.status}>
              <span className={`badge ${statusTone(s.status)}`}>{s.status}</span>
              <p>{s.body}</p>
            </li>
          ))}
        </ul>
      </section>

      <section className="home-next" aria-labelledby="next-h">
        <h2 id="next-h">{nextStep.title}</h2>
        <p>{nextStep.body}</p>
        <p className="home-actions">
          <Link className="btn btn-primary" to="/how-it-works">
            See how it works
          </Link>
          <Link className="btn" to="/login">
            Sign in
          </Link>
        </p>
      </section>
    </div>
  )
}
