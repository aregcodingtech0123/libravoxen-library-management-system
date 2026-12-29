import { apiClient } from '../../lib/api/client'
import type {
  AuthorDto,
  CategoryDto,
  LanguageDto,
  PagedResult,
  PublisherDto,
} from '../../types/api'

export interface CreateAuthorRequest {
  displayName: string
}

export type UpdateAuthorRequest = CreateAuthorRequest

export interface CreatePublisherRequest {
  name: string
}

export type UpdatePublisherRequest = CreatePublisherRequest

export interface CreateCategoryRequest {
  name: string
  parentCategoryId?: string | null
  sortOrder?: number
}

export interface UpdateCategoryRequest {
  name: string
  sortOrder: number
}

export interface MoveCategoryParentRequest {
  parentCategoryId: string | null
}

export async function listAuthors(params: {
  page?: number
  pageSize?: number
}): Promise<PagedResult<AuthorDto>> {
  const { data } = await apiClient.get<PagedResult<AuthorDto>>('/api/authors', { params })
  return data
}

export async function getAuthor(id: string): Promise<AuthorDto> {
  const { data } = await apiClient.get<AuthorDto>(`/api/authors/${id}`)
  return data
}

export async function createAuthor(request: CreateAuthorRequest): Promise<AuthorDto> {
  const { data } = await apiClient.post<AuthorDto>('/api/authors', request)
  return data
}

export async function updateAuthor(id: string, request: UpdateAuthorRequest): Promise<AuthorDto> {
  const { data } = await apiClient.put<AuthorDto>(`/api/authors/${id}`, request)
  return data
}

export async function deleteAuthor(id: string): Promise<void> {
  await apiClient.delete(`/api/authors/${id}`)
}

export async function listPublishers(params: {
  page?: number
  pageSize?: number
}): Promise<PagedResult<PublisherDto>> {
  const { data } = await apiClient.get<PagedResult<PublisherDto>>('/api/publishers', { params })
  return data
}

export async function createPublisher(request: CreatePublisherRequest): Promise<PublisherDto> {
  const { data } = await apiClient.post<PublisherDto>('/api/publishers', request)
  return data
}

export async function updatePublisher(
  id: string,
  request: UpdatePublisherRequest,
): Promise<PublisherDto> {
  const { data } = await apiClient.put<PublisherDto>(`/api/publishers/${id}`, request)
  return data
}

export async function deletePublisher(id: string): Promise<void> {
  await apiClient.delete(`/api/publishers/${id}`)
}

export async function listCategories(params: {
  page?: number
  pageSize?: number
  parentCategoryId?: string | null
  filterByParent?: boolean
}): Promise<PagedResult<CategoryDto>> {
  const { data } = await apiClient.get<PagedResult<CategoryDto>>('/api/categories', { params })
  return data
}

export async function listAllCategories(pageSize = 100): Promise<CategoryDto[]> {
  const items: CategoryDto[] = []
  let page = 1
  for (;;) {
    const result = await listCategories({ page, pageSize })
    items.push(...result.items)
    if (page >= result.totalPages) break
    page += 1
  }
  return items
}

export async function createCategory(request: CreateCategoryRequest): Promise<CategoryDto> {
  const { data } = await apiClient.post<CategoryDto>('/api/categories', request)
  return data
}

export async function updateCategory(
  id: string,
  request: UpdateCategoryRequest,
): Promise<CategoryDto> {
  const { data } = await apiClient.put<CategoryDto>(`/api/categories/${id}`, request)
  return data
}

export async function moveCategoryParent(
  id: string,
  request: MoveCategoryParentRequest,
): Promise<CategoryDto> {
  const { data } = await apiClient.patch<CategoryDto>(`/api/categories/${id}/parent`, request)
  return data
}

export async function deactivateCategory(id: string): Promise<void> {
  await apiClient.patch(`/api/categories/${id}/deactivate`)
}

export async function reactivateCategory(id: string): Promise<void> {
  await apiClient.patch(`/api/categories/${id}/reactivate`)
}

export async function listLanguages(): Promise<LanguageDto[]> {
  const { data } = await apiClient.get<LanguageDto[]>('/api/languages')
  return data
}