import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { AxiosError, type AxiosResponse } from 'axios'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '../../test/testUtils'
import { ReservationStatus, type ReservationDto } from '../../types/api'
import * as booksApi from '../books/booksApi'
import * as membersApi from '../members/membersApi'
import { ReservationsPage } from './ReservationsPage'
import * as reservationsApi from './reservationsApi'

vi.mock('./reservationsApi')
vi.mock('../members/membersApi')
vi.mock('../books/booksApi')

const memberId = '22222222-2222-4222-8222-222222222222'
const bookId = '33333333-3333-4333-8333-333333333333'
const copyId = '55555555-5555-4555-8555-555555555555'
const reservationIdA = '11111111-1111-4111-8111-111111111111'
const reservationIdB = '99999999-9999-4999-8999-999999999999'

function paged(items: ReservationDto[], page = 1, totalPages = 1, totalCount = items.length) {
  return {
    items,
    page,
    pageSize: 20,
    totalCount,
    totalPages,
  }
}

function makeReservation(overrides: Partial<ReservationDto> = {}): ReservationDto {
  return {
    id: '11111111-1111-4111-8111-111111111111',
    memberId,
    memberNumber: 'M-100',
    memberFullName: 'Ada Lovelace',
    bookId,
    bookTitle: 'Notes on the Analytical Engine',
    bookCopyId: null,
    assignedBookCopyId: null,
    status: ReservationStatus.Pending,
    queueTicket: 12,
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
    createdByUserId: '44444444-4444-4444-8444-444444444444',
    createdAtUtc: '2026-01-01T00:00:00Z',
    expiredByUserId: null,
    ...overrides,
  }
}

function conflictError(detail: string) {
  return new AxiosError(
    'Conflict',
    'ERR_BAD_REQUEST',
    undefined,
    undefined,
    {
      status: 409,
      data: { status: 409, title: 'Conflict', detail },
    } as AxiosResponse,
  )
}

