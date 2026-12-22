import type { ReactNode } from 'react'
import { userHasRole } from '../../features/auth/authUtils'
import { useAuth } from '../../features/auth/useAuth'
import { AccessDeniedPage } from './AccessDeniedPage'

interface RequireRoleProps {
  role: string
  children: ReactNode
}

export function RequireRole({ role, children }: RequireRoleProps) {
  const { user } = useAuth()

  if (!userHasRole(user, role)) {
    return <AccessDeniedPage />
  }

  return <>{children}</>
}