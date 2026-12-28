import { Suspense, lazy } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { useAuth } from './auth/auth'
import { Guard } from './components/Guard'
import { Shell } from './components/Shell'
import { LoadingState } from './components/States'
import { appRoutes } from './routes'

// Every route is lazy-loaded: a page's code is fetched when it is first visited.
const HomePage = lazy(() => import('./pages/HomePage'))
const HowItWorksPage = lazy(() => import('./pages/HowItWorksPage'))
const LoginPage = lazy(() => import('./pages/LoginPage'))
const TodayPage = lazy(() => import('./pages/TodayPage'))
const ProspectsPage = lazy(() => import('./pages/ProspectsPage'))
const ProspectPage = lazy(() => import('./pages/ProspectPage'))
const SourcingPage = lazy(() => import('./pages/SourcingPage'))
const SequencesPage = lazy(() => import('./pages/SequencesPage'))
const TemplatesPage = lazy(() => import('./pages/TemplatesPage'))
const OutboxPage = lazy(() => import('./pages/OutboxPage'))
const AdminPage = lazy(() => import('./pages/AdminPage'))
const NotFoundPage = lazy(() => import('./pages/NotFoundPage'))

function permissionsFor(path: string) {
  return appRoutes.find((r) => r.path === path)?.anyOf ?? []
}

function Home() {
  const { status } = useAuth()
  // A visitor who is not signed in gets the public home page; everyone else goes to Today.
  if (status === 'signed-out') return <HomePage />
  return <Navigate to="/today" replace />
}

export default function App() {
  return (
    <Suspense fallback={<LoadingState />}>
      <Routes>
        <Route element={<Shell />}>
          <Route index element={<Home />} />
          <Route path="how-it-works" element={<HowItWorksPage />} />
          <Route path="login" element={<LoginPage />} />
          <Route
            path="today"
            element={
              <Guard anyOf={permissionsFor('/today')}>
                <TodayPage />
              </Guard>
            }
          />
          <Route
            path="prospects"
            element={
              <Guard anyOf={permissionsFor('/prospects')}>
                <ProspectsPage />
              </Guard>
            }
          />
          <Route
            path="prospects/:prospectId"
            element={
              <Guard anyOf={permissionsFor('/prospects')}>
                <ProspectPage />
              </Guard>
            }
          />
          <Route
            path="sourcing"
            element={
              <Guard anyOf={permissionsFor('/sourcing')}>
                <SourcingPage />
              </Guard>
            }
          />
          <Route
            path="sequences"
            element={
              <Guard anyOf={permissionsFor('/sequences')}>
                <SequencesPage />
              </Guard>
            }
          />
          <Route
            path="templates"
            element={
              <Guard anyOf={permissionsFor('/templates')}>
                <TemplatesPage />
              </Guard>
            }
          />
          <Route
            path="outbox"
            element={
              <Guard anyOf={permissionsFor('/outbox')}>
                <OutboxPage />
              </Guard>
            }
          />
          <Route
            path="admin"
            element={
              <Guard anyOf={permissionsFor('/admin')}>
                <AdminPage />
              </Guard>
            }
          />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </Suspense>
  )
}
