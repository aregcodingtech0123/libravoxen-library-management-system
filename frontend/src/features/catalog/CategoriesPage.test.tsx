import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import * as catalogApi from './catalogApi'
import { CategoriesPage } from './CategoriesPage'

vi.mock('./catalogApi')

describe('CategoriesPage', () => {
  it('keeps expand control on the same row as a long category name', async () => {
    const longName =
      'Very Long Category Name That Should Wrap On Narrow Viewports Without Sitting Under The Toggle'
    vi.mocked(catalogApi.listAllCategories).mockResolvedValue([
      {
        id: 'root',
        name: longName,
        parentCategoryId: null,
        sortOrder: 1,
        isActive: true,
      },
      {
        id: 'child',
        name: 'Child',
        parentCategoryId: 'root',
        sortOrder: 1,
        isActive: true,
      },
    ])

    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const { container } = render(
      <QueryClientProvider client={client}>
        <MemoryRouter>
          <CategoriesPage />
        </MemoryRouter>
      </QueryClientProvider>,
    )

    expect(await screen.findByText(longName)).toBeTruthy()
    const toggle = screen.getByRole('button', { expanded: false })
    const nameEl = screen.getByText(longName)
    const row = nameEl.closest('li')
    expect(row).toBeTruthy()
    expect(row?.contains(toggle)).toBe(true)
    expect(nameEl.className).toMatch(/break-words/)
    expect(container.querySelector('.overflow-x-auto')).toBeNull()
  })

  it('refetches category tree once after create', async () => {
    vi.mocked(catalogApi.listAllCategories).mockResolvedValue([])
    vi.mocked(catalogApi.createCategory).mockResolvedValue({
      id: 'c1',
      name: 'New Category',
      parentCategoryId: null,
      sortOrder: 1,
      isActive: true,
    })

    const user = userEvent.setup()
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter>
          <CategoriesPage />
        </MemoryRouter>
      </QueryClientProvider>,
    )

    await user.click(screen.getByRole('button', { name: 'Add root category' }))
    await user.type(screen.getByLabelText(/^name$/i), 'New Category')
    await user.click(screen.getByRole('button', { name: 'Create' }))

    await vi.waitFor(() => {
      expect(catalogApi.listAllCategories).toHaveBeenCalledTimes(2)
    })
  })
})