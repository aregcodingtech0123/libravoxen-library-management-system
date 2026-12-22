import { describe, expect, it } from 'vitest'
import { getProblemMessage, getValidationErrors } from './errors'

describe('API error helpers', () => {
  it('formats validation errors from ProblemDetails', () => {
    const errors = getValidationErrors({
      errors: {
        Email: ['The Email field is not a valid e-mail address.'],
      },
    })
    expect(errors.email).toContain('e-mail')
  })

  it('uses detail when present', () => {
    expect(
      getProblemMessage({
        detail: 'Cannot delete a book that has loan history.',
      }),
    ).toBe('Cannot delete a book that has loan history.')
  })
})