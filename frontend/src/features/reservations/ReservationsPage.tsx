import { useEffect, useState, type FormEvent } from 'react'
import { zodResolver } from '@hookform/resolvers/zod'
import { useQuery } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { Pagination } from '../../components/common/Pagination'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError } from '../../lib/api/errors'
import { formatUtcDate, formatUtcDateTime } from '../../lib/utils/format'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import {
  cancelReservationFormSchema,
  createReservationFormSchema,
  type CancelReservationFormValues,
} from '../../lib/validation/schemas'
import type { ReservationDto, ReservationListParams, ReservationStatus } from '../../types/api'
import { listBookCopies } from '../books/booksApi'
import {
  canCancelReservation,
  reservationStatusClassName,
  reservationStatusFilterOptions,
  reservationStatusLabel,
} from './reservationStatus'
import { useReservationCreateOptions } from './useReservationCreateOptions'
import { OptionListbox } from './OptionListbox'
import {
  useCancelReservation,
  useCreateReservation,
  useExpirySweep,
  useReservation,
  useReservationsList,
} from './useReservations'

export function ReservationsPage() {
  const [page, setPage] = useState(1)
  const [memberIdDraft, setMemberIdDraft] = useState('')
  const [bookIdDraft, setBookIdDraft] = useState('')
  const [memberIdFilter, setMemberIdFilter] = useState('')
  const [bookIdFilter, setBookIdFilter] = useState('')
  const [statusFilter, setStatusFilter] = useState<ReservationStatus | undefined>(undefined)
  const [createOpen, setCreateOpen] = useState(false)
  const [detailId, setDetailId] = useState<string | null>(null)
  const [cancelTarget, setCancelTarget] = useState<ReservationDto | null>(null)
  const [sweepOpen, setSweepOpen] = useState(false)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)

  const params: ReservationListParams = {
    page,
    pageSize: DEFAULT_PAGE_SIZE,
    memberId: memberIdFilter.trim() || undefined,
    bookId: bookIdFilter.trim() || undefined,
    status: statusFilter,
  }

  const listQuery = useReservationsList(params)
  const createMutation = useCreateReservation()
  const cancelMutation = useCancelReservation()
  const sweepMutation = useExpirySweep()

  const applyFilters = () => {
    setMemberIdFilter(memberIdDraft.trim())
    setBookIdFilter(bookIdDraft.trim())
    setPage(1)
  }

  const clearFilters = () => {
    setMemberIdDraft('')
    setBookIdDraft('')
    setMemberIdFilter('')
    setBookIdFilter('')
    setStatusFilter(undefined)
    setPage(1)
  }

  const hasActiveFilters =
    Boolean(memberIdFilter.trim() || bookIdFilter.trim()) || statusFilter !== undefined

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">
          Create, cancel, and browse the staff reservation queue.
        </p>
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            className="rounded border border-slate-300 px-4 py-2 text-sm hover:bg-slate-50"
            onClick={() => {
              sweepMutation.reset()
              setSweepOpen(true)
            }}
          >
            Run expiry sweep
          </button>
          <button
            type="button"
            className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700"
            onClick={() => {
              createMutation.reset()
              setCreateOpen(true)
            }}
          >
            Create reservation
          </button>
        </div>
      </div>

      {successMessage ? (
        <p className="mb-4 text-sm text-green-800" role="status">
          {successMessage}
        </p>
      ) : null}

      <div className="mb-4 grid gap-3 rounded-lg border border-slate-200 bg-white p-4 md:grid-cols-2 lg:grid-cols-4">
        <FormField label="Member ID" htmlFor="filter-member">
          <input
            id="filter-member"
            className={inputClassName}
            value={memberIdDraft}
            onChange={(e) => setMemberIdDraft(e.target.value)}
            placeholder="UUID"
          />
        </FormField>
        <FormField label="Book ID" htmlFor="filter-book">
          <input
            id="filter-book"
            className={inputClassName}
            value={bookIdDraft}
            onChange={(e) => setBookIdDraft(e.target.value)}
            placeholder="UUID"
          />
        </FormField>
        <div>
          <label htmlFor="filter-status" className="mb-1 block text-sm font-medium text-slate-700">
            Status
          </label>
          <select
            id="filter-status"
            className={inputClassName}
            value={statusFilter === undefined ? 'all' : String(statusFilter)}
            onChange={(e) => {
              const value = e.target.value
              setStatusFilter(value === 'all' ? undefined : (Number(value) as ReservationStatus))
              setPage(1)
            }}
          >
            <option value="all">All</option>
            {reservationStatusFilterOptions.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        </div>
        <div className="flex flex-wrap items-end gap-2">
          <button
            type="button"
            className="rounded border border-slate-300 px-3 py-2 text-sm hover:bg-slate-50"
            onClick={applyFilters}
          >
            Apply
          </button>
          <button
            type="button"
            className="rounded border border-slate-300 px-3 py-2 text-sm hover:bg-slate-50"
            onClick={clearFilters}
            aria-label="Clear filters"
          >
            Clear filters
          </button>
        </div>
      </div>

      {listQuery.isLoading ? <LoadingBlock /> : null}
      {listQuery.isError ? (
        <ErrorBlock error={listQuery.error} onRetry={() => void listQuery.refetch()} />
      ) : null}

      {listQuery.data ? (
        <>
          {listQuery.data.items.length === 0 ? (
            <EmptyBlock
              title={hasActiveFilters ? 'No matching reservations' : 'No reservations yet'}
              message={
                hasActiveFilters
                  ? 'Try adjusting or clearing your filters. Member and book filters use UUID values.'
                  : 'Create a reservation to add the first queue record.'
              }
            />
          ) : (
            <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
              <table className="min-w-full text-left text-sm">
                <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
                  <tr>
                    <th className="px-4 py-3 font-medium">Member</th>
                    <th className="px-4 py-3 font-medium">Book</th>
                    <th className="px-4 py-3 font-medium">Status</th>
                    <th className="px-4 py-3 font-medium">Queue position</th>
                    <th className="px-4 py-3 font-medium">Pickup deadline</th>
                    <th className="px-4 py-3 font-medium">Reserved</th>
                    <th className="px-4 py-3 font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {listQuery.data.items.map((reservation) => (
                    <tr key={reservation.id} className="border-b border-slate-100 last:border-0">
                      <td className="px-4 py-3">
                        <span className="font-mono text-xs">{reservation.memberNumber}</span>
                        <span className="mt-0.5 block">{reservation.memberFullName}</span>
                      </td>
                      <td className="px-4 py-3">{reservation.bookTitle}</td>
                      <td className="px-4 py-3">
                        <span className={reservationStatusClassName(reservation.status)}>
                          {reservationStatusLabel(reservation.status)}
                        </span>
                      </td>
                      <td className="px-4 py-3">
                        {reservation.queuePosition != null ? reservation.queuePosition : '—'}
                      </td>
                      <td className="px-4 py-3">
                        {reservation.pickupDeadlineUtc
                          ? formatUtcDate(reservation.pickupDeadlineUtc)
                          : '—'}
                      </td>
                      <td className="px-4 py-3">{formatUtcDate(reservation.reservedAtUtc)}</td>
                      <td className="px-4 py-3">
                        <div className="flex flex-wrap gap-2">
                          <button
                            type="button"
                            className="text-slate-700 underline hover:text-slate-900"
                            onClick={() => setDetailId(reservation.id)}
                          >
                            View
                          </button>
                          {canCancelReservation(reservation.status) ? (
                            <button
                              type="button"
                              className="text-slate-700 underline hover:text-slate-900"
                              onClick={() => {
                                cancelMutation.reset()
                                setCancelTarget(reservation)
                              }}
                            >
                              Cancel
                            </button>
                          ) : null}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <Pagination
            page={listQuery.data.page}
            totalPages={listQuery.data.totalPages}
            totalCount={listQuery.data.totalCount}
            onPageChange={setPage}
          />
        </>
      ) : null}

      {createOpen ? (
        <CreateReservationModal
          open
          onClose={() => setCreateOpen(false)}
          mutation={createMutation}
          onCreated={(created) => {
            setSuccessMessage(`Created as ${reservationStatusLabel(created.status)}.`)
            setCreateOpen(false)
          }}
        />
      ) : null}

      <ReservationDetailModal
        reservationId={detailId}
        onClose={() => setDetailId(null)}
      />

      <CancelReservationModal
        reservation={cancelTarget}
        mutation={cancelMutation}
        onClose={() => setCancelTarget(null)}
        onCancelled={() => {
          setSuccessMessage('Reservation cancelled.')
          setCancelTarget(null)
        }}
      />

      <ExpirySweepModal
        open={sweepOpen}
        mutation={sweepMutation}
        onClose={() => setSweepOpen(false)}
      />
    </div>
  )
}

function CreateReservationModal({
  open,
  onClose,
  mutation,
  onCreated,
}: {
  open: boolean
  onClose: () => void
  mutation: ReturnType<typeof useCreateReservation>
  onCreated: (created: ReservationDto) => void
}) {
  const options = useReservationCreateOptions(open)
  const [memberId, setMemberId] = useState('')
  const [bookId, setBookId] = useState('')
  const [fieldErrors, setFieldErrors] = useState<{ memberId?: string; bookId?: string }>({})

  const onSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    const parsed = createReservationFormSchema.safeParse({ memberId, bookId })
    if (!parsed.success) {
      const next: { memberId?: string; bookId?: string } = {}
      for (const issue of parsed.error.issues) {
        const key = issue.path[0]
        if (key === 'memberId' || key === 'bookId') next[key] = issue.message
      }
      setFieldErrors(next)
      return
    }
    setFieldErrors({})
    mutation.reset()
    try {
      const created = await mutation.mutateAsync({
        memberId: parsed.data.memberId,
        bookId: parsed.data.bookId,
      })
      onCreated(created)
    } catch {
      /* shown via mutation.error */
    }
  }

  return (
    <Modal title="Create reservation" open={open} onClose={onClose}>
      {options.isLoading ? <LoadingBlock label="Loading members and books…" /> : null}
      {options.isError ? <ErrorBlock error={options.error} /> : null}
      {!options.isLoading && !options.isError ? (
        <form onSubmit={(e) => void onSubmit(e)} noValidate>
          <FormField label="Member" htmlFor="reservation-memberId" error={fieldErrors.memberId}>
            <OptionListbox
              id="reservation-memberId"
              label="Member"
              value={memberId}
              onChange={setMemberId}
              options={options.members.map((m) => ({
                value: m.id,
                label: `${m.memberNumber} — ${m.firstName} ${m.lastName}`,
              }))}
            />
          </FormField>
          <FormField label="Book" htmlFor="reservation-bookId" error={fieldErrors.bookId}>
            <OptionListbox
              id="reservation-bookId"
              label="Book"
              value={bookId}
              onChange={setBookId}
              options={options.books.map((book) => ({
                value: book.id,
                label: `${book.title} — ${book.isbn}`,
              }))}
            />
          </FormField>
          {mutation.error ? (
            <p className="mb-4 text-sm text-red-600" role="alert">
              {toApiError(mutation.error).message}
            </p>
          ) : null}
          <div className="flex justify-end gap-2">
            <button type="button" className="rounded border px-4 py-2 text-sm" onClick={onClose}>
              Close
            </button>
            <button
              type="submit"
              disabled={mutation.isPending}
              className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
            >
              {mutation.isPending ? 'Creating…' : 'Create reservation'}
            </button>
          </div>
        </form>
      ) : null}
    </Modal>
  )
}

