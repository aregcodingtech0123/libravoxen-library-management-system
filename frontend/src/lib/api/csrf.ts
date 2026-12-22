import type { CsrfTokenResponse } from '../../types/auth'

export const CSRF_HEADER_NAME = 'X-CSRF-TOKEN'

const MUTATING_METHODS = new Set(['post', 'put', 'patch', 'delete'])

let requestToken: string | null = null
let inflight: Promise<string> | null = null

function getApiBase(): string {
  return import.meta.env.VITE_API_BASE_URL ?? ''
}

export function clearCsrfToken(): void {
  requestToken = null
  inflight = null
}

export function getCsrfTokenSync(): string | null {
  return requestToken
}

export async function ensureCsrfToken(forceRefresh = false): Promise<string> {
  if (!forceRefresh && requestToken) {
    return requestToken
  }

  if (!forceRefresh && inflight) {
    return inflight
  }

  inflight = (async () => {
    const response = await fetch(`${getApiBase()}/api/auth/csrf-token`, {
      method: 'GET',
      credentials: 'include',
      headers: { Accept: 'application/json' },
    })
    if (!response.ok) {
      throw new Error('Failed to obtain CSRF token.')
    }
    const data = (await response.json()) as CsrfTokenResponse
    if (!data.token) {
      throw new Error('CSRF token response was empty.')
    }
    requestToken = data.token
    return data.token
  })()

  try {
    return await inflight
  } finally {
    inflight = null
  }
}

export function isMutatingMethod(method: string | undefined): boolean {
  return MUTATING_METHODS.has((method ?? 'get').toLowerCase())
}

export function isCsrfValidationFailure(detail: string | undefined): boolean {
  if (!detail) return false
  return detail.toLowerCase().includes('csrf token')
}