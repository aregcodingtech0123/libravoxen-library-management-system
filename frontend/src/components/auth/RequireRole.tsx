import type { ReactNode } from 'react'
import { userHasRole } from '../../features/auth/authUtils'
import { useAuth } from '../../features/auth/useAuth'
import { AccessDeniedPanel } from '../common/AccessDeniedPanel'

interface RequireRoleProps {
  role: string
  children: ReactNode
}

export function RequireRole({ role, children }: RequireRoleProps) {
  const { user } = useAuth()

  if (!userHasRole(user, role)) {
    return <AccessDeniedPanel variant="page" />
  }

  return <>{children}</>
}