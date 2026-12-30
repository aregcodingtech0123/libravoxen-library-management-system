import { apiClient } from '../../lib/api/client'
import type {
  CancelReservationRequest,
  CreateStaffReservationRequest,
  ExpirySweepResultDto,
  PagedResult,
  ReservationDto,
  ReservationListParams,
} from '../../types/api'

function toReservationQueryParams(
  params: ReservationListParams,
): Record<string, string | number> {
  const query: Record<string, string | number> = {}
  if (params.page != null) query.page = params.page
  if (params.pageSize != null) query.pageSize = params.pageSize
  if (params.memberId) query.memberId = params.memberId
  if (params.bookId) query.bookId = params.bookId
  if (params.status != null) query.status = params.status
  return query
}

export async function listReservations(
  params: ReservationListParams = {},
): Promise<PagedResult<ReservationDto>> {
  const { data } = await apiClient.get<PagedResult<ReservationDto>>('/api/reservations', {
    params: toReservationQueryParams(params),
  })
  return data
}

export async function getReservation(id: string): Promise<ReservationDto> {
  const { data } = await apiClient.get<ReservationDto>(`/api/reservations/${id}`)
  return data
}

export async function createReservation(
  request: CreateStaffReservationRequest,
): Promise<ReservationDto> {
  const { data } = await apiClient.post<ReservationDto>('/api/reservations', {
    memberId: request.memberId,
    bookId: request.bookId,
  })
  return data
}

export async function cancelReservation(
  id: string,
  request: CancelReservationRequest,
): Promise<ReservationDto> {
  const { data } = await apiClient.post<ReservationDto>(`/api/reservations/${id}/cancel`, {
    cancellationReason: request.cancellationReason,
  })
  return data
}

export async function runExpirySweep(): Promise<ExpirySweepResultDto> {
  const { data } = await apiClient.post<ExpirySweepResultDto>(
    '/api/reservations/expiry-sweep',
  )
  return data
}
