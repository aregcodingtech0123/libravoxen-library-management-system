import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type {
  BookListParams,
  CreateBookCopyRequest,
  CreateBookRequest,
  UpdateBookRequest,
} from '../../types/api'
import {
  addBookCopy,
  createBook,
  deleteBook,
  listBookCopies,
  listBooks,
  updateBook,
} from './booksApi'

export const bookKeys = {
  all: ['books'] as const,
  list: (params: BookListParams) => [...bookKeys.all, 'list', params] as const,
  copies: (bookId: string) => [...bookKeys.all, 'copies', bookId] as const,
}

export function useBooksList(params: BookListParams, options?: { enabled?: boolean }) {
  return useQuery({
    queryKey: bookKeys.list(params),
    queryFn: () => listBooks(params),
    enabled: options?.enabled ?? true,
  })
}

export function useBookCopies(bookId: string | null) {
  return useQuery({
    queryKey: bookKeys.copies(bookId ?? ''),
    queryFn: () => listBookCopies(bookId!),
    enabled: Boolean(bookId),
  })
}

export function useCreateBook() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateBookRequest) => createBook(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: bookKeys.all })
    },
    throwOnError: false,
  })
}

export function useUpdateBook() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdateBookRequest }) =>
      updateBook(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: bookKeys.all })
    },
    throwOnError: false,
  })
}

export function useDeleteBook() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deleteBook(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: bookKeys.all })
    },
    throwOnError: false,
  })
}

export function useAddBookCopy() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      bookId,
      request,
    }: {
      bookId: string
      request: CreateBookCopyRequest
    }) => addBookCopy(bookId, request),
    onSuccess: (_data, variables) => {
      void queryClient.invalidateQueries({ queryKey: bookKeys.all })
      void queryClient.invalidateQueries({ queryKey: bookKeys.copies(variables.bookId) })
    },
    throwOnError: false,
  })
}