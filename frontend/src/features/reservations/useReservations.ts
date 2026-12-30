import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type {
  CancelReservationRequest,
  CreateStaffReservationRequest,
  ReservationListParams,
} from '../../types/api'
import {
  cancelReservation,
  createReservation,
  getReservation,
  listReservations,
  runExpirySweep,
} from './reservationsApi'

export const reservationKeys = {
  all: ['reservations'] as const,
  list: (params: ReservationListParams) =>
    [...reservationKeys.all, 'list', params] as const,
  detail: (id: string) => [...reservationKeys.all, 'detail', id] as const,
}

export function useReservationsList(params: ReservationListParams) {
  return useQuery({
    queryKey: reservationKeys.list(params),
    queryFn: () => listReservations(params),
  })
}

export function useReservation(id: string | null) {
  return useQuery({
    queryKey: reservationKeys.detail(id ?? ''),
    queryFn: () => {
      if (!id) {
        throw new Error('Reservation id is required.')
      }
      return getReservation(id)
    },
    enabled: Boolean(id),
  })
}

export function useCreateReservation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateStaffReservationRequest) => createReservation(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: reservationKeys.all })
    },
    throwOnError: false,
  })
}

export function useCancelReservation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      id,
      request,
    }: {
      id: string
      request: CancelReservationRequest
    }) => cancelReservation(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: reservationKeys.all })
    },
    throwOnError: false,
  })
}

export function useExpirySweep() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => runExpirySweep(),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: reservationKeys.all })
    },
    throwOnError: false,
  })
}
