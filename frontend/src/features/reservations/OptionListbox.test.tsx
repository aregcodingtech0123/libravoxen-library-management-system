import { fireEvent, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '../../test/testUtils'
import { OptionListbox } from './OptionListbox'

const options = [
  { value: '11111111-1111-4111-8111-111111111111', label: 'First option' },
  { value: '22222222-2222-4222-8222-222222222222', label: 'Second option' },
]

describe('OptionListbox', () => {
  it('selects an option with arrow keys and Enter', () => {
    const onChange = vi.fn()
    renderWithProviders(
      <OptionListbox
        id="test-listbox"
        label="Member"
        options={options}
        value=""
        onChange={onChange}
      />,
    )

    const listbox = screen.getByRole('listbox', { name: 'Member' })
    fireEvent.keyDown(listbox, { key: 'Enter' })
    expect(onChange).toHaveBeenCalledWith(options[0].value)

    onChange.mockClear()
    fireEvent.keyDown(listbox, { key: 'ArrowDown' })
    fireEvent.keyDown(listbox, { key: 'Enter' })
    expect(onChange).toHaveBeenCalledWith(options[1].value)
  })

  it('collapses on Escape and reopens from the trigger', () => {
    renderWithProviders(
      <OptionListbox
        id="test-listbox"
        label="Member"
        options={options}
        value={options[0].value}
        onChange={() => undefined}
      />,
    )

    const listbox = screen.getByRole('listbox', { name: 'Member' })
    fireEvent.keyDown(listbox, { key: 'Escape' })
    expect(screen.queryByRole('listbox', { name: 'Member' })).toBeNull()
    expect(screen.getByRole('button', { name: 'First option' })).toBeInTheDocument()

    fireEvent.keyDown(screen.getByRole('button', { name: 'First option' }), { key: 'Enter' })
    expect(screen.getByRole('listbox', { name: 'Member' })).toBeInTheDocument()
  })
})