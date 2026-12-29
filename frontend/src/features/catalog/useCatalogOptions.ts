import { useQuery } from '@tanstack/react-query'
import { listAuthors, listCategories, listLanguages, listPublishers } from './catalogApi'

export const catalogKeys = {
  authors: ['catalog', 'authors'] as const,
  publishers: ['catalog', 'publishers'] as const,
  categories: ['catalog', 'categories'] as const,
  languages: ['catalog', 'languages'] as const,
}

export function useAuthorOptions() {
  return useQuery({
    queryKey: catalogKeys.authors,
    queryFn: () => listAuthors({ page: 1, pageSize: 100 }),
  })
}

export function usePublisherOptions() {
  return useQuery({
    queryKey: catalogKeys.publishers,
    queryFn: () => listPublishers({ page: 1, pageSize: 100 }),
  })
}

export function useCategoryOptions() {
  return useQuery({
    queryKey: catalogKeys.categories,
    queryFn: () => listCategories({ page: 1, pageSize: 100 }),
  })
}

export function useLanguageOptions() {
  return useQuery({
    queryKey: catalogKeys.languages,
    queryFn: () => listLanguages(),
  })
}