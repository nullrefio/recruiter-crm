import { Link } from 'react-router-dom'
import { EmptyState } from '../components/States'

export default function NotFoundPage() {
  return (
    <EmptyState title="Page not found" heading>
      There is nothing at this address. <Link to="/today">Go to Today</Link> or read{' '}
      <Link to="/how-it-works">how it works</Link>.
    </EmptyState>
  )
}
