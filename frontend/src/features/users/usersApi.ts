import { apiClient } from '../../lib/api/client'
import type { PagedResult, PaginationParams } from '../../types/api'
import type { CreateSystemAccountRequest, SystemAccount } from '../../types/auth'

export async function listSystemAccounts(
  params: PaginationParams = {},
): Promise<PagedResult<SystemAccount>> {
  const { data } = await apiClient.get<PagedResult<SystemAccount>>('/api/users', { params })
  return data
}

export async function createLibrarianAccount(
  request: CreateSystemAccountRequest,
): Promise<SystemAccount> {
  const { data } = await apiClient.post<SystemAccount>('/api/users', request)
  return data
}

export async function deactivateSystemAccount(id: string): Promise<void> {
  await apiClient.delete(`/api/users/${id}`)
}