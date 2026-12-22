import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { registerAuthSessionHandlers } from '../../lib/api/authSession'
import { resetApiClientCsrfState } from '../../lib/api/client'
import { ensureCsrfToken, clearCsrfToken } from '../../lib/api/csrf'
import { toApiError } from '../../lib/api/errors'
import type { AuthStatus, CurrentUser, LoginRequest } from '../../types/auth'
import * as authApi from './authApi'
import { AuthContext, type AuthContextValue } from './authContext'
import { isAdmin, isLibrarian } from './authUtils'

export type { AuthContextValue } from './authContext'

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [user, setUser] = useState<CurrentUser | null>(null)
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [sessionErrorMessage, setSessionErrorMessage] = useState<string | null>(null)
  const restoreInFlight = useRef<Promise<void> | null>(null)

  const clearLocalSession = useCallback(() => {
    setUser(null)
    setStatus('unauthenticated')
    setSessionErrorMessage(null)
    queryClient.clear()
    clearCsrfToken()
    resetApiClientCsrfState()
  }, [queryClient])

  const refreshUser = useCallback(async () => {
    const current = await authApi.getCurrentUser()
    setUser(current)
    setStatus('authenticated')
    setSessionErrorMessage(null)
  }, [])

  const restoreSession = useCallback(async () => {
    setStatus('loading')
    setSessionErrorMessage(null)
    try {
      await ensureCsrfToken()
      await refreshUser()
    } catch (error) {
      const apiError = toApiError(error)
      if (apiError.status === 401) {
        setUser(null)
        setStatus('unauthenticated')
        return
      }
      setUser(null)
      setStatus('session-error')
      setSessionErrorMessage(apiError.message)
    }
  }, [refreshUser])

  const retrySessionRestore = useCallback(async () => {
    if (restoreInFlight.current) {
      await restoreInFlight.current
      return
    }
    const task = restoreSession()
    restoreInFlight.current = task
    try {
      await task
    } finally {
      restoreInFlight.current = null
    }
  }, [restoreSession])

  useEffect(() => {
    registerAuthSessionHandlers({
      snapshot: {
        status,
        setStatus,
        clearUser: () => setUser(null),
      },
      onUnauthorized: () => {
        setUser(null)
        setStatus('unauthenticated')
        setSessionErrorMessage(null)
        queryClient.clear()
        clearCsrfToken()
      },
    })
  }, [queryClient, status])

  useEffect(() => {
    void retrySessionRestore()
  }, [retrySessionRestore])

  const login = useCallback(
    async (credentials: LoginRequest) => {
      await ensureCsrfToken()
      const profile = await authApi.login(credentials)
      setUser(profile)
      setStatus('authenticated')
      setSessionErrorMessage(null)
    },
    [],
  )

  const logout = useCallback(async () => {
    try {
      await authApi.logout()
    } catch (error) {
      const apiError = toApiError(error)
      if (apiError.status !== 401) {
        throw error
      }
    } finally {
      clearLocalSession()
    }
  }, [clearLocalSession])

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      status,
      sessionErrorMessage,
      isAuthenticated: status === 'authenticated' && user !== null,
      isAdmin: isAdmin(user),
      isLibrarian: isLibrarian(user),
      login,
      logout,
      refreshUser,
      retrySessionRestore,
      clearLocalSession,
    }),
    [
      user,
      status,
      sessionErrorMessage,
      login,
      logout,
      refreshUser,
      retrySessionRestore,
      clearLocalSession,
    ],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}