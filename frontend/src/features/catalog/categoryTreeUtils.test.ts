import { describe, expect, it } from 'vitest'
import { buildCategoryForest, collectDescendantIds } from './categoryTreeUtils'
import type { CategoryDto } from '../../types/api'

const categories: CategoryDto[] = [
  { id: 'root', parentCategoryId: null, name: 'Root', sortOrder: 0, isActive: true },
  { id: 'child', parentCategoryId: 'root', name: 'Child', sortOrder: 0, isActive: true },
  { id: 'grand', parentCategoryId: 'child', name: 'Grand', sortOrder: 0, isActive: false },
]

describe('categoryTreeUtils', () => {
  it('builds forest with nested children', () => {
    const forest = buildCategoryForest(categories)
    expect(forest).toHaveLength(1)
    expect(forest[0]!.children[0]!.children[0]!.category.id).toBe('grand')
  })

  it('collectDescendantIds includes self and descendants', () => {
    const ids = collectDescendantIds(categories, 'root')
    expect(ids.has('root')).toBe(true)
    expect(ids.has('child')).toBe(true)
    expect(ids.has('grand')).toBe(true)
  })
})