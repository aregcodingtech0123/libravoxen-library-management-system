import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import type { PaginationParams } from '../../types/api'
import {
  createAuthor,
  deleteAuthor,
  listAuthors,
  updateAuthor,
  type CreateAuthorRequest,
  type UpdateAuthorRequest,
} from './catalogApi'
export const authorKeys = {
  all: ['catalog', 'authors'] as const,
  list: (params: PaginationParams) => [...authorKeys.all, 'list', params] as const,
}

export function useAuthorsList(params: PaginationParams = {}) {
  const page = params.page ?? 1
  const pageSize = params.pageSize ?? DEFAULT_PAGE_SIZE
  return useQuery({
    queryKey: authorKeys.list({ page, pageSize }),
    queryFn: () => listAuthors({ page, pageSize }),
  })
}

export function useCreateAuthor() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateAuthorRequest) => createAuthor(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: authorKeys.all })
    },
    throwOnError: false,
  })
}

export function useUpdateAuthor() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdateAuthorRequest }) =>
      updateAuthor(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: authorKeys.all })
    },
    throwOnError: false,
  })
}

export function useDeleteAuthor() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deleteAuthor(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: authorKeys.all })
    },
    throwOnError: false,
  })
}