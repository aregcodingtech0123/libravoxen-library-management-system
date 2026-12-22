import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { AxiosError, type AxiosResponse } from 'axios'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { notifyUnauthorized } from '../../lib/api/authSession'
import { ROLES } from '../../types/auth'
import { AuthProvider } from './AuthProvider'
import * as authApi from './authApi'
import { useAuth } from './useAuth'

vi.mock('./authApi')

const adminProfile = {
  id: '1',
  displayName: 'Admin User',
  email: 'admin@example.com',
  roles: [ROLES.ADMIN],
}

const librarianProfile = {
  id: '2',
  displayName: 'Librarian User',
  email: 'lib@example.com',
  roles: [ROLES.LIBRARIAN],
}

function unauthorizedMeError() {
  return new AxiosError(
    'Unauthorized',
    'ERR_BAD_REQUEST',
    undefined,
    undefined,
    { status: 401 } as AxiosResponse,
  )
}

function AuthProbe() {
  const auth = useAuth()
  return (
    <div>
      <span data-testid="status">{auth.status}</span>
      <span data-testid="email">{auth.user?.email ?? 'none'}</span>
      <span data-testid="is-admin">{String(auth.isAdmin)}</span>
      <button
        type="button"
        onClick={() => void auth.login({ email: adminProfile.email, password: 'SecretPass123!' })}
      >
        LoginAdmin
      </button>
      <button
        type="button"
        onClick={() => void auth.login({ email: librarianProfile.email, password: 'SecretPass123!' })}
      >
        LoginLibrarian
      </button>
      <button type="button" onClick={() => void auth.logout()}>
        Logout
      </button>
    </div>
  )
}

function renderAuthProvider(queryClient: QueryClient) {
  return render(
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <AuthProbe />
      </AuthProvider>
    </QueryClientProvider>,
  )
}

describe('AuthProvider', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ token: 'csrf' }),
      }),
    )
    vi.mocked(authApi.getCurrentUser).mockRejectedValue(unauthorizedMeError())
  })

  it('logs in an Admin and exposes admin role flags', async () => {
    vi.mocked(authApi.login).mockResolvedValue(adminProfile)

    renderAuthProvider(new QueryClient({ defaultOptions: { queries: { retry: false } } }))
    await waitFor(() => expect(screen.getByTestId('status')).toHaveTextContent('unauthenticated'))

    await userEvent.click(screen.getByRole('button', { name: 'LoginAdmin' }))

    await waitFor(() => {
      expect(screen.getByTestId('status')).toHaveTextContent('authenticated')
      expect(screen.getByTestId('email')).toHaveTextContent('admin@example.com')
      expect(screen.getByTestId('is-admin')).toHaveTextContent('true')
    })
  })

  it('logs in a Librarian without admin privileges', async () => {
    vi.mocked(authApi.login).mockResolvedValue(librarianProfile)

    renderAuthProvider(new QueryClient({ defaultOptions: { queries: { retry: false } } }))
    await waitFor(() => expect(screen.getByTestId('status')).toHaveTextContent('unauthenticated'))

    await userEvent.click(screen.getByRole('button', { name: 'LoginLibrarian' }))

    await waitFor(() => {
      expect(screen.getByTestId('email')).toHaveTextContent('lib@example.com')
      expect(screen.getByTestId('is-admin')).toHaveTextContent('false')
    })
  })

  it('logout clears query cache and authenticated state', async () => {
    vi.mocked(authApi.getCurrentUser).mockResolvedValue(adminProfile)
    vi.mocked(authApi.logout).mockResolvedValue()

    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const clearSpy = vi.spyOn(client, 'clear')
    client.setQueryData(['books'], [{ id: 'cached' }])

    renderAuthProvider(client)
    await waitFor(() => expect(screen.getByTestId('status')).toHaveTextContent('authenticated'))

    await userEvent.click(screen.getByRole('button', { name: 'Logout' }))

    await waitFor(() => {
      expect(screen.getByTestId('status')).toHaveTextContent('unauthenticated')
      expect(screen.getByTestId('email')).toHaveTextContent('none')
    })
    expect(clearSpy).toHaveBeenCalled()
    expect(client.getQueryData(['books'])).toBeUndefined()
  })

  it('clears session when global 401 handler fires', async () => {
    vi.mocked(authApi.getCurrentUser).mockResolvedValue(adminProfile)

    renderAuthProvider(new QueryClient({ defaultOptions: { queries: { retry: false } } }))
    await waitFor(() => expect(screen.getByTestId('status')).toHaveTextContent('authenticated'))

    notifyUnauthorized()

    await waitFor(() => {
      expect(screen.getByTestId('status')).toHaveTextContent('unauthenticated')
    })
  })
})