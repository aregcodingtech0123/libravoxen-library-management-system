import { render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AxiosError, type AxiosResponse } from 'axios'
import { RouterProvider, createMemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { AuthProvider } from '../features/auth/AuthProvider'
import * as authApi from '../features/auth/authApi'
import { router } from './router'

vi.mock('../features/auth/authApi')
vi.mock('../features/books/booksApi', () => ({
  listBooks: vi.fn().mockResolvedValue({
    items: [],
    page: 1,
    pageSize: 25,
    totalCount: 0,
  }),
}))
vi.mock('../features/members/membersApi', () => ({
  listMembers: vi.fn().mockResolvedValue({
    items: [],
    page: 1,
    pageSize: 25,
    totalCount: 0,
  }),
}))
vi.mock('../features/loans/loansApi', () => ({
  listLoans: vi.fn().mockResolvedValue({
    items: [],
    page: 1,
    pageSize: 1,
    totalCount: 0,
  }),
}))
vi.mock('../features/reservations/reservationsApi', () => ({
  listReservations: vi.fn().mockResolvedValue({
    items: [],
    page: 1,
    pageSize: 20,
    totalCount: 0,
    totalPages: 0,
  }),
}))
vi.mock('../features/catalog/catalogApi', () => ({
  listAuthors: vi.fn().mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
  listAllCategories: vi.fn().mockResolvedValue([]),
  listPublishers: vi.fn().mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
  listLanguages: vi.fn().mockResolvedValue([]),
}))

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  const testRouter = createMemoryRouter(router.routes, { initialEntries: [path] })
  return render(
    <QueryClientProvider client={client}>
      <AuthProvider>
        <RouterProvider router={testRouter} />
      </AuthProvider>
    </QueryClientProvider>,
  )
}

describe('lazy route loading', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ token: 'csrf' }),
      }),
    )
    vi.mocked(authApi.getCurrentUser).mockResolvedValue({
      id: '1',
      displayName: 'Admin',
      email: 'admin@example.com',
      roles: ['Admin'],
    })
  })

  it('renders lazy-loaded dashboard after authentication', async () => {
    renderAt('/')
    await waitFor(() => {
      expect(screen.getByText(/library overview/i)).toBeInTheDocument()
    })
  })

  it('renders lazy-loaded reservations page after authentication', async () => {
    renderAt('/reservations')
    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Create reservation' })).toBeInTheDocument()
    })
  })

  it('keeps guest login route reachable without session', async () => {
    vi.mocked(authApi.getCurrentUser).mockRejectedValue(
      new AxiosError(
        'Unauthorized',
        'ERR_BAD_REQUEST',
        undefined,
        undefined,
        { status: 401, data: { title: 'Unauthorized' } } as AxiosResponse,
      ),
    )
    renderAt('/login')
    await waitFor(() => {
      expect(screen.getByRole('heading', { name: 'Libravoxen' })).toBeInTheDocument()
    })
  })
})