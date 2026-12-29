import type { CategoryDto } from '../../types/api'

export interface CategoryTreeNode {
  category: CategoryDto
  children: CategoryTreeNode[]
}

export function buildCategoryForest(categories: CategoryDto[]): CategoryTreeNode[] {
  const byParent = new Map<string | null, CategoryDto[]>()
  for (const category of categories) {
    const key = category.parentCategoryId
    const group = byParent.get(key) ?? []
    group.push(category)
    byParent.set(key, group)
  }

  const sortGroup = (items: CategoryDto[]) =>
    [...items].sort((a, b) => a.sortOrder - b.sortOrder || a.name.localeCompare(b.name))

  const build = (parentId: string | null): CategoryTreeNode[] =>
    sortGroup(byParent.get(parentId) ?? []).map((category) => ({
      category,
      children: build(category.id),
    }))

  return build(null)
}

/** Category ids that must not be selectable as a new parent (self + descendants). */
export function collectDescendantIds(
  categories: CategoryDto[],
  rootId: string,
): Set<string> {
  const byParent = new Map<string | null, CategoryDto[]>()
  for (const c of categories) {
    const g = byParent.get(c.parentCategoryId) ?? []
    g.push(c)
    byParent.set(c.parentCategoryId, g)
  }
  const result = new Set<string>([rootId])
  const stack = [rootId]
  while (stack.length > 0) {
    const id = stack.pop()!
    for (const child of byParent.get(id) ?? []) {
      result.add(child.id)
      stack.push(child.id)
    }
  }
  return result
}