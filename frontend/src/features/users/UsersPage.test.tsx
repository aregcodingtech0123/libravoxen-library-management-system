import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { ROLES } from '../../types/auth'
import { renderWithProviders } from '../../test/testUtils'
import { UsersPage } from './UsersPage'
import * as usersApi from './usersApi'

vi.mock('./usersApi')

describe('UsersPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(usersApi.listSystemAccounts).mockResolvedValue({
      items: [
        {
          id: 'lib-1',
          displayName: 'Active Librarian',
          email: 'lib@example.com',
          role: ROLES.LIBRARIAN,
          isActive: true,
        },
        {
          id: 'admin-1',
          displayName: 'Administrator',
          email: 'admin@example.com',
          role: ROLES.ADMIN,
          isActive: true,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 2,
      totalPages: 1,
    })
  })

  it('renders account list for admin users', async () => {
    renderWithProviders(<UsersPage />, {
      auth: {
        isAdmin: true,
        isLibrarian: false,
        user: {
          id: 'admin-1',
          displayName: 'Administrator',
          email: 'admin@example.com',
          roles: [ROLES.ADMIN],
        },
      },
    })

    expect(await screen.findByText('Active Librarian')).toBeInTheDocument()
    expect(screen.getByText('admin@example.com')).toBeInTheDocument()
  })

  it('creates a librarian account and refreshes via API', async () => {
    vi.mocked(usersApi.createLibrarianAccount).mockResolvedValue({
      id: 'new-lib',
      displayName: 'New Lib',
      email: 'new@example.com',
      role: ROLES.LIBRARIAN,
      isActive: true,
    })

    renderWithProviders(<UsersPage />, {
      auth: { isAdmin: true, isLibrarian: false, user: { id: 'a', displayName: 'A', email: 'a@x.com', roles: [ROLES.ADMIN] } },
    })

    await screen.findByText('Active Librarian')
    await userEvent.click(screen.getByRole('button', { name: 'Create librarian' }))
    await userEvent.type(screen.getByLabelText(/display name/i), 'New Lib')
    await userEvent.type(screen.getByLabelText(/^email$/i), 'new@example.com')
    await userEvent.type(screen.getByLabelText(/initial password/i), 'StrongPass123!')
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    await waitFor(() => {
      expect(usersApi.createLibrarianAccount).toHaveBeenCalledWith({
        displayName: 'New Lib',
        email: 'new@example.com',
        password: 'StrongPass123!',
      })
    })
  })

  it('deactivates an active librarian account', async () => {
    vi.mocked(usersApi.deactivateSystemAccount).mockResolvedValue()

    renderWithProviders(<UsersPage />, {
      auth: { isAdmin: true, isLibrarian: false, user: { id: 'a', displayName: 'A', email: 'a@x.com', roles: [ROLES.ADMIN] } },
    })

    await screen.findByText('Active Librarian')
    await userEvent.click(screen.getByRole('button', { name: 'Deactivate' }))
    const dialog = screen.getByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Deactivate' }))

    await waitFor(() => {
      expect(usersApi.deactivateSystemAccount).toHaveBeenCalledWith('lib-1')
    })
  })
})