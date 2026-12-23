import { useQueries } from '@tanstack/react-query'
import { listBooks } from '../books/booksApi'
import { listLoans } from '../loans/loansApi'
import { listMembers } from '../members/membersApi'

function countQuery(key: string, fetchTotal: () => Promise<number>) {
  return {
    queryKey: ['dashboard', key] as const,
    queryFn: fetchTotal,
    staleTime: 60_000,
  }
}

async function totalFromPaged(
  fetch: (page: number, pageSize: number) => Promise<{ totalCount: number }>,
): Promise<number> {
  const page = await fetch(1, 1)
  return page.totalCount
}

export function useDashboardStats() {
  const results = useQueries({
    queries: [
      countQuery('books', () => totalFromPaged((page, pageSize) => listBooks({ page, pageSize }))),
      countQuery('members', () =>
        totalFromPaged((page, pageSize) => listMembers({ page, pageSize })),
      ),
      countQuery('loans', () => totalFromPaged((page, pageSize) => listLoans({ page, pageSize }))),
      countQuery('activeLoans', () =>
        totalFromPaged((page, pageSize) =>
          listLoans({ page, pageSize, activeOnly: true }),
        ),
      ),
      countQuery('overdueLoans', () =>
        totalFromPaged((page, pageSize) =>
          listLoans({ page, pageSize, overdueOnly: true }),
        ),
      ),
    ],
  })

  const isLoading = results.some((r) => r.isLoading)
  const isError = results.some((r) => r.isError)
  const error = results.find((r) => r.error)?.error

  const refetch = () => {
    for (const result of results) {
      void result.refetch()
    }
  }

  return {
    isLoading,
    isError,
    error,
    refetch,
    stats: {
      totalBooks: results[0].data,
      totalMembers: results[1].data,
      totalLoans: results[2].data,
      activeLoans: results[3].data,
      overdueLoans: results[4].data,
    },
  }
}