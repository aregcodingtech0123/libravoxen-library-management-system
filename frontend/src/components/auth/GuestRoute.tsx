import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { LoadingBlock } from '../common/AsyncState'
import { useAuth } from '../../features/auth/useAuth'
import { isSafeInternalPath } from '../../features/auth/authUtils'
import { SessionErrorScreen } from './SessionErrorScreen'

export function GuestRoute() {
  const { status, sessionErrorMessage, retrySessionRestore } = useAuth()
  const location = useLocation()
  const fromState = location.state as { from?: { pathname?: string } } | null
  const redirectTarget = fromState?.from?.pathname

  if (status === 'loading' || status === 'session-error') {
    if (status === 'session-error') {
      return (
        <SessionErrorScreen
          message={sessionErrorMessage ?? 'Unable to reach the server.'}
          onRetry={() => void retrySessionRestore()}
        />
      )
    }
    return (
      <div className="flex min-h-screen items-center justify-center bg-slate-50 p-6">
        <LoadingBlock label="Loading…" />
      </div>
    )
  }

  if (status === 'authenticated') {
    const target = isSafeInternalPath(redirectTarget) ? redirectTarget! : '/'
    return <Navigate to={target} replace />
  }

  return <Outlet />
}