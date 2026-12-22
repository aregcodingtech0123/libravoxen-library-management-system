import type { PagedResult } from '../../types/api'

export const DEFAULT_PAGE_SIZE = 20

export async function fetchAllPaged<T>(
  fetchPage: (page: number, pageSize: number) => Promise<PagedResult<T>>,
  pageSize = 100,
): Promise<T[]> {
  const all: T[] = []
  let page = 1
  let totalPages = 1
  do {
    const result = await fetchPage(page, pageSize)
    all.push(...result.items)
    totalPages = result.totalPages
    page += 1
  } while (page <= totalPages)
  return all
}