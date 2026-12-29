import type { BookListParams } from '../../types/api'

const keys: (keyof BookListParams)[] = [
  'search',
  'authorId',
  'publisherId',
  'publicationYear',
  'publicationYearFrom',
  'publicationYearTo',
  'languageId',
  'categoryId',
  'includeDescendants',
  'exactCategory',
  'availability',
  'page',
  'pageSize',
]

export function bookListParamsFromSearchParams(params: URLSearchParams): BookListParams {
  const result: BookListParams = {}
  const search = params.get('search')
  if (search) result.search = search

  const page = params.get('page')
  if (page) result.page = Number(page)
  const pageSize = params.get('pageSize')
  if (pageSize) result.pageSize = Number(pageSize)

  for (const key of [
    'authorId',
    'publisherId',
    'languageId',
    'categoryId',
  ] as const) {
    const v = params.get(key)
    if (v) result[key] = v
  }

  const year = params.get('publicationYear')
  if (year) result.publicationYear = Number(year)
  const from = params.get('publicationYearFrom')
  if (from) result.publicationYearFrom = Number(from)
  const to = params.get('publicationYearTo')
  if (to) result.publicationYearTo = Number(to)

  if (params.get('includeDescendants') === 'false') result.includeDescendants = false
  if (params.get('exactCategory') === 'true') result.exactCategory = true

  const availability = params.get('availability')
  if (availability === 'available' || availability === 'unavailable') {
    result.availability = availability
  }

  return result
}

export function searchParamsFromBookListParams(filters: BookListParams): URLSearchParams {
  const params = new URLSearchParams()
  if (filters.search?.trim()) params.set('search', filters.search.trim())
  if (filters.page && filters.page > 1) params.set('page', String(filters.page))
  if (filters.pageSize && filters.pageSize !== 20) params.set('pageSize', String(filters.pageSize))

  if (filters.authorId) params.set('authorId', filters.authorId)
  if (filters.publisherId) params.set('publisherId', filters.publisherId)
  if (filters.languageId) params.set('languageId', filters.languageId)
  if (filters.categoryId) params.set('categoryId', filters.categoryId)

  if (filters.publicationYear != null) params.set('publicationYear', String(filters.publicationYear))
  if (filters.publicationYearFrom != null) {
    params.set('publicationYearFrom', String(filters.publicationYearFrom))
  }
  if (filters.publicationYearTo != null) params.set('publicationYearTo', String(filters.publicationYearTo))

  if (filters.includeDescendants === false) params.set('includeDescendants', 'false')
  if (filters.exactCategory) params.set('exactCategory', 'true')
  if (filters.availability) params.set('availability', filters.availability)

  return params
}

/** Client-side guard matching backend publication year range rules. */
export function getPublicationYearRangeError(filters: BookListParams): string | null {
  const from = filters.publicationYearFrom
  const to = filters.publicationYearTo
  if (from != null && to != null && from > to) {
    return 'Year from must not be greater than year to.'
  }
  return null
}

export function hasActiveBookFilters(filters: BookListParams): boolean {
  return keys.some((key) => {
    if (key === 'page' || key === 'pageSize') return false
    if (key === 'includeDescendants') return filters.includeDescendants === false
    const v = filters[key]
    return v !== undefined && v !== '' && v !== null
  })
}