function ReservationDetailModal({
  reservationId,
  onClose,
}: {
  reservationId: string | null
  onClose: () => void
}) {
  const detailQuery = useReservation(reservationId)
  const reservation = detailQuery.data
  const copiesQuery = useQuery({
    queryKey: ['books', reservation?.bookId, 'copies'],
    queryFn: () => listBookCopies(reservation!.bookId),
    enabled: Boolean(reservation?.bookId),
  })

  const assignedBarcode = reservation?.assignedBookCopyId
    ? copiesQuery.data?.find((copy) => copy.id === reservation.assignedBookCopyId)?.barcode
    : undefined
  const bookCopyBarcode = reservation?.bookCopyId
    ? copiesQuery.data?.find((copy) => copy.id === reservation.bookCopyId)?.barcode
    : undefined
  const copiesFailed = copiesQuery.isError

  return (
    <Modal title="Reservation details" open={Boolean(reservationId)} onClose={onClose}>
      {detailQuery.isLoading ? <LoadingBlock label="Loading reservation…" /> : null}
      {detailQuery.isError ? <ErrorBlock error={detailQuery.error} /> : null}
      {reservation ? (
        <dl className="grid gap-3 text-sm">
          <DetailRow label="Member" value={`${reservation.memberNumber} — ${reservation.memberFullName}`} />
          <DetailRow label="Book" value={reservation.bookTitle} />
          <DetailRow label="Status" value={reservationStatusLabel(reservation.status)} />
          <DetailRow label="Queue ticket" value={String(reservation.queueTicket)} />
          <DetailRow
            label="Queue position"
            value={reservation.queuePosition != null ? String(reservation.queuePosition) : '—'}
          />
          <DetailRow
            label="Book copy ID"
            value={
              reservation.bookCopyId
                ? bookCopyBarcode
                  ? `${reservation.bookCopyId} (${bookCopyBarcode})`
                  : reservation.bookCopyId
                : '—'
            }
          />
          <DetailRow
            label="Assigned copy ID"
            value={
              reservation.assignedBookCopyId
                ? assignedBarcode
                  ? `${reservation.assignedBookCopyId} (${assignedBarcode})`
                  : reservation.assignedBookCopyId
                : '—'
            }
          />
          {copiesFailed ? (
            <p className="text-xs text-amber-800" role="status">
              Barcode information could not be loaded.
            </p>
          ) : null}
          <DetailRow label="Reserved at (UTC)" value={formatUtcDateTime(reservation.reservedAtUtc)} />
          <DetailRow
            label="Ready at (UTC)"
            value={reservation.readyAtUtc ? formatUtcDateTime(reservation.readyAtUtc) : '—'}
          />
          <DetailRow
            label="Pickup deadline (UTC)"
            value={
              reservation.pickupDeadlineUtc
                ? formatUtcDateTime(reservation.pickupDeadlineUtc)
                : '—'
            }
          />
          <DetailRow
            label="Completed at (UTC)"
            value={reservation.completedAtUtc ? formatUtcDateTime(reservation.completedAtUtc) : '—'}
          />
          <DetailRow
            label="Cancelled at (UTC)"
            value={reservation.cancelledAtUtc ? formatUtcDateTime(reservation.cancelledAtUtc) : '—'}
          />
          <DetailRow label="Cancelled by" value={reservation.cancelledBy ?? '—'} />
          <DetailRow
            label="Cancelled by user ID"
            value={reservation.cancelledByUserId ?? '—'}
          />
          <DetailRow label="Cancellation reason" value={reservation.cancellationReason ?? '—'} />
          <DetailRow
            label="Expired at (UTC)"
            value={reservation.expiredAtUtc ? formatUtcDateTime(reservation.expiredAtUtc) : '—'}
          />
          <DetailRow label="Expired by user ID" value={reservation.expiredByUserId ?? '—'} />
          <DetailRow label="Created by user ID" value={reservation.createdByUserId} />
          <DetailRow label="Created at (UTC)" value={formatUtcDateTime(reservation.createdAtUtc)} />
        </dl>
      ) : null}
    </Modal>
  )
}

