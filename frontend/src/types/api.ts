export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface BookAuthorOnBookDto {
  id: string
  displayName: string
  authorOrder: number
  isPrimary: boolean
}

export interface BookCategoryOnBookDto {
  id: string
  name: string
  parentCategoryId: string | null
}

export interface BookPublisherSummaryDto {
  id: string
  name: string
}

export interface BookLanguageSummaryDto {
  id: string
  isoCode: string
  displayName: string
}

export interface BookDto {
  id: string
  title: string
  isbn: string
  publicationYear: number | null
  publisherId: string | null
  publisher: BookPublisherSummaryDto | null
  languageId: string
  language: BookLanguageSummaryDto
  authors: BookAuthorOnBookDto[]
  categories: BookCategoryOnBookDto[]
  bibliographicIncomplete: boolean
  requiresAuthorReview: boolean
  copyCount: number
}

export interface CreateBookRequest {
  title: string
  isbn: string
  publicationYear?: number | null
  publisherId?: string | null
  languageId: string
  authorIds: string[]
  categoryIds: string[]
  bibliographicIncomplete?: boolean
}

export type UpdateBookRequest = CreateBookRequest

export interface BookCopyDto {
  id: string
  bookId: string
  barcode: string
}

export interface CreateBookCopyRequest {
  barcode: string
}

export interface AuthorDto {
  id: string
  displayName: string
}

export interface PublisherDto {
  id: string
  name: string
}

export interface CategoryDto {
  id: string
  parentCategoryId: string | null
  name: string
  sortOrder: number
  isActive: boolean
}

export interface LanguageDto {
  id: string
  isoCode: string
  displayName: string
  nativeName: string | null
}

export interface MemberDto {
  id: string
  memberNumber: string
  firstName: string
  lastName: string
  email: string
  isActive: boolean
  joinedAtUtc: string
}

export interface CreateMemberRequest {
  memberNumber: string
  firstName: string
  lastName: string
  email: string
}

export type UpdateMemberRequest = CreateMemberRequest

export interface LoanDto {
  id: string
  memberId: string
  bookCopyId: string
  barcode: string
  bookTitle: string
  checkedOutAtUtc: string
  dueAtUtc: string
  returnedAtUtc: string | null
  isActive: boolean
  isOverdue: boolean
}

export interface CheckoutRequest {
  memberId: string
  bookCopyId: string
}

export interface LoanListParams {
  page?: number
  pageSize?: number
  memberId?: string
  bookCopyId?: string
  activeOnly?: boolean
  overdueOnly?: boolean
}

export interface PaginationParams {
  page?: number
  pageSize?: number
}

export type BookAvailabilityFilter = 'available' | 'unavailable'

export interface BookListParams extends PaginationParams {
  search?: string
  authorId?: string
  publisherId?: string
  publicationYear?: number
  publicationYearFrom?: number
  publicationYearTo?: number
  languageId?: string
  categoryId?: string
  /** Default true on API; set false to search subtree only via exactCategory. */
  includeDescendants?: boolean
  exactCategory?: boolean
  availability?: BookAvailabilityFilter
}