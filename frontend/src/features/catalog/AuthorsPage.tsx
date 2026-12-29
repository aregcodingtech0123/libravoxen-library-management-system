import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { Pagination } from '../../components/common/Pagination'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError, getValidationErrors, type ApiError } from '../../lib/api/errors'
import {
  authorFormSchema,
  type AuthorFormValues,
} from '../../lib/validation/catalogSchemas'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import type { AuthorDto } from '../../types/api'
import {
  useAuthorsList,
  useCreateAuthor,
  useDeleteAuthor,
  useUpdateAuthor,
} from './useAuthors'

export function AuthorsPage() {
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [editAuthor, setEditAuthor] = useState<AuthorDto | null>(null)
  const [deleteTarget, setDeleteTarget] = useState<AuthorDto | null>(null)
  const [deleteError, setDeleteError] = useState<ApiError | null>(null)

  const listQuery = useAuthorsList({ page, pageSize: DEFAULT_PAGE_SIZE })
  const createMutation = useCreateAuthor()
  const updateMutation = useUpdateAuthor()
  const deleteMutation = useDeleteAuthor()

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">
          Catalog authors. Names are normalized on the server for uniqueness.
        </p>
        <button
          type="button"
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700"
          onClick={() => {
            createMutation.reset()
            setCreateOpen(true)
          }}
        >
          Add author
        </button>
      </div>

      {listQuery.isLoading ? <LoadingBlock /> : null}
      {listQuery.isError ? (
        <ErrorBlock error={listQuery.error} onRetry={() => void listQuery.refetch()} />
      ) : null}

      {listQuery.data ? (
        <>
          {listQuery.data.items.length === 0 ? (
            <EmptyBlock message="No authors yet." />
          ) : (
            <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
              <table className="min-w-full text-left text-sm">
                <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
                  <tr>
                    <th className="px-4 py-3 font-medium">Display name</th>
                    <th className="px-4 py-3 font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {listQuery.data.items.map((author) => (
                    <tr key={author.id} className="border-b border-slate-100 last:border-0">
                      <td className="px-4 py-3">{author.displayName}</td>
                      <td className="px-4 py-3">
                        <div className="flex flex-wrap gap-2">
                          <button
                            type="button"
                            className="text-slate-700 underline hover:text-slate-900"
                            onClick={() => {
                              updateMutation.reset()
                              setEditAuthor(author)
                            }}
                          >
                            Edit
                          </button>
                          <button
                            type="button"
                            className="text-red-700 underline hover:text-red-900"
                            onClick={() => {
                              setDeleteError(null)
                              setDeleteTarget(author)
                            }}
                          >
                            Delete
                          </button>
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

      <AuthorFormModal
        title="Add author"
        open={createOpen}
        submitLabel="Create"
        onClose={() => setCreateOpen(false)}
        isPending={createMutation.isPending}
        apiError={createMutation.error ? toApiError(createMutation.error) : null}
        onSubmit={async (values) => {
          try {
            await createMutation.mutateAsync(values)
            setCreateOpen(false)
          } catch {
            /* shown in form */
          }
        }}
      />

      <AuthorFormModal
        title="Edit author"
        open={Boolean(editAuthor)}
        initial={editAuthor}
        submitLabel="Save"
        onClose={() => setEditAuthor(null)}
        isPending={updateMutation.isPending}
        apiError={updateMutation.error ? toApiError(updateMutation.error) : null}
        onSubmit={async (values) => {
          if (!editAuthor) return
          try {
            await updateMutation.mutateAsync({ id: editAuthor.id, request: values })
            setEditAuthor(null)
          } catch {
            /* shown in form */
          }
        }}
      />

      <Modal
        title="Delete author"
        open={Boolean(deleteTarget)}
        onClose={() => setDeleteTarget(null)}
      >
        <p className="text-sm text-slate-700">
          Delete <strong>{deleteTarget?.displayName}</strong>? This fails if any book still
          references the author.
        </p>
        {deleteError ? (
          <p className="mt-2 text-sm text-red-600" role="alert">
            {deleteError.message}
          </p>
        ) : null}
        <div className="mt-4 flex justify-end gap-2">
          <button
            type="button"
            className="rounded border border-slate-300 px-4 py-2 text-sm"
            onClick={() => setDeleteTarget(null)}
          >
            Cancel
          </button>
          <button
            type="button"
            disabled={deleteMutation.isPending}
            className="rounded bg-red-700 px-4 py-2 text-sm text-white hover:bg-red-800 disabled:opacity-50"
            onClick={() => {
              if (!deleteTarget) return
              void (async () => {
                setDeleteError(null)
                deleteMutation.reset()
                try {
                  await deleteMutation.mutateAsync(deleteTarget.id)
                  setDeleteTarget(null)
                } catch (err) {
                  setDeleteError(toApiError(err))
                }
              })()
            }}
          >
            Delete
          </button>
        </div>
      </Modal>
    </div>
  )
}

function AuthorFormModal({
  title,
  open,
  onClose,
  onSubmit,
  submitLabel,
  isPending,
  apiError,
  initial,
}: {
  title: string
  open: boolean
  onClose: () => void
  onSubmit: (values: AuthorFormValues) => void | Promise<void>
  submitLabel: string
  isPending: boolean
  apiError: ApiError | null
  initial?: AuthorDto | null
}) {
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
    reset,
  } = useForm<AuthorFormValues>({
    resolver: zodResolver(authorFormSchema),
    values: { displayName: initial?.displayName ?? '' },
  })

  return (
    <Modal title={title} open={open} onClose={onClose}>
      <form
        onSubmit={handleSubmit(async (values) => {
          await onSubmit(values)
          reset()
        })}
        noValidate
      >
        <FormField label="Display name" htmlFor="displayName" error={errors.displayName?.message}>
          <input id="displayName" className={inputClassName} {...register('displayName')} />
        </FormField>
        <AuthorApiErrors apiError={apiError} setError={setError} />
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className="rounded border border-slate-300 px-4 py-2 text-sm"
            onClick={onClose}
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={isPending}
            className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
          >
            {isPending ? 'Saving…' : submitLabel}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function AuthorApiErrors({
  apiError,
  setError,
}: {
  apiError: ApiError | null
  setError: (name: 'displayName', error: { message: string }) => void
}) {
  useEffect(() => {
    if (!apiError?.problem) return
    const fieldErrors = getValidationErrors(apiError.problem)
    for (const [field, message] of Object.entries(fieldErrors)) {
      if (field === 'displayName') setError('displayName', { message })
    }
  }, [apiError, setError])

  if (!apiError?.message) return null
  return (
    <p className="mb-4 text-sm text-red-600" role="alert">
      {apiError.message}
    </p>
  )
}