import { createContext } from 'react'
import type { AuthStatus, CurrentUser, LoginRequest } from '../../types/auth'

export interface AuthContextValue {
  user: CurrentUser | null
  status: AuthStatus
  sessionErrorMessage: string | null
  isAuthenticated: boolean
  isAdmin: boolean
  isLibrarian: boolean
  login: (credentials: LoginRequest) => Promise<void>
  logout: () => Promise<void>
  refreshUser: () => Promise<void>
  retrySessionRestore: () => Promise<void>
  clearLocalSession: () => void
}

export const AuthContext = createContext<AuthContextValue | null>(null)