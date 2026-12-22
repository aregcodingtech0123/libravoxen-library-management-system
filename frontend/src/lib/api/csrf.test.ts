import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  clearCsrfToken,
  ensureCsrfToken,
  getCsrfTokenSync,
  isCsrfValidationFailure,
  isMutatingMethod,
  CSRF_HEADER_NAME,
} from './csrf'

describe('csrf manager', () => {
  afterEach(() => {
    clearCsrfToken()
    vi.unstubAllGlobals()
  })

  it('stores CSRF token in memory only', async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({ token: 'csrf-token-123' }),
    })
    vi.stubGlobal('fetch', fetchMock)

    const token = await ensureCsrfToken()
    expect(token).toBe('csrf-token-123')
    expect(getCsrfTokenSync()).toBe('csrf-token-123')
    expect(localStorage.length).toBe(0)
    expect(sessionStorage.length).toBe(0)
  })

  it('reuses in-memory token until cleared', async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({ token: 'reuse-me' }),
    })
    vi.stubGlobal('fetch', fetchMock)

    await ensureCsrfToken()
    await ensureCsrfToken()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('identifies mutating HTTP methods', () => {
    expect(isMutatingMethod('post')).toBe(true)
    expect(isMutatingMethod('GET')).toBe(false)
  })

  it('detects backend CSRF validation failures from problem detail', () => {
    expect(
      isCsrfValidationFailure(
        'A valid CSRF token is required for this request. Obtain one from GET /api/auth/csrf-token and send it in the X-CSRF-TOKEN header.',
      ),
    ).toBe(true)
    expect(isCsrfValidationFailure('Validation failed.')).toBe(false)
  })

  it('exports expected header name', () => {
    expect(CSRF_HEADER_NAME).toBe('X-CSRF-TOKEN')
  })
})