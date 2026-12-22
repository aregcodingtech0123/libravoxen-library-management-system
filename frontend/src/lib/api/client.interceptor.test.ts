import MockAdapter from 'axios-mock-adapter'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as authSession from './authSession'
import { apiClient } from './client'
import { clearCsrfToken } from './csrf'

describe('apiClient response interceptor', () => {
  let mock: MockAdapter
  let unauthorizedSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    mock = new MockAdapter(apiClient)
    unauthorizedSpy = vi.spyOn(authSession, 'notifyUnauthorized')
    clearCsrfToken()
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ token: 'csrf-refreshed' }),
      }),
    )
  })

  afterEach(() => {
    mock.restore()
    clearCsrfToken()
    unauthorizedSpy.mockRestore()
    vi.unstubAllGlobals()
  })

  it('retries once after recognized CSRF validation failure', async () => {
    let attempts = 0
    mock.onPost('/api/books').reply(() => {
      attempts += 1
      if (attempts === 1) {
        return [
          400,
          {
            status: 400,
            title: 'Bad Request',
            detail:
              'A valid CSRF token is required for this request. Obtain one from GET /api/auth/csrf-token and send it in the X-CSRF-TOKEN header.',
          },
        ]
      }
      return [201, { id: 'book-1', title: 'Ok' }]
    })

    const response = await apiClient.post('/api/books', {
      title: 'T',
      isbn: '1',
      author: 'A',
    })

    expect(response.status).toBe(201)
    expect(attempts).toBe(2)
    expect(fetch).toHaveBeenCalledTimes(2)
  })

  it('does not retry ordinary validation 400 responses', async () => {
    mock.onPost('/api/members').reply(400, {
      status: 400,
      title: 'Bad Request',
      detail: 'Validation failed.',
      errors: { Email: ['Enter a valid email address.'] },
    })

    await expect(
      apiClient.post('/api/members', {
        memberNumber: 'M1',
        firstName: 'A',
        lastName: 'B',
        email: 'bad',
      }),
    ).rejects.toMatchObject({ response: { status: 400 } })

    expect(mock.history.post.length).toBe(1)
  })

  it('notifies unauthorized handler on 401 but not on 403', async () => {
    mock.onGet('/api/books').reply(401, { title: 'Unauthorized', status: 401 })
    await expect(apiClient.get('/api/books')).rejects.toMatchObject({ response: { status: 401 } })
    expect(unauthorizedSpy).toHaveBeenCalledTimes(1)

    unauthorizedSpy.mockClear()
    mock.onGet('/api/users').reply(403, { title: 'Forbidden', status: 403 })
    await expect(apiClient.get('/api/users')).rejects.toMatchObject({ response: { status: 403 } })
    expect(unauthorizedSpy).not.toHaveBeenCalled()
  })

  it('does not notify unauthorized for failed login 401', async () => {
    mock.onPost('/api/auth/login').reply(401, { title: 'Unauthorized', status: 401 })
    await expect(
      apiClient.post(
        '/api/auth/login',
        { email: 'a@b.com', password: 'x' },
        { skipAuthRedirect: true },
      ),
    ).rejects.toMatchObject({ response: { status: 401 } })
    expect(unauthorizedSpy).not.toHaveBeenCalled()
  })
})