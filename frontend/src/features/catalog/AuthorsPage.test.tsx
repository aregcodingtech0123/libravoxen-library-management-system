import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import * as catalogApi from './catalogApi'
import { AuthorsPage } from './AuthorsPage'

vi.mock('./catalogApi')

describe('AuthorsPage', () => {
  it('creates author with display name', async () => {
    vi.mocked(catalogApi.listAuthors).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.createAuthor).mockResolvedValue({
      id: 'a1',
      displayName: 'New Author',
    })

    const user = userEvent.setup()
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter>
          <AuthorsPage />
        </MemoryRouter>
      </QueryClientProvider>,
    )

    await user.click(screen.getByRole('button', { name: 'Add author' }))
    await user.type(screen.getByLabelText(/display name/i), 'New Author')
    await user.click(screen.getByRole('button', { name: 'Create' }))

    expect(catalogApi.createAuthor).toHaveBeenCalledWith({ displayName: 'New Author' })

    await vi.waitFor(() => {
      expect(catalogApi.listAuthors).toHaveBeenCalledTimes(2)
    })
  })
})