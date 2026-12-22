import { render, type RenderOptions } from '@testing-library/react'
import type { MemoryRouterProps } from 'react-router-dom'
import type { AuthContextValue } from '../features/auth/authContext'
import type { CurrentUser } from '../types/auth'
import { ROLES } from '../types/auth'
import { TestProviders } from './renderWithProviders'

export function createAuthContextValue(
  overrides: Partial<AuthContextValue> = {},
): AuthContextValue {
  const user: CurrentUser = {
    id: '11111111-1111-1111-1111-111111111111',
    displayName: 'Test User',
    email: 'test@example.com',
    roles: [ROLES.LIBRARIAN],
  }

  return {
    user,
    status: 'authenticated',
    sessionErrorMessage: null,
    isAuthenticated: true,
    isAdmin: false,
    isLibrarian: true,
    login: async () => {},
    logout: async () => {},
    refreshUser: async () => {},
    retrySessionRestore: async () => {},
    clearLocalSession: () => {},
    ...overrides,
  }
}

export function renderWithProviders(
  ui: React.ReactElement,
  options?: { auth?: Partial<AuthContextValue>; routerProps?: MemoryRouterProps } & Omit<
    RenderOptions,
    'wrapper'
  >,
) {
  const { auth, routerProps, ...renderOptions } = options ?? {}
  return render(ui, {
    wrapper: ({ children }) => (
      <TestProviders auth={auth} routerProps={routerProps}>
        {children}
      </TestProviders>
    ),
    ...renderOptions,
  })
}