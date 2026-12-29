import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import type { PaginationParams } from '../../types/api'
import {
  createPublisher,
  deletePublisher,
  listPublishers,
  updatePublisher,
  type CreatePublisherRequest,
  type UpdatePublisherRequest,
} from './catalogApi'
export const publisherKeys = {
  all: ['catalog', 'publishers'] as const,
  list: (params: PaginationParams) => [...publisherKeys.all, 'list', params] as const,
}

export function usePublishersList(params: PaginationParams = {}) {
  const page = params.page ?? 1
  const pageSize = params.pageSize ?? DEFAULT_PAGE_SIZE
  return useQuery({
    queryKey: publisherKeys.list({ page, pageSize }),
    queryFn: () => listPublishers({ page, pageSize }),
  })
}

export function useCreatePublisher() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreatePublisherRequest) => createPublisher(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: publisherKeys.all })
    },
    throwOnError: false,
  })
}

export function useUpdatePublisher() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdatePublisherRequest }) =>
      updatePublisher(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: publisherKeys.all })
    },
    throwOnError: false,
  })
}

export function useDeletePublisher() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deletePublisher(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: publisherKeys.all })
    },
    throwOnError: false,
  })
}