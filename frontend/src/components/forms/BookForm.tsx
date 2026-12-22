import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { type ApiError, getValidationErrors } from '../../lib/api/errors'
import { bookFormSchema, type BookFormValues } from '../../lib/validation/schemas'
import type { BookDto } from '../../types/api'
import { FormField, inputClassName } from './FormField'

interface BookFormProps {
  initial?: BookDto | null
  apiError?: ApiError | null
  isPending: boolean
  onSubmit: (values: BookFormValues) => void
  onCancel: () => void
  submitLabel: string
}

export function BookForm({
  initial,
  apiError,
  isPending,
  onSubmit,
  onCancel,
  submitLabel,
}: BookFormProps) {
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<BookFormValues>({
    resolver: zodResolver(bookFormSchema),
    defaultValues: {
      title: initial?.title ?? '',
      isbn: initial?.isbn ?? '',
      author: initial?.author ?? '',
      publicationYear: initial?.publicationYear ?? null,
    },
  })

  useEffect(() => {
    if (!apiError?.problem) return
    const fieldErrors = getValidationErrors(apiError.problem)
    for (const [field, message] of Object.entries(fieldErrors)) {
      if (field === '_form') continue
      setError(field as keyof BookFormValues, { message })
    }
  }, [apiError, setError])

  const formLevelError = apiError?.problem
    ? getValidationErrors(apiError.problem)._form
    : undefined

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate>
      <FormField label="Title" htmlFor="title" error={errors.title?.message}>
        <input id="title" className={inputClassName} {...register('title')} />
      </FormField>
      <FormField label="ISBN" htmlFor="isbn" error={errors.isbn?.message}>
        <input id="isbn" className={inputClassName} {...register('isbn')} />
      </FormField>
      <FormField label="Author" htmlFor="author" error={errors.author?.message}>
        <input id="author" className={inputClassName} {...register('author')} />
      </FormField>
      <FormField
        label="Publication year"
        htmlFor="publicationYear"
        error={errors.publicationYear?.message}
      >
        <input
          id="publicationYear"
          type="number"
          className={inputClassName}
          {...register('publicationYear', {
            setValueAs: (v: string) => (v === '' ? null : Number(v)),
          })}
        />
      </FormField>
      {formLevelError || apiError?.message ? (
        <p className="mb-4 text-sm text-red-600" role="alert">
          {formLevelError ?? apiError?.message}
        </p>
      ) : null}
      <div className="flex justify-end gap-2">
        <button
          type="button"
          className="rounded border border-slate-300 px-4 py-2 text-sm hover:bg-slate-50"
          onClick={onCancel}
        >
          Cancel
        </button>
        <button
          type="submit"
          disabled={isPending}
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700 disabled:opacity-50"
        >
          {isPending ? 'Saving…' : submitLabel}
        </button>
      </div>
    </form>
  )
}