import { Link } from 'react-router-dom'

/** On every page: this is a proof of concept and messages are not sent by default. */
export function Footer() {
  return (
    <footer className="footer">
      <p>
        <strong>Proof of concept.</strong> Recruiter CRM is a demonstration, not a live service. By
        default no message is actually sent: texts and emails are written to a log-only outbox so
        you can see what would have gone out.
      </p>
      <p>
        <Link to="/how-it-works">How it works</Link>
      </p>
    </footer>
  )
}
