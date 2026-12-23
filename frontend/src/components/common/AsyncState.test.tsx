import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../lib/api/errors'
import { ErrorBlock } from './AsyncState'

describe('ErrorBlock', () => {
  it('renders access denied panel for 403 responses', () => {
    render(
      <MemoryRouter>
        <ErrorBlock error={new ApiError('Admin only', 403)} />
      </MemoryRouter>,
    )
    expect(screen.getByRole('heading', { name: /access denied/i })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /back to dashboard/i })).toBeInTheDocument()
  })

  it('invokes retry handler for other errors', async () => {
    const onRetry = vi.fn()
    render(<ErrorBlock error={new ApiError('Server error', 500)} onRetry={onRetry} />)
    await userEvent.click(screen.getByRole('button', { name: /try again/i }))
    expect(onRetry).toHaveBeenCalledTimes(1)
  })
})