import { render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { App } from './App'
import * as authApi from '../features/auth/authApi'

vi.mock('../features/auth/authApi')

describe('App', () => {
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
      id: 'a',
      displayName: 'Admin',
      email: 'admin@example.com',
      roles: ['Admin'],
    })
  })

  it('renders application shell and dashboard navigation when authenticated', async () => {
    render(<App />)
    await waitFor(() => {
      expect(screen.getAllByText('Libravoxen').length).toBeGreaterThan(0)
    })
    expect(screen.getByRole('link', { name: 'Dashboard' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Books' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Members' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Loans' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Reservations' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Users' })).toBeInTheDocument()
  })
})