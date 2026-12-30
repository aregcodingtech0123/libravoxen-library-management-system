import MockAdapter from 'axios-mock-adapter'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from '../../lib/api/client'
import { clearCsrfToken } from '../../lib/api/csrf'
import { ReservationStatus } from '../../types/api'
import {
  cancelReservation,
  createReservation,
  getReservation,
  listReservations,
  runExpirySweep,
} from './reservationsApi'

const reservation = {
  id: '11111111-1111-1111-1111-111111111111',
  memberId: '22222222-2222-2222-2222-222222222222',
  memberNumber: 'M-100',
  memberFullName: 'Ada Lovelace',
  bookId: '33333333-3333-3333-3333-333333333333',
  bookTitle: 'Notes',
  bookCopyId: null,
  assignedBookCopyId: null,
  status: ReservationStatus.Pending,
  queueTicket: 1,
  queuePosition: 1,
  reservedAtUtc: '2026-01-01T00:00:00Z',
  readyAtUtc: null,
  pickupDeadlineUtc: null,
  completedAtUtc: null,
  cancelledAtUtc: null,
  expiredAtUtc: null,
  cancelledBy: null,
  cancelledByUserId: null,
  cancellationReason: null,
  createdByUserId: '44444444-4444-4444-4444-444444444444',
  createdAtUtc: '2026-01-01T00:00:00Z',
  expiredByUserId: null,
}

describe('reservationsApi', () => {
  let mock: MockAdapter

  beforeEach(() => {
    mock = new MockAdapter(apiClient)
    clearCsrfToken()
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ token: 'csrf-test' }),
      }),
    )
  })

  afterEach(() => {
    mock.restore()
    clearCsrfToken()
    vi.unstubAllGlobals()
  })

  it('lists reservations with query parameters including numeric status 0', async () => {
    mock.onGet('/api/reservations').reply(200, {
      items: [reservation],
      page: 2,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    })

    const result = await listReservations({
      page: 2,
      pageSize: 20,
      memberId: reservation.memberId,
      bookId: reservation.bookId,
      status: ReservationStatus.Pending,
    })

    expect(result.items).toHaveLength(1)
    const params = mock.history.get[0]?.params as Record<string, unknown>
    expect(params).toMatchObject({
      page: 2,
      pageSize: 20,
      memberId: reservation.memberId,
      bookId: reservation.bookId,
      status: 0,
    })
  })

  it('gets reservation details by id', async () => {
    mock.onGet(`/api/reservations/${reservation.id}`).reply(200, reservation)
    await expect(getReservation(reservation.id)).resolves.toEqual(reservation)
  })

  it('creates a reservation with only memberId and bookId', async () => {
    mock.onPost('/api/reservations').reply((config) => {
      const body = JSON.parse(config.data as string) as Record<string, unknown>
      expect(body).toEqual({
        memberId: reservation.memberId,
        bookId: reservation.bookId,
      })
      expect(body).not.toHaveProperty('createdByUserId')
      expect(body).not.toHaveProperty('cancelledByUserId')
      return [201, { ...reservation, status: ReservationStatus.ReadyForPickup }]
    })

    const created = await createReservation({
      memberId: reservation.memberId,
      bookId: reservation.bookId,
    })
    expect(created.status).toBe(ReservationStatus.ReadyForPickup)
  })

  it('cancels a reservation with cancellationReason only', async () => {
    mock.onPost(`/api/reservations/${reservation.id}/cancel`).reply((config) => {
      const body = JSON.parse(config.data as string) as Record<string, unknown>
      expect(body).toEqual({ cancellationReason: 'Patron requested' })
      expect(body).not.toHaveProperty('cancelledByUserId')
      return [200, { ...reservation, status: ReservationStatus.Cancelled }]
    })

    const cancelled = await cancelReservation(reservation.id, {
      cancellationReason: 'Patron requested',
    })
    expect(cancelled.status).toBe(ReservationStatus.Cancelled)
  })

  it('runs expiry sweep with an empty body and no actor fields', async () => {
    mock.onPost('/api/reservations/expiry-sweep').reply((config) => {
      expect(config.data).toBeUndefined()
      return [
        200,
        {
          expiredCount: 2,
          promotedCount: 1,
          processedAtUtc: '2026-01-02T00:00:00Z',
        },
      ]
    })

    await expect(runExpirySweep()).resolves.toEqual({
      expiredCount: 2,
      promotedCount: 1,
      processedAtUtc: '2026-01-02T00:00:00Z',
    })
  })

  it('propagates 409 conflict from create', async () => {
    mock.onPost('/api/reservations').reply(409, {
      status: 409,
      title: 'Conflict',
      detail: 'The member already has an active reservation for this title.',
    })

    await expect(
      createReservation({
        memberId: reservation.memberId,
        bookId: reservation.bookId,
      }),
    ).rejects.toMatchObject({ response: { status: 409 } })
  })
})
