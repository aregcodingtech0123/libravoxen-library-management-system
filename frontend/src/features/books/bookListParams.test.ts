import { describe, expect, it } from 'vitest'
import {
  bookListParamsFromSearchParams,
  getPublicationYearRangeError,
  searchParamsFromBookListParams,
} from './bookListParams'

describe('bookListParams', () => {
  it('round-trips search and filters in URL', () => {
    const params = searchParamsFromBookListParams({
      search: 'dune',
      authorId: 'a1',
      availability: 'available',
      exactCategory: true,
      page: 2,
    })
    const parsed = bookListParamsFromSearchParams(params)
    expect(parsed.search).toBe('dune')
    expect(parsed.authorId).toBe('a1')
    expect(parsed.availability).toBe('available')
    expect(parsed.exactCategory).toBe(true)
    expect(parsed.page).toBe(2)
  })

  it('flags inverted publication year range', () => {
    expect(
      getPublicationYearRangeError({ publicationYearFrom: 2020, publicationYearTo: 2010 }),
    ).toMatch(/year from/i)
    expect(getPublicationYearRangeError({ publicationYearFrom: 2000, publicationYearTo: 2020 })).toBeNull()
    expect(getPublicationYearRangeError({ publicationYearFrom: 2000 })).toBeNull()
  })
})