export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface BookDto {
  id: string
  title: string
  isbn: string
  author: string
  publicationYear: number | null
  copyCount: number
}

export interface BookCopyDto {
  id: string
  bookId: string
  barcode: string
}

export interface CreateBookRequest {
  title: string
  isbn: string
  author: string
  publicationYear?: number | null
}

export type UpdateBookRequest = CreateBookRequest

export interface CreateBookCopyRequest {
  barcode: string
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