import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, type MemoryRouterProps } from 'react-router-dom'
import { AuthContext, type AuthContextValue } from '../features/auth/authContext'
import { createAuthContextValue } from './testUtils'

interface TestProvidersProps {
  children: React.ReactNode
  auth?: Partial<AuthContextValue>
  routerProps?: MemoryRouterProps
  queryClient?: QueryClient
}

export function TestProviders({
  children,
  auth,
  routerProps,
  queryClient,
}: TestProvidersProps) {
  const client =
    queryClient ??
    new QueryClient({
      defaultOptions: { queries: { retry: false } },
    })
  const authValue = createAuthContextValue(auth)

  return (
    <QueryClientProvider client={client}>
      <AuthContext.Provider value={authValue}>
        <MemoryRouter {...routerProps}>{children}</MemoryRouter>
      </AuthContext.Provider>
    </QueryClientProvider>
  )
}