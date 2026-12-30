import { ReservationStatus } from '../../types/api'

const labels: Record<ReservationStatus, string> = {
  [ReservationStatus.Pending]: 'Pending',
  [ReservationStatus.ReadyForPickup]: 'Ready for pickup',
  [ReservationStatus.Completed]: 'Completed',
  [ReservationStatus.Cancelled]: 'Cancelled',
  [ReservationStatus.Expired]: 'Expired',
}

const badgeClass: Record<ReservationStatus, string> = {
  [ReservationStatus.Pending]: 'text-amber-800',
  [ReservationStatus.ReadyForPickup]: 'text-green-700 font-medium',
  [ReservationStatus.Completed]: 'text-slate-600',
  [ReservationStatus.Cancelled]: 'text-slate-600',
  [ReservationStatus.Expired]: 'text-red-700',
}

export function reservationStatusLabel(status: ReservationStatus): string {
  return labels[status] ?? `Status ${status}`
}

export function reservationStatusClassName(status: ReservationStatus): string {
  return badgeClass[status] ?? 'text-slate-700'
}

export function canCancelReservation(status: ReservationStatus): boolean {
  return (
    status === ReservationStatus.Pending ||
    status === ReservationStatus.ReadyForPickup
  )
}

export const reservationStatusFilterOptions: {
  value: ReservationStatus
  label: string
}[] = [
  { value: ReservationStatus.Pending, label: labels[ReservationStatus.Pending] },
  {
    value: ReservationStatus.ReadyForPickup,
    label: labels[ReservationStatus.ReadyForPickup],
  },
  { value: ReservationStatus.Completed, label: labels[ReservationStatus.Completed] },
  { value: ReservationStatus.Cancelled, label: labels[ReservationStatus.Cancelled] },
  { value: ReservationStatus.Expired, label: labels[ReservationStatus.Expired] },
]
