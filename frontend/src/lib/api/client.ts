import axios, { type AxiosError, type InternalAxiosRequestConfig } from 'axios'
import {
  CSRF_HEADER_NAME,
  ensureCsrfToken,
  clearCsrfToken,
  isCsrfValidationFailure,
  isMutatingMethod,
} from './csrf'
import { getProblemMessage, parseProblemDetails } from './errors'
import { isLoginRequestUrl, notifyUnauthorized } from './authSession'

const baseURL = import.meta.env.VITE_API_BASE_URL ?? ''

export const apiClient = axios.create({
  baseURL,
  withCredentials: true,
  headers: {
    Accept: 'application/json',
    'Content-Type': 'application/json',
  },
})

apiClient.interceptors.request.use(async (config: InternalAxiosRequestConfig) => {
  if (isMutatingMethod(config.method) && !config.url?.includes('/api/auth/csrf-token')) {
    const token = await ensureCsrfToken()
    config.headers.set(CSRF_HEADER_NAME, token)
  }
  return config
})

apiClient.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const config = error.config
    const status = error.response?.status

    if (config && status === 400 && !config.skipCsrfRetry && !config._csrfRetried) {
      const problem = parseProblemDetails(error.response?.data)
      if (isCsrfValidationFailure(problem?.detail ?? getProblemMessage(problem))) {
        config._csrfRetried = true
        clearCsrfToken()
        await ensureCsrfToken(true)
        return apiClient.request(config)
      }
    }

    if (status === 401 && config && !config.skipAuthRedirect && !isLoginRequestUrl(config.url)) {
      notifyUnauthorized(true)
    }

    return Promise.reject(error)
  },
)

export function resetApiClientCsrfState(): void {
  clearCsrfToken()
}