import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { RouteLoadingFallback } from './RouteLoadingFallback'

describe('RouteLoadingFallback', () => {
  it('renders accessible loading status', () => {
    render(<RouteLoadingFallback />)
    expect(screen.getByRole('status')).toHaveTextContent(/loading page/i)
  })
})