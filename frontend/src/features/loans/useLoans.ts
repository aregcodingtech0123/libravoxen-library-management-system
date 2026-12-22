import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { CheckoutRequest, LoanListParams } from '../../types/api'
import { checkoutLoan, listLoans, returnLoan } from './loansApi'

export const loanKeys = {
  all: ['loans'] as const,
  list: (params: LoanListParams) => [...loanKeys.all, 'list', params] as const,
  activeCopyIds: ['loans', 'activeCopyIds'] as const,
}

export function useLoansList(params: LoanListParams) {
  return useQuery({
    queryKey: loanKeys.list(params),
    queryFn: () => listLoans(params),
  })
}

export function useActiveLoanCopyIds() {
  return useQuery({
    queryKey: loanKeys.activeCopyIds,
    queryFn: async () => {
      const onLoan = new Set<string>()
      let page = 1
      let totalPages = 1
      do {
        const result = await listLoans({ page, pageSize: 100, activeOnly: true })
        for (const loan of result.items) {
          onLoan.add(loan.bookCopyId)
        }
        totalPages = result.totalPages
        page += 1
      } while (page <= totalPages)
      return onLoan
    },
    staleTime: 30_000,
  })
}

export function useCheckoutLoan() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CheckoutRequest) => checkoutLoan(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: loanKeys.all })
    },
    throwOnError: false,
  })
}

export function useReturnLoan() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => returnLoan(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: loanKeys.all })
    },
    throwOnError: false,
  })
}