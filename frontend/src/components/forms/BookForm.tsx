import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useMemo } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import {
  useAuthorOptions,
  useCategoryOptions,
  useLanguageOptions,
  usePublisherOptions,
} from '../../features/catalog/useCatalogOptions'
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

function sortedAuthorIds(book: BookDto | null | undefined): string[] {
  if (!book?.authors?.length) return []
  return [...book.authors].sort((a, b) => a.authorOrder - b.authorOrder).map((a) => a.id)
}

export function BookForm({
  initial,
  apiError,
  isPending,
  onSubmit,
  onCancel,
  submitLabel,
}: BookFormProps) {
  const authorsQuery = useAuthorOptions()
  const publishersQuery = usePublisherOptions()
  const categoriesQuery = useCategoryOptions()
  const languagesQuery = useLanguageOptions()

  const defaultLanguageId = useMemo(() => {
    const langs = languagesQuery.data ?? []
    return langs.find((l) => l.isoCode === 'und')?.id ?? langs[0]?.id ?? ''
  }, [languagesQuery.data])

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    getValues,
    control,
    formState: { errors },
  } = useForm<BookFormValues>({
    resolver: zodResolver(bookFormSchema),
    defaultValues: {
      title: initial?.title ?? '',
      isbn: initial?.isbn ?? '',
      publicationYear: initial?.publicationYear ?? null,
      publisherId: initial?.publisherId ?? null,
      languageId: initial?.languageId ?? defaultLanguageId,
      authorIds: sortedAuthorIds(initial),
      categoryIds: initial?.categories?.map((c) => c.id) ?? [],
      bibliographicIncomplete: initial?.bibliographicIncomplete ?? false,
    },
  })

  useEffect(() => {
    if (initial) return
    if (defaultLanguageId && !getValues('languageId')) {
      setValue('languageId', defaultLanguageId)
    }
  }, [defaultLanguageId, initial, setValue, getValues])

  useEffect(() => {
    if (!apiError?.problem) return
    const fieldErrors = getValidationErrors(apiError.problem)
    for (const [field, message] of Object.entries(fieldErrors)) {
      if (field === '_form') continue
      setError(field as keyof BookFormValues, { message })
    }
  }, [apiError, setError])

  const authorIds = useWatch({ control, name: 'authorIds' }) ?? []
  const categoryIds = useWatch({ control, name: 'categoryIds' }) ?? []
  const bibliographicIncomplete = useWatch({ control, name: 'bibliographicIncomplete' })
  const catalogLoading =
    authorsQuery.isLoading ||
    publishersQuery.isLoading ||
    categoriesQuery.isLoading ||
    languagesQuery.isLoading

  const authorOptions = authorsQuery.data?.items ?? []
  const publisherOptions = publishersQuery.data?.items ?? []
  const categoryOptions = (categoriesQuery.data?.items ?? []).filter((c) => c.isActive)

  const addAuthor = (id: string) => {
    if (!id || authorIds.includes(id)) return
    setValue('authorIds', [...authorIds, id], { shouldValidate: true })
  }

  const removeAuthorAt = (index: number) => {
    setValue(
      'authorIds',
      authorIds.filter((_, i) => i !== index),
      { shouldValidate: true },
    )
  }

  const moveAuthor = (index: number, direction: -1 | 1) => {
    const next = index + direction
    if (next < 0 || next >= authorIds.length) return
    const copy = [...authorIds]
    const temp = copy[index]
    copy[index] = copy[next]!
    copy[next] = temp!
    setValue('authorIds', copy, { shouldValidate: true })
  }

  const toggleCategory = (id: string) => {
    const current = getValues('categoryIds') ?? []
    if (current.includes(id)) {
      setValue(
        'categoryIds',
        current.filter((c) => c !== id),
        { shouldValidate: true },
      )
    } else {
      setValue('categoryIds', [...current, id], { shouldValidate: true })
    }
  }

  const formLevelError = apiError?.problem
    ? getValidationErrors(apiError.problem)._form
    : undefined

  const displayName = (id: string) => authorOptions.find((a) => a.id === id)?.displayName ?? id

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate>
      {catalogLoading ? (
        <p className="mb-3 text-sm text-slate-500">Loading catalog options…</p>
      ) : null}
      {initial?.requiresAuthorReview ? (
        <p className="mb-3 rounded border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
          This book is flagged for author review (legacy migration). Confirm or correct the author
          list before circulation decisions rely on it.
        </p>
      ) : null}
      <FormField label="Title" htmlFor="title" error={errors.title?.message}>
        <input id="title" className={inputClassName} {...register('title')} />
      </FormField>
      <FormField label="ISBN" htmlFor="isbn" error={errors.isbn?.message}>
        <input id="isbn" className={inputClassName} {...register('isbn')} />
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
      <FormField label="Language" htmlFor="languageId" error={errors.languageId?.message}>
        <select id="languageId" className={inputClassName} {...register('languageId')}>
          <option value="">Select language…</option>
          {(languagesQuery.data ?? []).map((lang) => (
            <option key={lang.id} value={lang.id}>
              {lang.displayName} ({lang.isoCode})
            </option>
          ))}
        </select>
      </FormField>
      <FormField label="Publisher (optional)" htmlFor="publisherId">
        <select
          id="publisherId"
          className={inputClassName}
          {...register('publisherId', {
            setValueAs: (v: string) => (v === '' ? null : v),
          })}
        >
          <option value="">None</option>
          {publisherOptions.map((p) => (
            <option key={p.id} value={p.id}>
              {p.name}
            </option>
          ))}
        </select>
      </FormField>
      <FormField label="Authors" htmlFor="authorIds" error={errors.authorIds?.message}>
        <div className="mb-2 flex gap-2">
          <select
            className={inputClassName}
            defaultValue=""
            onChange={(e) => {
              addAuthor(e.target.value)
              e.target.value = ''
            }}
            aria-label="Add author"
          >
            <option value="">Add author…</option>
            {authorOptions
              .filter((a) => !authorIds.includes(a.id))
              .map((a) => (
                <option key={a.id} value={a.id}>
                  {a.displayName}
                </option>
              ))}
          </select>
        </div>
        {authorIds.length === 0 ? (
          <p className="text-sm text-slate-500">No authors selected.</p>
        ) : (
          <ul className="space-y-1 rounded border border-slate-200 p-2">
            {authorIds.map((id, index) => (
              <li key={id} className="flex items-center justify-between gap-2 text-sm">
                <span>
                  {index === 0 ? (
                    <span className="mr-1 rounded bg-slate-200 px-1 text-xs">Primary</span>
                  ) : null}
                  {displayName(id)}
                </span>
                <span className="flex gap-1">
                  <button
                    type="button"
                    className="text-xs underline"
                    disabled={index === 0}
                    onClick={() => moveAuthor(index, -1)}
                  >
                    Up
                  </button>
                  <button
                    type="button"
                    className="text-xs underline"
                    disabled={index === authorIds.length - 1}
                    onClick={() => moveAuthor(index, 1)}
                  >
                    Down
                  </button>
                  <button
                    type="button"
                    className="text-xs text-red-700 underline"
                    onClick={() => removeAuthorAt(index)}
                  >
                    Remove
                  </button>
                </span>
              </li>
            ))}
          </ul>
        )}
      </FormField>
      <FormField label="Categories" htmlFor="categoryIds">
        <div className="max-h-36 space-y-1 overflow-y-auto rounded border border-slate-200 p-2">
          {categoryOptions.length === 0 ? (
            <p className="text-sm text-slate-500">No active categories.</p>
          ) : (
            categoryOptions.map((c) => (
              <label key={c.id} className="flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={categoryIds.includes(c.id)}
                  onChange={() => toggleCategory(c.id)}
                />
                {c.name}
              </label>
            ))
          )}
        </div>
      </FormField>
      <label className="mb-4 flex items-center gap-2 text-sm">
        <input type="checkbox" {...register('bibliographicIncomplete')} />
        Acknowledge incomplete bibliographic data (no authors required)
      </label>
      {bibliographicIncomplete ? (
        <p className="mb-4 text-xs text-amber-800">
          Incomplete bibliography is recorded on the book; zero authors is allowed only with this
          flag.
        </p>
      ) : null}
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
          disabled={isPending || catalogLoading}
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700 disabled:opacity-50"
        >
          {isPending ? 'Saving…' : submitLabel}
        </button>
      </div>
    </form>
  )
}