import type { BookDto } from '../../types/api'

export function formatAuthorsCell(
  book: Pick<BookDto, 'authors' | 'bibliographicIncomplete'>,
): string {
  const sorted = [...book.authors].sort((a, b) => a.authorOrder - b.authorOrder)
  if (sorted.length === 0) return book.bibliographicIncomplete ? '(incomplete)' : '—'
  const primary = sorted[0]!.displayName
  if (sorted.length === 1) return primary
  return `${primary} +${sorted.length - 1}`
}