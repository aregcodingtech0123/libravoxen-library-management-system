import { apiClient } from '../../lib/api/client'
import type {
  CreateMemberRequest,
  MemberDto,
  PagedResult,
  PaginationParams,
  UpdateMemberRequest,
} from '../../types/api'

export async function listMembers(
  params: PaginationParams = {},
): Promise<PagedResult<MemberDto>> {
  const { data } = await apiClient.get<PagedResult<MemberDto>>('/api/members', { params })
  return data
}

export async function createMember(request: CreateMemberRequest): Promise<MemberDto> {
  const { data } = await apiClient.post<MemberDto>('/api/members', request)
  return data
}

export async function updateMember(
  id: string,
  request: UpdateMemberRequest,
): Promise<MemberDto> {
  const { data } = await apiClient.put<MemberDto>(`/api/members/${id}`, request)
  return data
}

export async function deactivateMember(id: string): Promise<void> {
  await apiClient.delete(`/api/members/${id}`)
}