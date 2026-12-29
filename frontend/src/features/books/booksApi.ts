import { apiClient } from '../../lib/api/client'
import type {
  BookCopyDto,
  BookDto,
  BookListParams,
  CreateBookCopyRequest,
  CreateBookRequest,
  PagedResult,
  UpdateBookRequest,
} from '../../types/api'

function toBookQueryParams(params: BookListParams): Record<string, string | number | boolean> {
  const query: Record<string, string | number | boolean> = {}
  if (params.page != null) query.page = params.page
  if (params.pageSize != null) query.pageSize = params.pageSize
  if (params.search?.trim()) query.search = params.search.trim()
  if (params.authorId) query.authorId = params.authorId
  if (params.publisherId) query.publisherId = params.publisherId
  if (params.languageId) query.languageId = params.languageId
  if (params.categoryId) query.categoryId = params.categoryId
  if (params.publicationYear != null) query.publicationYear = params.publicationYear
  if (params.publicationYearFrom != null) query.publicationYearFrom = params.publicationYearFrom
  if (params.publicationYearTo != null) query.publicationYearTo = params.publicationYearTo
  if (params.includeDescendants === false) query.includeDescendants = false
  if (params.exactCategory) query.exactCategory = true
  if (params.availability) query.availability = params.availability
  return query
}

export async function listBooks(params: BookListParams = {}): Promise<PagedResult<BookDto>> {
  const { data } = await apiClient.get<PagedResult<BookDto>>('/api/books', {
    params: toBookQueryParams(params),
  })
  return data
}

export async function getBook(id: string): Promise<BookDto> {
  const { data } = await apiClient.get<BookDto>(`/api/books/${id}`)
  return data
}

export async function createBook(request: CreateBookRequest): Promise<BookDto> {
  const { data } = await apiClient.post<BookDto>('/api/books', request)
  return data
}

export async function updateBook(id: string, request: UpdateBookRequest): Promise<BookDto> {
  const { data } = await apiClient.put<BookDto>(`/api/books/${id}`, request)
  return data
}

export async function deleteBook(id: string): Promise<void> {
  await apiClient.delete(`/api/books/${id}`)
}

export async function listBookCopies(bookId: string): Promise<BookCopyDto[]> {
  const { data } = await apiClient.get<BookCopyDto[]>(`/api/books/${bookId}/copies`)
  return data
}

export async function addBookCopy(
  bookId: string,
  request: CreateBookCopyRequest,
): Promise<BookCopyDto> {
  const { data } = await apiClient.post<BookCopyDto>(
    `/api/books/${bookId}/copies`,
    request,
  )
  return data
}