import { useQuery } from '@tanstack/react-query'
import { fetchAllPaged } from '../../lib/utils/pagination'
import { listBooks } from '../books/booksApi'
import { listMembers } from '../members/membersApi'

export function useReservationCreateOptions(enabled: boolean) {
  const membersQuery = useQuery({
    queryKey: ['reservations', 'create-options', 'members'],
    queryFn: async () => {
      const members = await fetchAllPaged((page, pageSize) =>
        listMembers({ page, pageSize }),
      )
      return members.filter((m) => m.isActive)
    },
    enabled,
  })

  const booksQuery = useQuery({
    queryKey: ['reservations', 'create-options', 'books'],
    queryFn: async () => {
      const books = await fetchAllPaged((page, pageSize) =>
        listBooks({ page, pageSize }),
      )
      return books.filter((book) => book.copyCount > 0)
    },
    enabled,
  })

  return {
    isLoading: membersQuery.isPending || booksQuery.isPending,
    isError: membersQuery.isError || booksQuery.isError,
    error: membersQuery.error ?? booksQuery.error,
    members: membersQuery.data ?? [],
    books: booksQuery.data ?? [],
  }
}
