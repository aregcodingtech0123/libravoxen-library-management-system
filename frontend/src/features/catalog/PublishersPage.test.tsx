import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import * as catalogApi from './catalogApi'
import { PublishersPage } from './PublishersPage'

vi.mock('./catalogApi')

describe('PublishersPage', () => {
  it('refetches list once after create', async () => {
    vi.mocked(catalogApi.listPublishers).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.createPublisher).mockResolvedValue({
      id: 'p1',
      name: 'New Publisher',
    })

    const user = userEvent.setup()
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter>
          <PublishersPage />
        </MemoryRouter>
      </QueryClientProvider>,
    )

    await user.click(screen.getByRole('button', { name: 'Add publisher' }))
    await user.type(screen.getByLabelText(/name/i), 'New Publisher')
    await user.click(screen.getByRole('button', { name: 'Create' }))

    await vi.waitFor(() => {
      expect(catalogApi.listPublishers).toHaveBeenCalledTimes(2)
    })
  })
})