import { useId, useRef, useState, type KeyboardEvent } from 'react'

export interface OptionListboxItem {
  value: string
  label: string
}

interface OptionListboxProps {
  id: string
  label: string
  options: OptionListboxItem[]
  value: string
  onChange: (value: string) => void
}

export function OptionListbox({ id, label, options, value, onChange }: OptionListboxProps) {
  const listId = useId()
  const selectedIndex = options.findIndex((option) => option.value === value)
  const [open, setOpen] = useState(true)
  const [activeIndex, setActiveIndex] = useState(selectedIndex >= 0 ? selectedIndex : 0)
  const containerRef = useRef<HTMLDivElement>(null)

  const selectedLabel = options.find((option) => option.value === value)?.label

  const openList = () => {
    setActiveIndex(selectedIndex >= 0 ? selectedIndex : 0)
    setOpen(true)
  }

  const selectIndex = (index: number) => {
    const option = options[index]
    if (!option) return
    onChange(option.value)
    setActiveIndex(index)
  }

  const handleKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'Escape') {
      event.preventDefault()
      setOpen(false)
      return
    }
    if (!open) {
      if (event.key === 'ArrowDown' || event.key === 'Enter' || event.key === ' ') {
        event.preventDefault()
        openList()
      }
      return
    }
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setActiveIndex((current) => Math.min(current + 1, Math.max(options.length - 1, 0)))
      return
    }
    if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActiveIndex((current) => Math.max(current - 1, 0))
      return
    }
    if (event.key === 'Enter') {
      event.preventDefault()
      selectIndex(activeIndex)
      return
    }
  }

  if (!open) {
    return (
      <button
        type="button"
        id={id}
        className="w-full rounded border border-slate-300 px-3 py-2 text-left text-sm hover:bg-slate-50"
        aria-haspopup="listbox"
        aria-expanded={false}
        aria-controls={listId}
        onClick={openList}
        onKeyDown={handleKeyDown}
      >
        {selectedLabel ?? `Select ${label.toLowerCase()}`}
      </button>
    )
  }

  return (
    <div
      ref={containerRef}
      id={id}
      role="listbox"
      aria-label={label}
      aria-activedescendant={
        options[activeIndex] ? `${listId}-option-${activeIndex}` : undefined
      }
      tabIndex={0}
      onKeyDown={handleKeyDown}
      className="max-h-40 space-y-1 overflow-y-auto rounded border border-slate-300 p-2 outline-none focus-visible:ring-2 focus-visible:ring-slate-500"
    >
      {options.map((option, index) => (
        <button
          key={option.value}
          id={`${listId}-option-${index}`}
          type="button"
          role="option"
          aria-selected={value === option.value}
          className={[
            'block w-full rounded px-2 py-1 text-left text-sm',
            value === option.value
              ? 'bg-slate-800 text-white'
              : index === activeIndex
                ? 'bg-slate-200'
                : 'hover:bg-slate-100',
          ].join(' ')}
          onClick={() => selectIndex(index)}
          onMouseEnter={() => setActiveIndex(index)}
        >
          {option.label}
        </button>
      ))}
    </div>
  )
}