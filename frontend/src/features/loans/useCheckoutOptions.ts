import { useQuery } from '@tanstack/react-query'
import { fetchAllPaged } from '../../lib/utils/pagination'
import { listBookCopies, listBooks } from '../books/booksApi'
import { listMembers } from '../members/membersApi'
import { useActiveLoanCopyIds } from './useLoans'

export interface CheckoutCopyOption {
  bookCopyId: string
  barcode: string
  bookTitle: string
}

export function useCheckoutOptions() {
  const activeCopyIdsQuery = useActiveLoanCopyIds()

  const membersQuery = useQuery({
    queryKey: ['checkout', 'members'],
    queryFn: async () => {
      const members = await fetchAllPaged((page, pageSize) => listMembers({ page, pageSize }))
      return members.filter((m) => m.isActive)
    },
  })

  const copiesQuery = useQuery({
    queryKey: ['checkout', 'copies'],
    queryFn: async () => {
      const books = await fetchAllPaged((page, pageSize) => listBooks({ page, pageSize }))
      const options: CheckoutCopyOption[] = []
      for (const book of books) {
        if (book.copyCount === 0) continue
        const copies = await listBookCopies(book.id)
        for (const copy of copies) {
          options.push({
            bookCopyId: copy.id,
            barcode: copy.barcode,
            bookTitle: book.title,
          })
        }
      }
      return options
    },
  })

  const onLoan = activeCopyIdsQuery.data ?? new Set<string>()
  const availableCopies =
    copiesQuery.data?.filter((c) => !onLoan.has(c.bookCopyId)) ?? []

  return {
    isLoading:
      membersQuery.isLoading || copiesQuery.isLoading || activeCopyIdsQuery.isLoading,
    isError: membersQuery.isError || copiesQuery.isError || activeCopyIdsQuery.isError,
    error: membersQuery.error ?? copiesQuery.error ?? activeCopyIdsQuery.error,
    members: membersQuery.data ?? [],
    availableCopies,
    allCopiesLoaded: Boolean(copiesQuery.data) && Boolean(activeCopyIdsQuery.data),
  }
}