function DetailRow({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-xs font-medium uppercase tracking-wide text-slate-500">{label}</dt>
      <dd className="mt-0.5 break-all text-slate-900">{value}</dd>
    </div>
  )
}

function CancelReservationModal({
  reservation,
  mutation,
  onClose,
  onCancelled,
}: {
  reservation: ReservationDto | null
  mutation: ReturnType<typeof useCancelReservation>
  onClose: () => void
  onCancelled: () => void
}) {
  const {
    register,
    handleSubmit,
    formState: { errors },
    reset,
  } = useForm<CancelReservationFormValues>({
    resolver: zodResolver(cancelReservationFormSchema),
    defaultValues: { cancellationReason: '' },
  })

  useEffect(() => {
    if (reservation) {
      reset({ cancellationReason: '' })
    }
  }, [reservation?.id, reservation, reset])

  const onSubmit = async (values: CancelReservationFormValues) => {
    if (!reservation) return
    mutation.reset()
    try {
      await mutation.mutateAsync({
        id: reservation.id,
        request: { cancellationReason: values.cancellationReason },
      })
      reset()
      onCancelled()
    } catch {
      /* shown via mutation.error */
    }
  }

  return (
    <Modal title="Cancel reservation" open={Boolean(reservation)} onClose={onClose}>
      <p className="mb-4 text-sm text-slate-700">
        Cancel this reservation? A reason is required. Eligible statuses are Pending and Ready for
        pickup.
      </p>
      <form onSubmit={handleSubmit((v) => void onSubmit(v))} noValidate>
        <FormField
          label="Cancellation reason"
          htmlFor="cancellationReason"
          error={errors.cancellationReason?.message}
        >
          <textarea
            id="cancellationReason"
            className={inputClassName}
            rows={3}
            {...register('cancellationReason')}
          />
        </FormField>
        {mutation.error ? (
          <p className="mb-4 text-sm text-red-600" role="alert">
            {toApiError(mutation.error).message}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button type="button" className="rounded border px-4 py-2 text-sm" onClick={onClose}>
            Close
          </button>
          <button
            type="submit"
            disabled={mutation.isPending}
            className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
          >
            {mutation.isPending ? 'Cancelling…' : 'Confirm cancel'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function ExpirySweepModal({
  open,
  mutation,
  onClose,
}: {
  open: boolean
  mutation: ReturnType<typeof useExpirySweep>
  onClose: () => void
}) {
  const result = mutation.data

  return (
    <Modal title="Run expiry sweep" open={open} onClose={onClose}>
      <p className="mb-4 text-sm text-slate-700">
        This expires overdue Ready-for-pickup holds and may promote eligible waiters. It runs only
        when you confirm and does not run in the background.
      </p>
      {result ? (
        <dl className="mb-4 grid gap-2 rounded border border-slate-200 bg-slate-50 p-3 text-sm">
          <DetailRow label="Expired" value={String(result.expiredCount)} />
          <DetailRow label="Promoted" value={String(result.promotedCount)} />
          <DetailRow
            label="Processed at (UTC)"
            value={formatUtcDateTime(result.processedAtUtc)}
          />
        </dl>
      ) : null}
      {mutation.error ? (
        <p className="mb-4 text-sm text-red-600" role="alert">
          {toApiError(mutation.error).message}
        </p>
      ) : null}
      <div className="flex justify-end gap-2">
        <button type="button" className="rounded border px-4 py-2 text-sm" onClick={onClose}>
          Close
        </button>
        {!result ? (
          <button
            type="button"
            disabled={mutation.isPending}
            className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
            onClick={() => {
              mutation.reset()
              void mutation.mutateAsync().catch(() => {
                /* shown via mutation.error */
              })
            }}
          >
            {mutation.isPending ? 'Running…' : 'Confirm sweep'}
          </button>
        ) : null}
      </div>
    </Modal>
  )
}
