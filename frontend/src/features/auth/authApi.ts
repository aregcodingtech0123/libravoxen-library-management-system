import { apiClient } from '../../lib/api/client'
import { ensureCsrfToken } from '../../lib/api/csrf'
import type {
  ChangePasswordRequest,
  CurrentUser,
  LoginRequest,
} from '../../types/auth'

export async function getCsrfToken(): Promise<string> {
  return ensureCsrfToken()
}

export async function login(request: LoginRequest): Promise<CurrentUser> {
  const { data } = await apiClient.post<CurrentUser>('/api/auth/login', request, {
    skipAuthRedirect: true,
  })
  return data
}

export async function logout(): Promise<void> {
  await apiClient.post('/api/auth/logout', null, { skipAuthRedirect: true })
}

export async function getCurrentUser(): Promise<CurrentUser> {
  const { data } = await apiClient.get<CurrentUser>('/api/auth/me', {
    skipAuthRedirect: true,
  })
  return data
}

export async function changePassword(request: ChangePasswordRequest): Promise<void> {
  await apiClient.post('/api/auth/change-password', request, { skipAuthRedirect: true })
}