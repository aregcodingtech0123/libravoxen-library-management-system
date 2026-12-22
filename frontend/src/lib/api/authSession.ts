import type { AuthStatus } from '../../types/auth'

type UnauthorizedHandler = (options?: { preservePath?: boolean }) => void

type SessionSnapshot = {
  status: AuthStatus
  setStatus: (status: AuthStatus) => void
  clearUser: () => void
}

let onUnauthorized: UnauthorizedHandler | null = null
let sessionSnapshot: SessionSnapshot | null = null

export function registerAuthSessionHandlers(handlers: {
  onUnauthorized: UnauthorizedHandler
  snapshot: SessionSnapshot
}) {
  onUnauthorized = handlers.onUnauthorized
  sessionSnapshot = handlers.snapshot
}

export function notifyUnauthorized(preservePath = true) {
  onUnauthorized?.({ preservePath })
}

export function getAuthSessionSnapshot() {
  return sessionSnapshot
}

export function isLoginRequestUrl(url: string | undefined): boolean {
  if (!url) return false
  return url.includes('/api/auth/login')
}

export function isSessionProbeUrl(url: string | undefined): boolean {
  if (!url) return false
  return url.includes('/api/auth/me') || url.includes('/api/auth/csrf-token')
}