describe('ReservationsPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([]))
    vi.mocked(membersApi.listMembers).mockResolvedValue({
      items: [
        {
          id: memberId,
          memberNumber: 'M-100',
          firstName: 'Ada',
          lastName: 'Lovelace',
          email: 'ada@example.com',
          isActive: true,
          joinedAtUtc: '2020-01-01T00:00:00Z',
        },
        {
          id: '66666666-6666-4666-8666-666666666666',
          memberNumber: 'M-101',
          firstName: 'Inactive',
          lastName: 'Member',
          email: 'inactive@example.com',
          isActive: false,
          joinedAtUtc: '2020-01-01T00:00:00Z',
        },
      ],
      page: 1,
      pageSize: 100,
      totalCount: 2,
      totalPages: 1,
    })
    vi.mocked(booksApi.listBooks).mockResolvedValue({
      items: [
        {
          id: bookId,
          title: 'Notes on the Analytical Engine',
          isbn: '978-1',
          publicationYear: null,
          publisherId: null,
          publisher: null,
          languageId: 'lang-1',
          language: { id: 'lang-1', isoCode: 'und', displayName: 'Undetermined' },
          authors: [],
          categories: [],
          bibliographicIncomplete: false,
          requiresAuthorReview: false,
          copyCount: 2,
        },
        {
          id: '77777777-7777-4777-8777-777777777777',
          title: 'Zero Copy Book',
          isbn: '978-0',
          publicationYear: null,
          publisherId: null,
          publisher: null,
          languageId: 'lang-1',
          language: { id: 'lang-1', isoCode: 'und', displayName: 'Undetermined' },
          authors: [],
          categories: [],
          bibliographicIncomplete: false,
          requiresAuthorReview: false,
          copyCount: 0,
        },
      ],
      page: 1,
      pageSize: 100,
      totalCount: 2,
      totalPages: 1,
    })
    vi.mocked(booksApi.listBookCopies).mockResolvedValue([
      { id: copyId, bookId, barcode: 'BC-100' },
    ])
  })

  it('shows loading state while the list is fetched', () => {
    vi.mocked(reservationsApi.listReservations).mockReturnValue(new Promise(() => undefined))
    renderWithProviders(<ReservationsPage />)
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('renders list error with retry', async () => {
    vi.mocked(reservationsApi.listReservations).mockRejectedValue(new Error('list failed'))
    renderWithProviders(<ReservationsPage />)
    expect(await screen.findByRole('alert')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /try again/i })).toBeInTheDocument()
  })

  it('renders empty state', async () => {
    renderWithProviders(<ReservationsPage />)
    expect(await screen.findByText('No reservations yet')).toBeInTheDocument()
  })

  it('renders reservation list rows', async () => {
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(
      paged([makeReservation()]),
    )
    renderWithProviders(<ReservationsPage />)
    expect(await screen.findByText('Ada Lovelace')).toBeInTheDocument()
    expect(screen.getByText('M-100')).toBeInTheDocument()
    expect(screen.getByText('Notes on the Analytical Engine')).toBeInTheDocument()
    expect(screen.getAllByText('Pending').length).toBeGreaterThan(1)
  })

  it('applies status filter and pagination query params', async () => {
    const user = userEvent.setup()
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(
      paged([makeReservation()], 1, 2, 21),
    )
    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')

    await user.selectOptions(screen.getByLabelText('Status'), '0')
    await waitFor(() => {
      expect(reservationsApi.listReservations).toHaveBeenCalledWith(
        expect.objectContaining({ status: ReservationStatus.Pending, page: 1 }),
      )
    })

    await user.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => {
      expect(reservationsApi.listReservations).toHaveBeenCalledWith(
        expect.objectContaining({ page: 2 }),
      )
    })
  })

  it('shows detail fields including pickup deadline and assigned copy', async () => {
    const user = userEvent.setup()
    const ready = makeReservation({
      status: ReservationStatus.ReadyForPickup,
      bookCopyId: copyId,
      assignedBookCopyId: copyId,
      queuePosition: null,
      pickupDeadlineUtc: '2026-01-08T12:00:00Z',
      readyAtUtc: '2026-01-01T12:00:00Z',
    })
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([ready]))
    vi.mocked(reservationsApi.getReservation).mockResolvedValue(ready)

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    await user.click(screen.getByRole('button', { name: 'View' }))

    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Queue ticket')).toBeInTheDocument()
    expect(within(dialog).getByText('12')).toBeInTheDocument()
    expect(within(dialog).getByText('Assigned copy ID')).toBeInTheDocument()
    expect(within(dialog).getByText('Book copy ID')).toBeInTheDocument()
    expect(within(dialog).getAllByText(new RegExp(copyId)).length).toBeGreaterThan(0)
    expect(reservationsApi.getReservation).toHaveBeenCalledWith(ready.id)
  })

  it('creates a reservation with memberId and bookId then refreshes the list', async () => {
    const user = userEvent.setup()
    const created = makeReservation({ status: ReservationStatus.ReadyForPickup })
    vi.mocked(reservationsApi.createReservation).mockResolvedValue(created)

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')
    await user.click(screen.getByRole('button', { name: 'Create reservation' }))

    const dialog = await screen.findByRole('dialog')
    await user.click(await within(dialog).findByRole('option', { name: /M-100/ }))
    await user.click(within(dialog).getByRole('option', { name: /Notes on the Analytical Engine/ }))
    await user.click(within(dialog).getByRole('button', { name: 'Create reservation' }))

    await waitFor(() => {
      expect(reservationsApi.createReservation).toHaveBeenCalledWith({
        memberId,
        bookId,
      })
    })
    expect(await screen.findByRole('status')).toHaveTextContent(/Created as Ready for pickup/i)
    await waitFor(() => {
      expect(vi.mocked(reservationsApi.listReservations).mock.calls.length).toBeGreaterThan(1)
    })
  })

  it('keeps the create modal open and shows 409 conflict text', async () => {
    const user = userEvent.setup()
    vi.mocked(reservationsApi.createReservation).mockRejectedValue(
      conflictError('The member already has an active reservation for this title.'),
    )

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')
    await user.click(screen.getByRole('button', { name: 'Create reservation' }))

    const dialog = await screen.findByRole('dialog')
    await user.click(await within(dialog).findByRole('option', { name: /M-100/ }))
    await user.click(within(dialog).getByRole('option', { name: /Notes on the Analytical Engine/ }))
    await user.click(within(dialog).getByRole('button', { name: 'Create reservation' }))

    expect(
      await within(dialog).findByText(
        'The member already has an active reservation for this title.',
      ),
    ).toBeInTheDocument()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('does not call create when member and book are missing', async () => {
    const user = userEvent.setup()
    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')
    await user.click(screen.getByRole('button', { name: 'Create reservation' }))

    const dialog = await screen.findByRole('dialog')
    await within(dialog).findByRole('listbox', { name: 'Member' })
    await user.click(within(dialog).getByRole('button', { name: 'Create reservation' }))

    expect(reservationsApi.createReservation).not.toHaveBeenCalled()
    expect(await within(dialog).findByText('Select a member.')).toBeInTheDocument()
  })

  it('cancels a pending reservation with a required reason', async () => {
    const user = userEvent.setup()
    const pending = makeReservation()
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([pending]))
    vi.mocked(reservationsApi.cancelReservation).mockResolvedValue({
      ...pending,
      status: ReservationStatus.Cancelled,
    })

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    const dialog = screen.getByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Confirm cancel' }))
    expect(reservationsApi.cancelReservation).not.toHaveBeenCalled()
    expect(await within(dialog).findByText('Cancellation reason is required.')).toBeInTheDocument()

    await user.type(within(dialog).getByLabelText('Cancellation reason'), 'Patron requested')
    await user.click(within(dialog).getByRole('button', { name: 'Confirm cancel' }))

    await waitFor(() => {
      expect(reservationsApi.cancelReservation).toHaveBeenCalledWith(pending.id, {
        cancellationReason: 'Patron requested',
      })
    })
    await waitFor(() => {
      expect(vi.mocked(reservationsApi.listReservations).mock.calls.length).toBeGreaterThan(1)
    })
  })

  it('hides cancel for expired reservations', async () => {
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(
      paged([makeReservation({ status: ReservationStatus.Expired, queuePosition: null })]),
    )
    renderWithProviders(<ReservationsPage />)
    expect(await screen.findByText('Ada Lovelace')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancel' })).toBeNull()
    expect(screen.getByRole('button', { name: 'View' })).toBeInTheDocument()
  })

  it('shows cancel 409 detail in the confirm modal', async () => {
    const user = userEvent.setup()
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(
      paged([makeReservation()]),
    )
    vi.mocked(reservationsApi.cancelReservation).mockRejectedValue(
      conflictError('Cannot cancel a terminal reservation.'),
    )

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Cancellation reason'), 'too late')
    await user.click(within(dialog).getByRole('button', { name: 'Confirm cancel' }))

    expect(
      await within(dialog).findByText('Cannot cancel a terminal reservation.'),
    ).toBeInTheDocument()
  })

  it('confirms expiry sweep and displays returned counts', async () => {
    const user = userEvent.setup()
    vi.mocked(reservationsApi.runExpirySweep).mockResolvedValue({
      expiredCount: 3,
      promotedCount: 2,
      processedAtUtc: '2026-01-02T00:00:00Z',
    })

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')
    await user.click(screen.getByRole('button', { name: 'Run expiry sweep' }))

    const dialog = screen.getByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Confirm sweep' }))

    expect(await within(dialog).findByText('3')).toBeInTheDocument()
    expect(within(dialog).getByText('2')).toBeInTheDocument()
    expect(reservationsApi.runExpirySweep).toHaveBeenCalledTimes(1)
  })

  it('disables the sweep confirm button while the request is pending', async () => {
    const user = userEvent.setup()
    vi.mocked(reservationsApi.runExpirySweep).mockReturnValue(new Promise(() => undefined))

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')
    await user.click(screen.getByRole('button', { name: 'Run expiry sweep' }))
    const dialog = screen.getByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Confirm sweep' }))

    expect(await within(dialog).findByRole('button', { name: 'Running…' })).toBeDisabled()
  })

  it('applies member and book UUID filters to the list query', async () => {
    const user = userEvent.setup()
    const filterMember = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'
    const filterBook = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb'
    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')

    await user.type(screen.getByLabelText('Member ID'), filterMember)
    await user.type(screen.getByLabelText('Book ID'), filterBook)
    await user.click(screen.getByRole('button', { name: 'Apply' }))

    await waitFor(() => {
      expect(reservationsApi.listReservations).toHaveBeenCalledWith(
        expect.objectContaining({
          page: 1,
          memberId: filterMember,
          bookId: filterBook,
        }),
      )
    })
  })

  it('clears draft and applied filters, status, and pagination', async () => {
    const user = userEvent.setup()
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(
      paged([makeReservation()], 2, 2, 21),
    )
    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')

    await user.type(screen.getByLabelText('Member ID'), memberId)
    await user.type(screen.getByLabelText('Book ID'), bookId)
    await user.click(screen.getByRole('button', { name: 'Apply' }))
    await user.selectOptions(screen.getByLabelText('Status'), '0')
    await user.click(screen.getByRole('button', { name: 'Next' }))

    await user.click(screen.getByRole('button', { name: 'Clear filters' }))

    expect(screen.getByLabelText('Member ID')).toHaveValue('')
    expect(screen.getByLabelText('Book ID')).toHaveValue('')
    expect(screen.getByLabelText('Status')).toHaveValue('all')

    await waitFor(() => {
      const lastCall = vi.mocked(reservationsApi.listReservations).mock.calls.at(-1)?.[0]
      expect(lastCall).toEqual(
        expect.objectContaining({
          page: 1,
          pageSize: 20,
        }),
      )
      expect(lastCall?.memberId).toBeUndefined()
      expect(lastCall?.bookId).toBeUndefined()
      expect(lastCall?.status).toBeUndefined()
    })
  })

  it('resets cancellation reason when opening cancel for another reservation', async () => {
    const user = userEvent.setup()
    const pendingA = makeReservation({ id: reservationIdA, memberFullName: 'First Patron' })
    const pendingB = makeReservation({
      id: reservationIdB,
      memberFullName: 'Second Patron',
      queueTicket: 13,
    })
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([pendingA, pendingB]))

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('First Patron')
    const cancelButtons = screen.getAllByRole('button', { name: 'Cancel' })
    await user.click(cancelButtons[0])

    let dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Cancellation reason'), 'Reason for A')
    const footerClose = within(dialog)
      .getAllByRole('button', { name: 'Close' })
      .find((button) => button.textContent === 'Close')
    expect(footerClose).toBeDefined()
    await user.click(footerClose!)

    await user.click(screen.getAllByRole('button', { name: 'Cancel' })[1])
    dialog = screen.getByRole('dialog')
    expect(within(dialog).getByLabelText('Cancellation reason')).toHaveValue('')
  })

  it('clears cancellation reason after a successful cancel', async () => {
    const user = userEvent.setup()
    const pendingA = makeReservation({ id: reservationIdA, memberFullName: 'First Patron' })
    const pendingB = makeReservation({
      id: reservationIdB,
      memberFullName: 'Second Patron',
      queueTicket: 13,
    })
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([pendingA, pendingB]))
    vi.mocked(reservationsApi.cancelReservation).mockResolvedValue({
      ...pendingA,
      status: ReservationStatus.Cancelled,
    })

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('First Patron')
    const cancelButtons = screen.getAllByRole('button', { name: 'Cancel' })
    await user.click(cancelButtons[0])

    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Cancellation reason'), 'Done')
    await user.click(within(dialog).getByRole('button', { name: 'Confirm cancel' }))

    await waitFor(() => {
      expect(screen.queryByRole('dialog')).toBeNull()
    })

    const cancelAfterSuccess = screen.getAllByRole('button', { name: 'Cancel' })
    await user.click(cancelAfterSuccess[1])
    const nextDialog = screen.getByRole('dialog')
    expect(within(nextDialog).getByLabelText('Cancellation reason')).toHaveValue('')
  })

  it('shows cancel for pending and ready-for-pickup but not terminal statuses', async () => {
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(
      paged([
        makeReservation({ id: reservationIdA, status: ReservationStatus.Pending }),
        makeReservation({
          id: '88888888-8888-4888-8888-888888888888',
          status: ReservationStatus.ReadyForPickup,
          memberFullName: 'Ready Patron',
          queueTicket: 20,
        }),
        makeReservation({
          id: '77777777-7777-4777-8777-777777777777',
          status: ReservationStatus.Completed,
          memberFullName: 'Completed Patron',
          queueTicket: 21,
        }),
        makeReservation({
          id: '66666666-6666-4666-8666-666666666666',
          status: ReservationStatus.Cancelled,
          memberFullName: 'Cancelled Patron',
          queueTicket: 22,
        }),
        makeReservation({
          id: '55555555-5555-4555-8555-555555555554',
          status: ReservationStatus.Expired,
          memberFullName: 'Expired Patron',
          queueTicket: 23,
        }),
      ]),
    )

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    expect(screen.getAllByRole('button', { name: 'Cancel' })).toHaveLength(2)
  })

  it('shows barcode when copy lookup succeeds', async () => {
    const user = userEvent.setup()
    const ready = makeReservation({
      status: ReservationStatus.ReadyForPickup,
      assignedBookCopyId: copyId,
      bookCopyId: copyId,
    })
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([ready]))
    vi.mocked(reservationsApi.getReservation).mockResolvedValue(ready)
    vi.mocked(booksApi.listBookCopies).mockResolvedValue([
      { id: copyId, bookId, barcode: 'BC-100' },
    ])

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    await user.click(screen.getByRole('button', { name: 'View' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getAllByText(new RegExp(`BC-100`)).length).toBeGreaterThan(0)
  })

  it('shows a non-blocking message when barcode lookup fails', async () => {
    const user = userEvent.setup()
    const ready = makeReservation({
      status: ReservationStatus.ReadyForPickup,
      assignedBookCopyId: copyId,
    })
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([ready]))
    vi.mocked(reservationsApi.getReservation).mockResolvedValue(ready)
    vi.mocked(booksApi.listBookCopies).mockRejectedValue(new Error('network down'))

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    await user.click(screen.getByRole('button', { name: 'View' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Barcode information could not be loaded.')).toBeInTheDocument()
    expect(within(dialog).getAllByText(new RegExp(copyId)).length).toBeGreaterThan(0)
    expect(within(dialog).queryByText('network down')).toBeNull()
  })

  it('keeps GUID fallback when no matching copy is returned', async () => {
    const user = userEvent.setup()
    const ready = makeReservation({
      status: ReservationStatus.ReadyForPickup,
      assignedBookCopyId: copyId,
    })
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([ready]))
    vi.mocked(reservationsApi.getReservation).mockResolvedValue(ready)
    vi.mocked(booksApi.listBookCopies).mockResolvedValue([
      { id: 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', bookId, barcode: 'OTHER' },
    ])

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    await user.click(screen.getByRole('button', { name: 'View' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getAllByText(new RegExp(copyId)).length).toBeGreaterThan(0)
    expect(within(dialog).queryByText('Barcode information could not be loaded.')).toBeNull()
  })

  it('displays audit actor user IDs and em dashes for null values', async () => {
    const user = userEvent.setup()
    const cancelled = makeReservation({
      status: ReservationStatus.Cancelled,
      cancelledByUserId: 'cccccccc-cccc-4ccc-8ccc-cccccccccccc',
      expiredByUserId: null,
    })
    vi.mocked(reservationsApi.listReservations).mockResolvedValue(paged([cancelled]))
    vi.mocked(reservationsApi.getReservation).mockResolvedValue(cancelled)

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('Ada Lovelace')
    await user.click(screen.getByRole('button', { name: 'View' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Created by user ID')).toBeInTheDocument()
    expect(within(dialog).getByText('Cancelled by user ID')).toBeInTheDocument()
    expect(within(dialog).getByText('Expired by user ID')).toBeInTheDocument()
    expect(within(dialog).getByText('cccccccc-cccc-4ccc-8ccc-cccccccccccc')).toBeInTheDocument()
    expect(within(dialog).getByText('44444444-4444-4444-8444-444444444444')).toBeInTheDocument()
    const expiredRows = within(dialog).getAllByText('—')
    expect(expiredRows.length).toBeGreaterThan(0)
  })

  it('selects create options with keyboard navigation', async () => {
    const user = userEvent.setup()
    vi.mocked(reservationsApi.createReservation).mockResolvedValue(makeReservation())
    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')
    await user.click(screen.getByRole('button', { name: 'Create reservation' }))

    const dialog = await screen.findByRole('dialog')
    const memberList = await within(dialog).findByRole('listbox', { name: 'Member' })
    fireEvent.keyDown(memberList, { key: 'ArrowDown' })
    fireEvent.keyDown(memberList, { key: 'Enter' })
    const bookList = within(dialog).getByRole('listbox', { name: 'Book' })
    fireEvent.keyDown(bookList, { key: 'ArrowDown' })
    fireEvent.keyDown(bookList, { key: 'Enter' })
    await user.click(within(dialog).getByRole('button', { name: 'Create reservation' }))

    await waitFor(() => {
      expect(reservationsApi.createReservation).toHaveBeenCalledWith({
        memberId,
        bookId,
      })
    })
  })

  it('shows sweep 503 error in the modal', async () => {
    const user = userEvent.setup()
    const unavailable = new AxiosError(
      'Unavailable',
      'ERR_BAD_RESPONSE',
      undefined,
      undefined,
      {
        status: 503,
        data: { status: 503, title: 'Service Unavailable', detail: 'Persistence is temporarily unavailable.' },
      } as AxiosResponse,
    )
    vi.mocked(reservationsApi.runExpirySweep).mockRejectedValue(unavailable)

    renderWithProviders(<ReservationsPage />)
    await screen.findByText('No reservations yet')
    await user.click(screen.getByRole('button', { name: 'Run expiry sweep' }))
    const dialog = screen.getByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Confirm sweep' }))

    expect(
      await within(dialog).findByText('Persistence is temporarily unavailable.'),
    ).toBeInTheDocument()
  })
})
