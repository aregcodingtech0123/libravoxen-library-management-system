import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, MemoryRouter, Route, Routes, RouterProvider } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import * as catalogApi from '../catalog/catalogApi'
import { BooksPage } from './BooksPage'
import { formatAuthorsCell } from './formatAuthorsCell'
import * as booksApi from './booksApi'

vi.mock('./booksApi')
vi.mock('../catalog/catalogApi')

function renderBooks() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <BooksPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('BooksPage', () => {
  it('shows primary author and extra count in list', async () => {
    vi.mocked(catalogApi.listLanguages).mockResolvedValue([
      { id: 'lang-1', isoCode: 'und', displayName: 'Undetermined', nativeName: null },
    ])
    vi.mocked(catalogApi.listAuthors).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listPublishers).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listCategories).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })

    vi.mocked(booksApi.listBooks).mockResolvedValue({
      items: [
        {
          id: 'b1',
          title: 'Sample',
          isbn: '978-1',
          publicationYear: null,
          publisherId: null,
          publisher: null,
          languageId: 'lang-1',
          language: { id: 'lang-1', isoCode: 'und', displayName: 'Undetermined' },
          authors: [
            { id: 'a1', displayName: 'Primary', authorOrder: 1, isPrimary: true },
            { id: 'a2', displayName: 'Second', authorOrder: 2, isPrimary: false },
          ],
          categories: [{ id: 'c1', name: 'Fiction', parentCategoryId: null }],
          bibliographicIncomplete: false,
          requiresAuthorReview: false,
          copyCount: 0,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    })

    renderBooks()
    expect(await screen.findByText('Primary +1')).toBeTruthy()
    expect(screen.getByText('Fiction')).toBeTruthy()
    expect(screen.getByText('und')).toBeTruthy()
  })

  it('passes debounced search to listBooks', async () => {
    vi.mocked(catalogApi.listLanguages).mockResolvedValue([])
    vi.mocked(catalogApi.listAuthors).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listPublishers).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listCategories).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(booksApi.listBooks).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
    })

    const user = userEvent.setup()
    renderBooks()
    const input = screen.getByPlaceholderText('Title or ISBN')
    await user.type(input, 'hobbit')
    await vi.waitFor(
      () => {
        expect(booksApi.listBooks).toHaveBeenCalledWith(
          expect.objectContaining({ search: 'hobbit' }),
        )
      },
      { timeout: 800 },
    )
  })

  it('initializes search input from URL query string', async () => {
    vi.mocked(catalogApi.listLanguages).mockResolvedValue([])
    vi.mocked(catalogApi.listAuthors).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listPublishers).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listCategories).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(booksApi.listBooks).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
    })

    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={['/books?search=from-url']}>
          <Routes>
            <Route path="/books" element={<BooksPage />} />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    )

    expect(await screen.findByDisplayValue('from-url')).toBeTruthy()
  })

  it('does not list books when publication year range is invalid', async () => {
    vi.mocked(catalogApi.listLanguages).mockResolvedValue([])
    vi.mocked(catalogApi.listAuthors).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listPublishers).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listCategories).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(booksApi.listBooks).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
    })

    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={['/books?publicationYearFrom=2020&publicationYearTo=2010']}>
          <Routes>
            <Route path="/books" element={<BooksPage />} />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    )

    expect(await screen.findByRole('alert')).toHaveTextContent(/year from/i)
    expect(booksApi.listBooks).not.toHaveBeenCalled()
  })

  it('lists books once after correcting an invalid publication year range', async () => {
    vi.mocked(catalogApi.listLanguages).mockResolvedValue([])
    vi.mocked(catalogApi.listAuthors).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listPublishers).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listCategories).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(booksApi.listBooks).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
    })

    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const router = createMemoryRouter([{ path: '/books', element: <BooksPage /> }], {
      initialEntries: ['/books?publicationYearFrom=2020&publicationYearTo=2010'],
    })
    render(
      <QueryClientProvider client={client}>
        <RouterProvider router={router} />
      </QueryClientProvider>,
    )

    expect(await screen.findByRole('alert')).toHaveTextContent(/year from/i)
    expect(booksApi.listBooks).not.toHaveBeenCalled()

    const yearTo = screen.getByRole('spinbutton', { name: /year to/i })
    fireEvent.change(yearTo, { target: { value: '2025' } })

    await vi.waitFor(() => {
      expect(booksApi.listBooks).toHaveBeenCalledTimes(1)
    })
    expect(booksApi.listBooks).toHaveBeenCalledWith(
      expect.objectContaining({
        publicationYearFrom: 2020,
        publicationYearTo: 2025,
      }),
    )
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('pushes filter changes onto history so Back restores prior state', async () => {
    vi.mocked(catalogApi.listLanguages).mockResolvedValue([])
    vi.mocked(catalogApi.listAuthors).mockResolvedValue({
      items: [{ id: 'a1', displayName: 'Author One' }],
      page: 1,
      pageSize: 100,
      totalCount: 1,
      totalPages: 1,
    })
    vi.mocked(catalogApi.listPublishers).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(catalogApi.listCategories).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    })
    vi.mocked(booksApi.listBooks).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      totalPages: 0,
    })

    const user = userEvent.setup()
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const router = createMemoryRouter([{ path: '/books', element: <BooksPage /> }], {
      initialEntries: ['/books'],
    })
    render(
      <QueryClientProvider client={client}>
        <RouterProvider router={router} />
      </QueryClientProvider>,
    )

    const authorSelect = await screen.findByRole('combobox', { name: /author/i })
    await vi.waitFor(() => {
      expect(screen.getByRole('option', { name: 'Author One' })).toBeTruthy()
    })
    await user.selectOptions(authorSelect, 'a1')
    expect(router.state.location.search).toContain('authorId=a1')

    await router.navigate(-1)
    expect(router.state.location.search).not.toContain('authorId=a1')
  })
})

describe('formatAuthorsCell', () => {
  it('formats multi-author display', () => {
    expect(
      formatAuthorsCell({
        authors: [
          { id: '1', displayName: 'A', authorOrder: 1, isPrimary: true },
          { id: '2', displayName: 'B', authorOrder: 2, isPrimary: false },
        ],
        bibliographicIncomplete: false,
      }),
    ).toBe('A +1')
  })
})