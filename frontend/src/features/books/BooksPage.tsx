import { useState } from 'react'
import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { Pagination } from '../../components/common/Pagination'
import { BookForm } from '../../components/forms/BookForm'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError, type ApiError } from '../../lib/api/errors'
import { bookCopyFormSchema, type BookFormValues, type BookCopyFormValues } from '../../lib/validation/schemas'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import type { BookDto } from '../../types/api'
import {
  useAddBookCopy,
  useBookCopies,
  useBooksList,
  useCreateBook,
  useDeleteBook,
  useUpdateBook,
} from './useBooks'

export function BooksPage() {
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [editBook, setEditBook] = useState<BookDto | null>(null)
  const [deleteTarget, setDeleteTarget] = useState<BookDto | null>(null)
  const [copiesBook, setCopiesBook] = useState<BookDto | null>(null)
  const [deleteError, setDeleteError] = useState<ApiError | null>(null)

  const listQuery = useBooksList({ page, pageSize: DEFAULT_PAGE_SIZE })
  const createMutation = useCreateBook()
  const updateMutation = useUpdateBook()
  const deleteMutation = useDeleteBook()

  const handleCreate = async (values: BookFormValues) => {
    createMutation.reset()
    try {
      await createMutation.mutateAsync({
        title: values.title,
        isbn: values.isbn,
        author: values.author,
        publicationYear: values.publicationYear ?? null,
      })
      setCreateOpen(false)
    } catch {
      /* mutation error surfaced in form */
    }
  }

  const handleUpdate = async (values: BookFormValues) => {
    if (!editBook) return
    updateMutation.reset()
    try {
      await updateMutation.mutateAsync({
        id: editBook.id,
        request: {
          title: values.title,
          isbn: values.isbn,
          author: values.author,
          publicationYear: values.publicationYear ?? null,
        },
      })
      setEditBook(null)
    } catch {
      /* mutation error surfaced in form */
    }
  }

  const handleDelete = async () => {
    if (!deleteTarget) return
    setDeleteError(null)
    deleteMutation.reset()
    try {
      await deleteMutation.mutateAsync(deleteTarget.id)
      setDeleteTarget(null)
    } catch (err) {
      setDeleteError(toApiError(err))
    }
  }

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">Manage the book catalog and physical copies.</p>
        <button
          type="button"
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700"
          onClick={() => {
            createMutation.reset()
            setCreateOpen(true)
          }}
        >
          Add book
        </button>
      </div>

      {listQuery.isLoading ? <LoadingBlock /> : null}
      {listQuery.isError ? (
        <ErrorBlock error={listQuery.error} onRetry={() => void listQuery.refetch()} />
      ) : null}

      {listQuery.data ? (
        <>
          {listQuery.data.items.length === 0 ? (
            <EmptyBlock message="No books yet. Create your first book." />
          ) : (
            <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
              <table className="min-w-full text-left text-sm">
                <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
                  <tr>
                    <th className="px-4 py-3 font-medium">Title</th>
                    <th className="px-4 py-3 font-medium">Author</th>
                    <th className="px-4 py-3 font-medium">ISBN</th>
                    <th className="px-4 py-3 font-medium">Year</th>
                    <th className="px-4 py-3 font-medium">Copies</th>
                    <th className="px-4 py-3 font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {listQuery.data.items.map((book) => (
                    <tr key={book.id} className="border-b border-slate-100 last:border-0">
                      <td className="px-4 py-3">{book.title}</td>
                      <td className="px-4 py-3">{book.author}</td>
                      <td className="px-4 py-3 font-mono text-xs">{book.isbn}</td>
                      <td className="px-4 py-3">{book.publicationYear ?? '—'}</td>
                      <td className="px-4 py-3">{book.copyCount}</td>
                      <td className="px-4 py-3">
                        <div className="flex flex-wrap gap-2">
                          <button
                            type="button"
                            className="text-slate-700 underline hover:text-slate-900"
                            onClick={() => setCopiesBook(book)}
                          >
                            Copies
                          </button>
                          <button
                            type="button"
                            className="text-slate-700 underline hover:text-slate-900"
                            onClick={() => {
                              updateMutation.reset()
                              setEditBook(book)
                            }}
                          >
                            Edit
                          </button>
                          <button
                            type="button"
                            className="text-red-700 underline hover:text-red-900"
                            onClick={() => {
                              setDeleteError(null)
                              setDeleteTarget(book)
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

      <Modal title="Add book" open={createOpen} onClose={() => setCreateOpen(false)}>
        <BookForm
          apiError={createMutation.error ? toApiError(createMutation.error) : null}
          isPending={createMutation.isPending}
          submitLabel="Create"
          onCancel={() => setCreateOpen(false)}
          onSubmit={(values) => void handleCreate(values)}
        />
      </Modal>

      <Modal title="Edit book" open={Boolean(editBook)} onClose={() => setEditBook(null)}>
        {editBook ? (
          <BookForm
            initial={editBook}
            apiError={updateMutation.error ? toApiError(updateMutation.error) : null}
            isPending={updateMutation.isPending}
            submitLabel="Save"
            onCancel={() => setEditBook(null)}
            onSubmit={(values) => void handleUpdate(values)}
          />
        ) : null}
      </Modal>

      <Modal title="Delete book" open={Boolean(deleteTarget)} onClose={() => setDeleteTarget(null)}>
        {deleteTarget ? (
          <div>
            <p className="mb-4 text-sm text-slate-700">
              Delete <strong>{deleteTarget.title}</strong>? Books with loan history cannot be deleted.
            </p>
            {deleteError ? (
              <p className="mb-4 text-sm text-red-600" role="alert">
                {deleteError.message}
              </p>
            ) : null}
            <div className="flex justify-end gap-2">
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
                onClick={() => void handleDelete()}
              >
                {deleteMutation.isPending ? 'Deleting…' : 'Delete'}
              </button>
            </div>
          </div>
        ) : null}
      </Modal>

      <BookCopiesModal book={copiesBook} onClose={() => setCopiesBook(null)} />
    </div>
  )
}

function BookCopiesModal({
  book,
  onClose,
}: {
  book: BookDto | null
  onClose: () => void
}) {
  const copiesQuery = useBookCopies(book?.id ?? null)
  const addMutation = useAddBookCopy()
  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<BookCopyFormValues>({
    resolver: zodResolver(bookCopyFormSchema),
    defaultValues: { barcode: '' },
  })

  const onAdd = async (values: BookCopyFormValues) => {
    if (!book) return
    addMutation.reset()
    try {
      await addMutation.mutateAsync({ bookId: book.id, request: values })
      reset()
    } catch {
      /* shown via mutation.error */
    }
  }

  return (
    <Modal title={book ? `Copies — ${book.title}` : 'Copies'} open={Boolean(book)} onClose={onClose}>
      {book ? (
        <>
          {copiesQuery.isLoading ? <LoadingBlock label="Loading copies…" /> : null}
          {copiesQuery.isError ? (
            <ErrorBlock error={copiesQuery.error} onRetry={() => void copiesQuery.refetch()} />
          ) : null}
          {copiesQuery.data ? (
            copiesQuery.data.length === 0 ? (
              <EmptyBlock message="No copies for this book yet." />
            ) : (
              <ul className="mb-4 divide-y divide-slate-100 rounded border border-slate-200">
                {copiesQuery.data.map((copy) => (
                  <li key={copy.id} className="px-3 py-2 font-mono text-sm">
                    {copy.barcode}
                  </li>
                ))}
              </ul>
            )
          ) : null}
          <form onSubmit={handleSubmit((v) => void onAdd(v))} className="border-t border-slate-200 pt-4">
            <FormField label="New copy barcode" htmlFor="barcode" error={errors.barcode?.message}>
              <input id="barcode" className={inputClassName} {...register('barcode')} />
            </FormField>
            {addMutation.error ? (
              <p className="mb-2 text-sm text-red-600">{toApiError(addMutation.error).message}</p>
            ) : null}
            <button
              type="submit"
              disabled={addMutation.isPending}
              className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
            >
              {addMutation.isPending ? 'Adding…' : 'Add copy'}
            </button>
          </form>
        </>
      ) : null}
    </Modal>
  )
}