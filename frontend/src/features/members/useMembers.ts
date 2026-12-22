import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { CreateMemberRequest, PaginationParams, UpdateMemberRequest } from '../../types/api'
import {
  createMember,
  deactivateMember,
  listMembers,
  updateMember,
} from './membersApi'

export const memberKeys = {
  all: ['members'] as const,
  list: (params: PaginationParams) => [...memberKeys.all, 'list', params] as const,
}

export function useMembersList(params: PaginationParams) {
  return useQuery({
    queryKey: memberKeys.list(params),
    queryFn: () => listMembers(params),
  })
}

export function useCreateMember() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateMemberRequest) => createMember(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: memberKeys.all })
    },
    throwOnError: false,
  })
}

export function useUpdateMember() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdateMemberRequest }) =>
      updateMember(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: memberKeys.all })
    },
    throwOnError: false,
  })
}

export function useDeactivateMember() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deactivateMember(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: memberKeys.all })
    },
    throwOnError: false,
  })
}