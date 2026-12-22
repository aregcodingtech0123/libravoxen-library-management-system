import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { LoadingBlock } from '../common/AsyncState'
import { useAuth } from '../../features/auth/useAuth'
import { SessionErrorScreen } from './SessionErrorScreen'

export function ProtectedRoute() {
  const { status, sessionErrorMessage, retrySessionRestore } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return (
      <div className="flex min-h-screen items-center justify-center bg-slate-50 p-6">
        <LoadingBlock label="Checking your session…" />
      </div>
    )
  }

  if (status === 'session-error') {
    return (
      <SessionErrorScreen
        message={sessionErrorMessage ?? 'Unable to verify your session.'}
        onRetry={() => void retrySessionRestore()}
      />
    )
  }

  if (status === 'unauthenticated') {
    return <Navigate to="/login" replace state={{ from: location }} />
  }

  return <Outlet />
}