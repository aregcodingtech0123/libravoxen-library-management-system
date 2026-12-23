import { useState } from 'react'
import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { Pagination } from '../../components/common/Pagination'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError } from '../../lib/api/errors'
import { formatUtcDate } from '../../lib/utils/format'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import { checkoutFormSchema, type CheckoutFormValues } from '../../lib/validation/schemas'
import type { LoanListParams } from '../../types/api'
import { useCheckoutOptions } from './useCheckoutOptions'
import { useCheckoutLoan, useLoansList, useReturnLoan } from './useLoans'

export function LoansPage() {
  const [page, setPage] = useState(1)
  const [memberIdDraft, setMemberIdDraft] = useState('')
  const [bookCopyIdDraft, setBookCopyIdDraft] = useState('')
  const [memberIdFilter, setMemberIdFilter] = useState('')
  const [bookCopyIdFilter, setBookCopyIdFilter] = useState('')
  const [activeOnly, setActiveOnly] = useState<boolean | undefined>(undefined)
  const [overdueOnly, setOverdueOnly] = useState(false)
  const [checkoutOpen, setCheckoutOpen] = useState(false)
  const [returnConfirmId, setReturnConfirmId] = useState<string | null>(null)

  const params: LoanListParams = {
    page,
    pageSize: DEFAULT_PAGE_SIZE,
    memberId: memberIdFilter.trim() || undefined,
    bookCopyId: bookCopyIdFilter.trim() || undefined,
    activeOnly: overdueOnly ? undefined : activeOnly,
    overdueOnly: overdueOnly || undefined,
  }

  const listQuery = useLoansList(params)
  const checkoutMutation = useCheckoutLoan()
  const returnMutation = useReturnLoan()

  const applyFilters = () => {
    setMemberIdFilter(memberIdDraft.trim())
    setBookCopyIdFilter(bookCopyIdDraft.trim())
    setPage(1)
  }

  const onOverdueOnlyChange = (checked: boolean) => {
    setOverdueOnly(checked)
    if (checked) {
      setActiveOnly(undefined)
    }
    setPage(1)
  }

  const onActiveOnlyChange = (value: 'all' | 'active' | 'returned') => {
    if (overdueOnly) setOverdueOnly(false)
    setActiveOnly(value === 'all' ? undefined : value === 'active')
    setPage(1)
  }

  const hasActiveFilters =
    Boolean(memberIdFilter.trim() || bookCopyIdFilter.trim()) ||
    activeOnly !== undefined ||
    overdueOnly

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">Checkout, return, and browse loan history.</p>
        <button
          type="button"
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700"
          onClick={() => {
            checkoutMutation.reset()
            setCheckoutOpen(true)
          }}
        >
          Check out
        </button>
      </div>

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
        <FormField label="Book copy ID" htmlFor="filter-copy">
          <input
            id="filter-copy"
            className={inputClassName}
            value={bookCopyIdDraft}
            onChange={(e) => setBookCopyIdDraft(e.target.value)}
            placeholder="UUID"
          />
        </FormField>
        <div>
          <span className="mb-1 block text-sm font-medium text-slate-700">Active status</span>
          <select
            className={inputClassName}
            value={
              activeOnly === undefined ? 'all' : activeOnly ? 'active' : 'returned'
            }
            onChange={(e) =>
              onActiveOnlyChange(e.target.value as 'all' | 'active' | 'returned')
            }
            disabled={overdueOnly}
          >
            <option value="all">All</option>
            <option value="active">Active only</option>
            <option value="returned">Returned only</option>
          </select>
        </div>
        <div className="flex items-end gap-2">
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={overdueOnly}
              onChange={(e) => onOverdueOnlyChange(e.target.checked)}
            />
            Overdue only
          </label>
          <button
            type="button"
            className="rounded border border-slate-300 px-3 py-2 text-sm hover:bg-slate-50"
            onClick={applyFilters}
          >
            Apply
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
              title={hasActiveFilters ? 'No matching loans' : 'No loans yet'}
              message={
                hasActiveFilters
                  ? 'Try adjusting or clearing your filters.'
                  : 'Check out a book to create the first loan record.'
              }
            />
          ) : (
            <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
              <table className="min-w-full text-left text-sm">
                <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
                  <tr>
                    <th className="px-4 py-3 font-medium">Book</th>
                    <th className="px-4 py-3 font-medium">Barcode</th>
                    <th className="px-4 py-3 font-medium">Member ID</th>
                    <th className="px-4 py-3 font-medium">Checked out</th>
                    <th className="px-4 py-3 font-medium">Due</th>
                    <th className="px-4 py-3 font-medium">Returned</th>
                    <th className="px-4 py-3 font-medium">Status</th>
                    <th className="px-4 py-3 font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {listQuery.data.items.map((loan) => (
                    <tr key={loan.id} className="border-b border-slate-100 last:border-0">
                      <td className="px-4 py-3">{loan.bookTitle}</td>
                      <td className="px-4 py-3 font-mono text-xs">{loan.barcode}</td>
                      <td className="px-4 py-3 font-mono text-xs">{loan.memberId}</td>
                      <td className="px-4 py-3">{formatUtcDate(loan.checkedOutAtUtc)}</td>
                      <td className="px-4 py-3">{formatUtcDate(loan.dueAtUtc)}</td>
                      <td className="px-4 py-3">
                        {loan.returnedAtUtc ? formatUtcDate(loan.returnedAtUtc) : '—'}
                      </td>
                      <td className="px-4 py-3">
                        <LoanStatus loan={loan} />
                      </td>
                      <td className="px-4 py-3">
                        {loan.isActive ? (
                          <button
                            type="button"
                            className="text-slate-700 underline hover:text-slate-900"
                            onClick={() => setReturnConfirmId(loan.id)}
                          >
                            Return
                          </button>
                        ) : (
                          '—'
                        )}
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

      <CheckoutModal
        open={checkoutOpen}
        onClose={() => setCheckoutOpen(false)}
        mutation={checkoutMutation}
      />

      <Modal title="Return loan" open={Boolean(returnConfirmId)} onClose={() => setReturnConfirmId(null)}>
        <p className="mb-4 text-sm text-slate-700">Mark this loan as returned?</p>
        {returnMutation.error ? (
          <p className="mb-4 text-sm text-red-600">{toApiError(returnMutation.error).message}</p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className="rounded border border-slate-300 px-4 py-2 text-sm"
            onClick={() => setReturnConfirmId(null)}
          >
            Cancel
          </button>
          <button
            type="button"
            disabled={returnMutation.isPending}
            className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
            onClick={() => {
              if (!returnConfirmId) return
              returnMutation.reset()
              void returnMutation.mutateAsync(returnConfirmId).then(() => setReturnConfirmId(null))
            }}
          >
            {returnMutation.isPending ? 'Returning…' : 'Confirm return'}
          </button>
        </div>
      </Modal>
    </div>
  )
}

function LoanStatus({ loan }: { loan: { isActive: boolean; isOverdue: boolean } }) {
  if (!loan.isActive) {
    return <span className="text-slate-600">Returned</span>
  }
  if (loan.isOverdue) {
    return <span className="font-medium text-red-700">Active · Overdue</span>
  }
  return <span className="text-green-700">Active</span>
}

function CheckoutModal({
  open,
  onClose,
  mutation,
}: {
  open: boolean
  onClose: () => void
  mutation: ReturnType<typeof useCheckoutLoan>
}) {
  const options = useCheckoutOptions()
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<CheckoutFormValues>({
    resolver: zodResolver(checkoutFormSchema),
  })

  const onSubmit = async (values: CheckoutFormValues) => {
    mutation.reset()
    try {
      await mutation.mutateAsync(values)
      onClose()
    } catch {
      /* shown via mutation.error */
    }
  }

  return (
    <Modal title="Check out book copy" open={open} onClose={onClose}>
      {options.isLoading ? <LoadingBlock label="Loading members and copies…" /> : null}
      {options.isError ? <ErrorBlock error={options.error} /> : null}
      {!options.isLoading && !options.isError ? (
        <form onSubmit={handleSubmit((v) => void onSubmit(v))} noValidate>
          <FormField label="Member" htmlFor="memberId" error={errors.memberId?.message}>
            <select id="memberId" className={inputClassName} defaultValue="" {...register('memberId')}>
              <option value="" disabled>
                Select member
              </option>
              {options.members.map((m) => (
                <option key={m.id} value={m.id}>
                  {m.memberNumber} — {m.firstName} {m.lastName}
                </option>
              ))}
            </select>
          </FormField>
          <FormField label="Book copy" htmlFor="bookCopyId" error={errors.bookCopyId?.message}>
            <select
              id="bookCopyId"
              className={inputClassName}
              defaultValue=""
              {...register('bookCopyId')}
            >
              <option value="" disabled>
                Select copy
              </option>
              {options.availableCopies.map((c) => (
                <option key={c.bookCopyId} value={c.bookCopyId}>
                  {c.bookTitle} — {c.barcode}
                </option>
              ))}
            </select>
          </FormField>
          {options.allCopiesLoaded && options.availableCopies.length === 0 ? (
            <p className="mb-4 text-sm text-amber-800">
              No available copies were found. Copies on active loans are excluded based on loan data.
            </p>
          ) : null}
          {mutation.error ? (
            <p className="mb-4 text-sm text-red-600">{toApiError(mutation.error).message}</p>
          ) : null}
          <div className="flex justify-end gap-2">
            <button type="button" className="rounded border px-4 py-2 text-sm" onClick={onClose}>
              Cancel
            </button>
            <button
              type="submit"
              disabled={mutation.isPending}
              className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
            >
              {mutation.isPending ? 'Checking out…' : 'Check out'}
            </button>
          </div>
        </form>
      ) : null}
    </Modal>
  )
}