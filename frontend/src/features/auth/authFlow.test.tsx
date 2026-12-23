import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { AxiosError, type AxiosResponse } from 'axios'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { ProtectedRoute } from '../../components/auth/ProtectedRoute'
import { RequireRole } from '../../components/auth/RequireRole'
import { GuestRoute } from '../../components/auth/GuestRoute'
import { LoginPage } from './LoginPage'
import { AccessDeniedPage } from '../../components/auth/AccessDeniedPage'
import { AuthProvider } from './AuthProvider'
import * as authApi from './authApi'
import { ROLES } from '../../types/auth'

vi.mock('./authApi')

function unauthorizedError() {
  return new AxiosError(
    'Unauthorized',
    'ERR_BAD_REQUEST',
    undefined,
    undefined,
    { status: 401, data: { title: 'Unauthorized' } } as AxiosResponse,
  )
}

function TestApp({ initialPath = '/' }: { initialPath?: string }) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return (
    <QueryClientProvider client={client}>
      <AuthProvider>
        <MemoryRouter initialEntries={[initialPath]}>
          <Routes>
            <Route path="/login" element={<GuestRoute />}>
              <Route index element={<LoginPage />} />
            </Route>
            <Route element={<ProtectedRoute />}>
              <Route path="/" element={<div>Dashboard content</div>} />
              <Route
                path="/users"
                element={
                  <RequireRole role={ROLES.ADMIN}>
                    <div>Users admin page</div>
                  </RequireRole>
                }
              />
            </Route>
          </Routes>
        </MemoryRouter>
      </AuthProvider>
    </QueryClientProvider>
  )
}

describe('authentication flows', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ token: 'csrf' }),
      }),
    )
    vi.mocked(authApi.getCurrentUser).mockRejectedValue(unauthorizedError())
  })

  it('starts in loading then becomes unauthenticated when /me returns 401', async () => {
    render(<TestApp initialPath="/" />)
    expect(screen.getByText(/checking your session/i)).toBeInTheDocument()
    await waitFor(() => {
      expect(screen.getByRole('heading', { name: 'Libravoxen' })).toBeInTheDocument()
    })
  })

  it('redirects unauthenticated users away from protected routes', async () => {
    render(<TestApp initialPath="/" />)
    await waitFor(() => {
      expect(screen.getByRole('heading', { name: 'Libravoxen' })).toBeInTheDocument()
    })
  })

  it('treats network errors during session restore as recoverable session errors', async () => {
    vi.mocked(authApi.getCurrentUser).mockRejectedValue(
      new AxiosError('Network Error', 'ERR_NETWORK'),
    )
    render(<TestApp initialPath="/" />)
    expect(await screen.findByText(/connection problem/i)).toBeInTheDocument()
  })

  it('shows generic error for failed login', async () => {
    vi.mocked(authApi.login).mockRejectedValue(unauthorizedError())
    render(<TestApp initialPath="/login" />)
    await waitFor(() => expect(screen.getByRole('heading', { name: 'Libravoxen' })).toBeInTheDocument())

    await userEvent.type(screen.getByLabelText(/email/i), 'user@example.com')
    await userEvent.type(screen.getByLabelText(/password/i), 'wrong-password')
    await userEvent.click(screen.getByRole('button', { name: /sign in/i }))

    expect(await screen.findByText(/invalid email or password/i)).toBeInTheDocument()
  })

  it('blocks librarian from admin users page without logging out', async () => {
    vi.mocked(authApi.getCurrentUser).mockResolvedValue({
      id: '1',
      displayName: 'Lib',
      email: 'lib@example.com',
      roles: [ROLES.LIBRARIAN],
    })

    render(<TestApp initialPath="/users" />)
    expect(await screen.findByRole('heading', { name: /access denied/i })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /back to dashboard/i })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Libravoxen' })).not.toBeInTheDocument()
  })

  it('access denied page offers navigation to dashboard', () => {
    render(
      <MemoryRouter>
        <AccessDeniedPage />
      </MemoryRouter>,
    )
    expect(screen.getByRole('link', { name: /back to dashboard/i })).toHaveAttribute('href', '/')
  })

  it('allows admin to access the users route', async () => {
    vi.mocked(authApi.getCurrentUser).mockResolvedValue({
      id: '1',
      displayName: 'Admin',
      email: 'admin@example.com',
      roles: [ROLES.ADMIN],
    })

    render(<TestApp initialPath="/users" />)
    expect(await screen.findByText('Users admin page')).toBeInTheDocument()
  })
})