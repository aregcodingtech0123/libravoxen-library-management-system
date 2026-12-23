import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { Pagination } from '../../components/common/Pagination'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError, getValidationErrors, type ApiError } from '../../lib/api/errors'
import {
  createSystemAccountFormSchema,
  type CreateSystemAccountFormValues,
} from '../../lib/validation/authSchemas'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import { ROLES, type SystemAccount } from '../../types/auth'
import {
  useCreateLibrarianAccount,
  useDeactivateSystemAccount,
  useSystemAccountsList,
} from './useUsers'

function StatusBadge({ active }: { active: boolean }) {
  return (
    <span
      className={[
        'inline-flex rounded px-2 py-0.5 text-xs font-medium',
        active ? 'bg-green-100 text-green-800' : 'bg-slate-200 text-slate-700',
      ].join(' ')}
    >
      {active ? 'Active' : 'Inactive'}
    </span>
  )
}

function canDeactivate(account: SystemAccount): boolean {
  return account.role === ROLES.LIBRARIAN && account.isActive
}

export function UsersPage() {
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [deactivateTarget, setDeactivateTarget] = useState<SystemAccount | null>(null)
  const [deactivateError, setDeactivateError] = useState<ApiError | null>(null)
  const [createApiError, setCreateApiError] = useState<ApiError | null>(null)

  const listQuery = useSystemAccountsList({ page, pageSize: DEFAULT_PAGE_SIZE })
  const createMutation = useCreateLibrarianAccount()
  const deactivateMutation = useDeactivateSystemAccount()

  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<CreateSystemAccountFormValues>({
    resolver: zodResolver(createSystemAccountFormSchema),
    defaultValues: { displayName: '', email: '', password: '' },
  })

  const onCreate = async (values: CreateSystemAccountFormValues) => {
    setCreateApiError(null)
    createMutation.reset()
    try {
      await createMutation.mutateAsync(values)
      reset()
      setCreateOpen(false)
    } catch (err) {
      const apiError = toApiError(err)
      setCreateApiError(apiError)
      const fieldErrors = getValidationErrors(apiError.problem)
      for (const [field, message] of Object.entries(fieldErrors)) {
        if (field in values) {
          setError(field as keyof CreateSystemAccountFormValues, { message })
        }
      }
    }
  }

  const onDeactivate = async () => {
    if (!deactivateTarget) return
    setDeactivateError(null)
    deactivateMutation.reset()
    try {
      await deactivateMutation.mutateAsync(deactivateTarget.id)
      setDeactivateTarget(null)
    } catch (err) {
      setDeactivateError(toApiError(err))
    }
  }

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">
          Manage librarian staff accounts. Deactivation revokes any active session immediately.
        </p>
        <button
          type="button"
          className="rounded bg-slate-900 px-3 py-2 text-sm font-medium text-white hover:bg-slate-800"
          onClick={() => {
            setCreateApiError(null)
            reset()
            setCreateOpen(true)
          }}
        >
          Create librarian
        </button>
      </div>

      {listQuery.isLoading && <LoadingBlock />}
      {listQuery.isError && (
        <ErrorBlock error={listQuery.error} onRetry={() => void listQuery.refetch()} />
      )}
      {listQuery.isSuccess && listQuery.data.items.length === 0 && (
        <EmptyBlock message="No staff accounts found." />
      )}

      {listQuery.isSuccess && listQuery.data.items.length > 0 && (
        <>
          <div className="overflow-x-auto rounded-lg border border-slate-200">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-slate-600">
                <tr>
                  <th className="px-4 py-2 font-medium">Name</th>
                  <th className="px-4 py-2 font-medium">Email</th>
                  <th className="px-4 py-2 font-medium">Role</th>
                  <th className="px-4 py-2 font-medium">Status</th>
                  <th className="px-4 py-2 font-medium">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 bg-white">
                {listQuery.data.items.map((account) => (
                  <tr key={account.id}>
                    <td className="px-4 py-2">{account.displayName}</td>
                    <td className="px-4 py-2">{account.email}</td>
                    <td className="px-4 py-2">{account.role}</td>
                    <td className="px-4 py-2">
                      <StatusBadge active={account.isActive} />
                    </td>
                    <td className="px-4 py-2">
                      {canDeactivate(account) ? (
                        <button
                          type="button"
                          className="text-sm text-red-700 hover:underline"
                          onClick={() => {
                            setDeactivateError(null)
                            setDeactivateTarget(account)
                          }}
                        >
                          Deactivate
                        </button>
                      ) : (
                        <span className="text-slate-400">—</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination
            page={listQuery.data.page}
            totalPages={listQuery.data.totalPages}
            totalCount={listQuery.data.totalCount}
            onPageChange={setPage}
          />
        </>
      )}

      <Modal open={createOpen} title="Create librarian account" onClose={() => setCreateOpen(false)}>
        <form className="space-y-2" onSubmit={handleSubmit(onCreate)} noValidate>
          <FormField label="Display name" htmlFor="staff-display-name" error={errors.displayName?.message}>
            <input id="staff-display-name" className={inputClassName} {...register('displayName')} />
          </FormField>
          <FormField label="Email" htmlFor="staff-email" error={errors.email?.message}>
            <input id="staff-email" type="email" autoComplete="off" className={inputClassName} {...register('email')} />
          </FormField>
          <FormField label="Initial password" htmlFor="staff-password" error={errors.password?.message}>
            <input
              id="staff-password"
              type="password"
              autoComplete="new-password"
              className={inputClassName}
              {...register('password')}
            />
          </FormField>
          {createApiError && (
            <p className="text-sm text-red-700" role="alert">
              {createApiError.message}
            </p>
          )}
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" className="rounded border px-3 py-2 text-sm" onClick={() => setCreateOpen(false)}>
              Cancel
            </button>
            <button
              type="submit"
              disabled={createMutation.isPending}
              className="rounded bg-slate-900 px-3 py-2 text-sm text-white disabled:opacity-60"
            >
              {createMutation.isPending ? 'Creating…' : 'Create'}
            </button>
          </div>
        </form>
      </Modal>

      <Modal
        open={deactivateTarget !== null}
        title="Deactivate librarian"
        onClose={() => setDeactivateTarget(null)}
      >
        <p className="text-sm text-slate-600">
          Deactivate <strong>{deactivateTarget?.displayName}</strong>? They will not be able to sign
          in, and any existing session will be revoked.
        </p>
        {deactivateError && (
          <p className="mt-2 text-sm text-red-700" role="alert">
            {deactivateError.message}
          </p>
        )}
        <div className="mt-4 flex justify-end gap-2">
          <button type="button" className="rounded border px-3 py-2 text-sm" onClick={() => setDeactivateTarget(null)}>
            Cancel
          </button>
          <button
            type="button"
            disabled={deactivateMutation.isPending}
            className="rounded bg-red-700 px-3 py-2 text-sm text-white disabled:opacity-60"
            onClick={() => void onDeactivate()}
          >
            {deactivateMutation.isPending ? 'Deactivating…' : 'Deactivate'}
          </button>
        </div>
      </Modal>
    </div>
  )
}