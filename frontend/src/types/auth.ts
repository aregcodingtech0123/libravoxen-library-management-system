export const ROLES = {
  ADMIN: 'Admin',
  LIBRARIAN: 'Librarian',
} as const

export type RoleName = (typeof ROLES)[keyof typeof ROLES]

export interface LoginRequest {
  email: string
  password: string
}

export interface CurrentUser {
  id: string
  displayName: string
  email: string
  roles: string[]
}

export interface CsrfTokenResponse {
  token: string
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
  confirmNewPassword: string
}

export interface SystemAccount {
  id: string
  displayName: string
  email: string
  role: string
  isActive: boolean
}

export interface CreateSystemAccountRequest {
  displayName: string
  email: string
  password: string
}

export type AuthStatus = 'loading' | 'authenticated' | 'unauthenticated' | 'session-error'