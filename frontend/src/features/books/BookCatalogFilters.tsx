import type { BookListParams, BookAvailabilityFilter } from '../../types/api'
import {
  useAuthorOptions,
  useCategoryOptions,
  useLanguageOptions,
  usePublisherOptions,
} from '../catalog/useCatalogOptions'

interface BookCatalogFiltersProps {
  filters: BookListParams
  searchValue: string
  publicationYearRangeError?: string | null
  onSearchChange: (value: string) => void
  onChange: (next: BookListParams) => void
  onReset: () => void
}

const inputCls =
  'rounded border border-slate-300 bg-white px-2 py-1.5 text-sm text-slate-900 shadow-sm focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500'

export function BookCatalogFilters({
  filters,
  searchValue,
  publicationYearRangeError,
  onSearchChange,
  onChange,
  onReset,
}: BookCatalogFiltersProps) {
  const authors = useAuthorOptions()
  const publishers = usePublisherOptions()
  const categories = useCategoryOptions()
  const languages = useLanguageOptions()

  const set = (patch: Partial<BookListParams>) => onChange({ ...filters, ...patch, page: 1 })

  const activeCategories = (categories.data?.items ?? []).filter((c) => c.isActive)

  return (
    <div className="flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-end">
      <label className="flex min-w-[12rem] flex-1 flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Search (title or ISBN)</span>
        <input
          type="search"
          className={inputCls}
          placeholder="Title or ISBN"
          value={searchValue}
          onChange={(e) => onSearchChange(e.target.value)}
        />
      </label>

      <label className="flex min-w-[10rem] flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Author</span>
        <select
          className={inputCls}
          value={filters.authorId ?? ''}
          onChange={(e) => set({ authorId: e.target.value || undefined })}
        >
          <option value="">All authors</option>
          {(authors.data?.items ?? []).map((a) => (
            <option key={a.id} value={a.id}>
              {a.displayName}
            </option>
          ))}
        </select>
      </label>

      <label className="flex min-w-[10rem] flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Publisher</span>
        <select
          className={inputCls}
          value={filters.publisherId ?? ''}
          onChange={(e) => set({ publisherId: e.target.value || undefined })}
        >
          <option value="">All publishers</option>
          {(publishers.data?.items ?? []).map((p) => (
            <option key={p.id} value={p.id}>
              {p.name}
            </option>
          ))}
        </select>
      </label>

      <label className="flex min-w-[8rem] flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Year from</span>
        <input
          type="number"
          min={1000}
          max={9999}
          className={inputCls}
          value={filters.publicationYearFrom ?? ''}
          onChange={(e) =>
            set({
              publicationYear: undefined,
              publicationYearFrom: e.target.value ? Number(e.target.value) : undefined,
            })
          }
        />
      </label>

      <label className="flex min-w-[8rem] flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Year to</span>
        <input
          type="number"
          min={1000}
          max={9999}
          className={inputCls}
          value={filters.publicationYearTo ?? ''}
          onChange={(e) =>
            set({
              publicationYear: undefined,
              publicationYearTo: e.target.value ? Number(e.target.value) : undefined,
            })
          }
        />
      </label>

      {publicationYearRangeError ? (
        <p role="alert" className="basis-full text-sm text-red-700">
          {publicationYearRangeError}
        </p>
      ) : null}

      <label className="flex min-w-[10rem] flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Language</span>
        <select
          className={inputCls}
          value={filters.languageId ?? ''}
          onChange={(e) => set({ languageId: e.target.value || undefined })}
        >
          <option value="">All languages</option>
          {(languages.data ?? []).map((l) => (
            <option key={l.id} value={l.id}>
              {l.isoCode} — {l.displayName}
            </option>
          ))}
        </select>
      </label>

      <div className="flex min-w-[12rem] flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Category</span>
        <select
          className={inputCls}
          value={filters.categoryId ?? ''}
          onChange={(e) =>
            set({
              categoryId: e.target.value || undefined,
              exactCategory: filters.exactCategory,
              includeDescendants: filters.includeDescendants,
            })
          }
        >
          <option value="">All categories</option>
          {activeCategories.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name}
            </option>
          ))}
        </select>
        {filters.categoryId ? (
          <label className="flex items-center gap-2 text-xs text-slate-600">
            <input
              type="checkbox"
              checked={!filters.exactCategory}
              onChange={(e) =>
                set({
                  exactCategory: !e.target.checked,
                  includeDescendants: e.target.checked,
                })
              }
            />
            Include subcategories (default)
          </label>
        ) : null}
      </div>

      <label className="flex min-w-[9rem] flex-col gap-1 text-sm">
        <span className="font-medium text-slate-700">Availability</span>
        <select
          className={inputCls}
          value={filters.availability ?? ''}
          onChange={(e) =>
            set({
              availability: (e.target.value || undefined) as BookAvailabilityFilter | undefined,
            })
          }
        >
          <option value="">Any</option>
          <option value="available">Available</option>
          <option value="unavailable">Unavailable</option>
        </select>
      </label>

      <button
        type="button"
        className="rounded border border-slate-300 px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
        onClick={onReset}
      >
        Reset filters
      </button>
    </div>
  )
}