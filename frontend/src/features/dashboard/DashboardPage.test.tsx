import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import * as booksApi from '../books/booksApi'
import * as membersApi from '../members/membersApi'
import * as loansApi from '../loans/loansApi'
import { DashboardPage } from './DashboardPage'

vi.mock('../books/booksApi')
vi.mock('../members/membersApi')
vi.mock('../loans/loansApi')

function renderDashboard() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <DashboardPage />
    </QueryClientProvider>,
  )
}

describe('DashboardPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    const paged = (totalCount: number) => ({
      items: [],
      page: 1,
      pageSize: 1,
      totalCount,
      totalPages: totalCount > 0 ? totalCount : 0,
    })
    vi.mocked(booksApi.listBooks).mockResolvedValue(paged(12))
    vi.mocked(membersApi.listMembers).mockResolvedValue(paged(8))
    vi.mocked(loansApi.listLoans).mockImplementation(async (params) => {
      if (params?.activeOnly) return paged(3)
      if (params?.overdueOnly) return paged(1)
      return paged(5)
    })
  })

  it('shows loading skeletons while statistics are fetched', () => {
    vi.mocked(booksApi.listBooks).mockReturnValue(new Promise(() => undefined))
    renderDashboard()
    expect(screen.getByLabelText(/loading statistics/i)).toBeInTheDocument()
  })

  it('renders statistics from totalCount fields', async () => {
    renderDashboard()
    expect(await screen.findByText('12')).toBeInTheDocument()
    expect(screen.getByText('8')).toBeInTheDocument()
    expect(screen.getByText('5')).toBeInTheDocument()
    expect(screen.getByText('3')).toBeInTheDocument()
    expect(screen.getByText('1')).toBeInTheDocument()
  })

  it('renders error state with retry', async () => {
    vi.mocked(booksApi.listBooks).mockRejectedValue(new Error('boom'))
    renderDashboard()
    expect(await screen.findByRole('alert')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /try again/i })).toBeInTheDocument()
  })

  it('renders empty state when every total is zero', async () => {
    const empty = { items: [], page: 1, pageSize: 1, totalCount: 0, totalPages: 0 }
    vi.mocked(booksApi.listBooks).mockResolvedValue(empty)
    vi.mocked(membersApi.listMembers).mockResolvedValue(empty)
    vi.mocked(loansApi.listLoans).mockResolvedValue(empty)
    renderDashboard()
    expect(await screen.findByText(/no library data yet/i)).toBeInTheDocument()
  })
})