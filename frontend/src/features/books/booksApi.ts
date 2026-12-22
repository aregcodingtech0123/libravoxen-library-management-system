import { apiClient } from '../../lib/api/client'
import type {
  BookCopyDto,
  BookDto,
  CreateBookCopyRequest,
  CreateBookRequest,
  PagedResult,
  PaginationParams,
  UpdateBookRequest,
} from '../../types/api'

export async function listBooks(
  params: PaginationParams = {},
): Promise<PagedResult<BookDto>> {
  const { data } = await apiClient.get<PagedResult<BookDto>>('/api/books', { params })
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