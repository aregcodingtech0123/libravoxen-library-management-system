import { describe, expect, it } from 'vitest'
import { apiClient } from './client'
import { CSRF_HEADER_NAME } from './csrf'

describe('apiClient configuration', () => {
  it('sends cookies on cross-origin and same-origin requests', () => {
    expect(apiClient.defaults.withCredentials).toBe(true)
  })

  it('uses the backend CSRF header name', () => {
    expect(CSRF_HEADER_NAME).toBe('X-CSRF-TOKEN')
  })
})