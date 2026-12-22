import type { CurrentUser } from '../../types/auth'
import { ROLES } from '../../types/auth'

export function userHasRole(user: CurrentUser | null, role: string): boolean {
  return user?.roles.includes(role) ?? false
}

export function isAdmin(user: CurrentUser | null): boolean {
  return userHasRole(user, ROLES.ADMIN)
}

export function isLibrarian(user: CurrentUser | null): boolean {
  return userHasRole(user, ROLES.LIBRARIAN)
}

export function getPrimaryRole(user: CurrentUser | null): string | null {
  if (!user || user.roles.length === 0) return null
  if (user.roles.includes(ROLES.ADMIN)) return ROLES.ADMIN
  return user.roles[0]
}

export function isSafeInternalPath(path: string | undefined): boolean {
  if (!path || !path.startsWith('/')) return false
  if (path.startsWith('//')) return false
  if (path.startsWith('/login')) return false
  return true
}