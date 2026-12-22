import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { PaginationParams } from '../../types/api'
import type { CreateSystemAccountRequest } from '../../types/auth'
import * as usersApi from './usersApi'

export const usersKeys = {
  all: ['users'] as const,
  list: (params: PaginationParams) => [...usersKeys.all, 'list', params] as const,
}

export function useSystemAccountsList(params: PaginationParams) {
  return useQuery({
    queryKey: usersKeys.list(params),
    queryFn: () => usersApi.listSystemAccounts(params),
  })
}

export function useCreateLibrarianAccount() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateSystemAccountRequest) =>
      usersApi.createLibrarianAccount(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: usersKeys.all })
    },
  })
}

export function useDeactivateSystemAccount() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => usersApi.deactivateSystemAccount(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: usersKeys.all })
    },
  })
}