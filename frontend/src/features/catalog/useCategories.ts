import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  createCategory,
  deactivateCategory,
  listAllCategories,
  moveCategoryParent,
  reactivateCategory,
  updateCategory,
  type CreateCategoryRequest,
  type MoveCategoryParentRequest,
  type UpdateCategoryRequest,
} from './catalogApi'
export const categoryKeys = {
  all: ['catalog', 'categories'] as const,
  tree: ['catalog', 'categories', 'all'] as const,
}

export function useCategoriesTree() {
  return useQuery({
    queryKey: categoryKeys.tree,
    queryFn: () => listAllCategories(),
  })
}

export function useCreateCategory() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateCategoryRequest) => createCategory(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: categoryKeys.all })
    },
    throwOnError: false,
  })
}

export function useUpdateCategory() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdateCategoryRequest }) =>
      updateCategory(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: categoryKeys.all })
    },
    throwOnError: false,
  })
}

export function useMoveCategoryParent() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: MoveCategoryParentRequest }) =>
      moveCategoryParent(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: categoryKeys.all })
    },
    throwOnError: false,
  })
}

export function useDeactivateCategory() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deactivateCategory(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: categoryKeys.all })
    },
    throwOnError: false,
  })
}

export function useReactivateCategory() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => reactivateCategory(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: categoryKeys.all })
    },
    throwOnError: false,
  })
}