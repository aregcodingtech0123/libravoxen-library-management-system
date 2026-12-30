import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { AppLayout } from './AppLayout'

vi.mock('../../features/auth/useAuth', () => ({
  useAuth: vi.fn(),
}))

import type { AuthContextValue } from '../../features/auth/authContext'
import { useAuth } from '../../features/auth/useAuth'

function mockAuth(overrides: Partial<AuthContextValue>): AuthContextValue {
  return {
    user: null,
    status: 'authenticated',
    sessionErrorMessage: null,
    isAuthenticated: true,
    isAdmin: false,
    isLibrarian: true,
    login: vi.fn(),
    logout: vi.fn(),
    refreshUser: vi.fn(),
    retrySessionRestore: vi.fn(),
    clearLocalSession: vi.fn(),
    ...overrides,
  }
}

describe('AppLayout catalog navigation', () => {
  it('shows catalog links for librarian without users link', () => {
    vi.mocked(useAuth).mockReturnValue(
      mockAuth({
        user: { id: '1', displayName: 'Lib', email: 'l@x.com', roles: ['Librarian'] },
        isAdmin: false,
        isLibrarian: true,
      }),
    )

    render(
      <MemoryRouter initialEntries={['/books']}>
        <Routes>
          <Route element={<AppLayout />}>
            <Route path="books" element={<span>Books content</span>} />
          </Route>
        </Routes>
      </MemoryRouter>,
    )

    expect(screen.getByText('Catalog')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Books' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Authors' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Reservations' })).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Users' })).toBeNull()
  })

  it('shows users link for admin', () => {
    vi.mocked(useAuth).mockReturnValue(
      mockAuth({
        user: { id: '1', displayName: 'Admin', email: 'a@x.com', roles: ['Admin'] },
        isAdmin: true,
        isLibrarian: false,
      }),
    )

    render(
      <MemoryRouter initialEntries={['/']}>
        <Routes>
          <Route element={<AppLayout />}>
            <Route index element={<span>Home</span>} />
          </Route>
        </Routes>
      </MemoryRouter>,
    )

    expect(screen.getByRole('link', { name: 'Users' })).toBeTruthy()
  })
})