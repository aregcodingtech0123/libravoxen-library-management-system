import { apiClient } from '../../lib/api/client'
import type {
  CheckoutRequest,
  LoanDto,
  LoanListParams,
  PagedResult,
} from '../../types/api'

export async function listLoans(params: LoanListParams = {}): Promise<PagedResult<LoanDto>> {
  const { data } = await apiClient.get<PagedResult<LoanDto>>('/api/loans', { params })
  return data
}

export async function checkoutLoan(request: CheckoutRequest): Promise<LoanDto> {
  const { data } = await apiClient.post<LoanDto>('/api/loans/checkout', request)
  return data
}

export async function returnLoan(id: string): Promise<LoanDto> {
  const { data } = await apiClient.post<LoanDto>(`/api/loans/${id}/return`)
  return data
}