import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { Pagination } from '../../components/common/Pagination'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError, getValidationErrors, type ApiError } from '../../lib/api/errors'
import {
  publisherFormSchema,
  type PublisherFormValues,
} from '../../lib/validation/catalogSchemas'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import type { PublisherDto } from '../../types/api'
import {
  useCreatePublisher,
  useDeletePublisher,
  usePublishersList,
  useUpdatePublisher,
} from './usePublishers'

export function PublishersPage() {
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [editPublisher, setEditPublisher] = useState<PublisherDto | null>(null)
  const [deleteTarget, setDeleteTarget] = useState<PublisherDto | null>(null)
  const [deleteError, setDeleteError] = useState<ApiError | null>(null)

  const listQuery = usePublishersList({ page, pageSize: DEFAULT_PAGE_SIZE })
  const createMutation = useCreatePublisher()
  const updateMutation = useUpdatePublisher()
  const deleteMutation = useDeletePublisher()

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">
          Publishers referenced by books cannot be deleted until those references are removed.
        </p>
        <button
          type="button"
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700"
          onClick={() => {
            createMutation.reset()
            setCreateOpen(true)
          }}
        >
          Add publisher
        </button>
      </div>

      {listQuery.isLoading ? <LoadingBlock /> : null}
      {listQuery.isError ? (
        <ErrorBlock error={listQuery.error} onRetry={() => void listQuery.refetch()} />
      ) : null}

      {listQuery.data ? (
        <>
          {listQuery.data.items.length === 0 ? (
            <EmptyBlock message="No publishers yet." />
          ) : (
            <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
              <table className="min-w-full text-left text-sm">
                <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
                  <tr>
                    <th className="px-4 py-3 font-medium">Name</th>
                    <th className="px-4 py-3 font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {listQuery.data.items.map((publisher) => (
                    <tr key={publisher.id} className="border-b border-slate-100 last:border-0">
                      <td className="px-4 py-3">{publisher.name}</td>
                      <td className="px-4 py-3">
                        <div className="flex flex-wrap gap-2">
                          <button
                            type="button"
                            className="text-slate-700 underline hover:text-slate-900"
                            onClick={() => {
                              updateMutation.reset()
                              setEditPublisher(publisher)
                            }}
                          >
                            Edit
                          </button>
                          <button
                            type="button"
                            className="text-red-700 underline hover:text-red-900"
                            onClick={() => {
                              setDeleteError(null)
                              setDeleteTarget(publisher)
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

      <PublisherFormModal
        title="Add publisher"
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
            /* */
          }
        }}
      />

      <PublisherFormModal
        title="Edit publisher"
        open={Boolean(editPublisher)}
        initial={editPublisher}
        submitLabel="Save"
        onClose={() => setEditPublisher(null)}
        isPending={updateMutation.isPending}
        apiError={updateMutation.error ? toApiError(updateMutation.error) : null}
        onSubmit={async (values) => {
          if (!editPublisher) return
          try {
            await updateMutation.mutateAsync({ id: editPublisher.id, request: values })
            setEditPublisher(null)
          } catch {
            /* */
          }
        }}
      />

      <Modal
        title="Delete publisher"
        open={Boolean(deleteTarget)}
        onClose={() => setDeleteTarget(null)}
      >
        <p className="text-sm text-slate-700">
          Delete <strong>{deleteTarget?.name}</strong>? Books that reference this publisher must
          be updated first.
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
            className="rounded bg-red-700 px-4 py-2 text-sm text-white disabled:opacity-50"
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

function PublisherFormModal({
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
  onSubmit: (values: PublisherFormValues) => void | Promise<void>
  submitLabel: string
  isPending: boolean
  apiError: ApiError | null
  initial?: PublisherDto | null
}) {
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
    reset,
  } = useForm<PublisherFormValues>({
    resolver: zodResolver(publisherFormSchema),
    values: { name: initial?.name ?? '' },
  })

  useEffect(() => {
    if (!apiError?.problem) return
    const fieldErrors = getValidationErrors(apiError.problem)
    for (const [field, message] of Object.entries(fieldErrors)) {
      if (field === 'name') setError('name', { message })
    }
  }, [apiError, setError])

  return (
    <Modal title={title} open={open} onClose={onClose}>
      <form
        onSubmit={handleSubmit(async (values) => {
          await onSubmit(values)
          reset()
        })}
        noValidate
      >
        <FormField label="Name" htmlFor="name" error={errors.name?.message}>
          <input id="name" className={inputClassName} {...register('name')} />
        </FormField>
        {apiError?.message ? (
          <p className="mb-4 text-sm text-red-600" role="alert">
            {apiError.message}
          </p>
        ) : null}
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