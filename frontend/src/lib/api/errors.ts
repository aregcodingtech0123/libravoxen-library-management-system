import { isAxiosError } from 'axios'

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  traceId?: string
  errors?: Record<string, string[]>
}

export class ApiError extends Error {
  readonly status?: number
  readonly problem?: ProblemDetails

  constructor(message: string, status?: number, problem?: ProblemDetails) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

export function parseProblemDetails(data: unknown): ProblemDetails | undefined {
  if (!data || typeof data !== 'object') return undefined
  return data as ProblemDetails
}

export function getProblemMessage(problem: ProblemDetails | undefined): string {
  if (!problem) return 'An unexpected error occurred.'
  if (problem.detail) return problem.detail
  if (problem.errors) {
    const messages = Object.values(problem.errors).flat()
    if (messages.length > 0) return messages.join(' ')
  }
  return problem.title ?? 'Request failed.'
}

export function getValidationErrors(
  problem: ProblemDetails | undefined,
): Record<string, string> {
  if (!problem?.errors) return {}
  const result: Record<string, string> = {}
  for (const [key, messages] of Object.entries(problem.errors)) {
    if (messages.length > 0) {
      const field = key === '' ? '_form' : key.charAt(0).toLowerCase() + key.slice(1)
      result[field] = messages[0]
    }
  }
  return result
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error
  if (isAxiosError(error)) {
    if (error.code === 'ERR_NETWORK') {
      return new ApiError(
        'Unable to reach the server. Check that the API is running and try again.',
      )
    }
    const problem = parseProblemDetails(error.response?.data)
    const status = error.response?.status
    return new ApiError(getProblemMessage(problem), status, problem)
  }
  if (error instanceof Error) return new ApiError(error.message)
  return new ApiError('An unexpected error occurred.')
}