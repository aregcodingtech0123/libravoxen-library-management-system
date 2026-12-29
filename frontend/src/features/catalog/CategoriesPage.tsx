import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError, getValidationErrors, type ApiError } from '../../lib/api/errors'
import {
  categoryFormSchema,
  moveCategoryParentSchema,
  type CategoryFormValues,
  type MoveCategoryParentFormValues,
} from '../../lib/validation/catalogSchemas'
import type { CategoryDto } from '../../types/api'
import { buildCategoryForest, collectDescendantIds, type CategoryTreeNode } from './categoryTreeUtils'
import {
  useCategoriesTree,
  useCreateCategory,
  useDeactivateCategory,
  useMoveCategoryParent,
  useReactivateCategory,
  useUpdateCategory,
} from './useCategories'

export function CategoriesPage() {
  const treeQuery = useCategoriesTree()
  const [expanded, setExpanded] = useState<Set<string>>(new Set())
  const [createOpen, setCreateOpen] = useState(false)
  const [createParentId, setCreateParentId] = useState<string | null>(null)
  const [editTarget, setEditTarget] = useState<CategoryDto | null>(null)
  const [moveTarget, setMoveTarget] = useState<CategoryDto | null>(null)
  const [actionError, setActionError] = useState<ApiError | null>(null)
  const [deactivateTarget, setDeactivateTarget] = useState<CategoryDto | null>(null)

  const createMutation = useCreateCategory()
  const updateMutation = useUpdateCategory()
  const moveMutation = useMoveCategoryParent()
  const deactivateMutation = useDeactivateCategory()
  const reactivateMutation = useReactivateCategory()

  const forest = useMemo(
    () => (treeQuery.data ? buildCategoryForest(treeQuery.data) : []),
    [treeQuery.data],
  )

  const allCategories = treeQuery.data ?? []

  const toggleExpanded = (id: string) => {
    setExpanded((prev) => {
      const next = new Set(prev)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">
          Hierarchical catalog categories. Deactivation preserves book assignments; inactive
          categories remain visible here for staff management.
        </p>
        <button
          type="button"
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700"
          onClick={() => {
            createMutation.reset()
            setCreateParentId(null)
            setCreateOpen(true)
          }}
        >
          Add root category
        </button>
      </div>

      {treeQuery.isLoading ? <LoadingBlock /> : null}
      {treeQuery.isError ? (
        <ErrorBlock error={treeQuery.error} onRetry={() => void treeQuery.refetch()} />
      ) : null}

      {treeQuery.data ? (
        forest.length === 0 ? (
          <EmptyBlock message="No categories yet." />
        ) : (
          <ul className="space-y-1 rounded-lg border border-slate-200 bg-white p-3">
            {forest.map((node) => (
              <CategoryTreeRow
                key={node.category.id}
                node={node}
                depth={0}
                expanded={expanded}
                onToggle={toggleExpanded}
                onAddChild={(parentId) => {
                  createMutation.reset()
                  setCreateParentId(parentId)
                  setCreateOpen(true)
                }}
                onEdit={(c) => {
                  updateMutation.reset()
                  setEditTarget(c)
                }}
                onMove={(c) => {
                  moveMutation.reset()
                  setMoveTarget(c)
                }}
                onDeactivate={(c) => {
                  setActionError(null)
                  setDeactivateTarget(c)
                }}
                onReactivate={async (c) => {
                  setActionError(null)
                  try {
                    await reactivateMutation.mutateAsync(c.id)
                  } catch (err) {
                    setActionError(toApiError(err))
                  }
                }}
              />
            ))}
          </ul>
        )
      ) : null}

      {actionError ? (
        <p className="mt-3 text-sm text-red-600" role="alert">
          {actionError.message}
        </p>
      ) : null}

      <CategoryFormModal
        title={createParentId ? 'Add child category' : 'Add root category'}
        open={createOpen}
        parentCategoryId={createParentId}
        allCategories={allCategories}
        submitLabel="Create"
        onClose={() => setCreateOpen(false)}
        isPending={createMutation.isPending}
        apiError={createMutation.error ? toApiError(createMutation.error) : null}
        onSubmit={async (values) => {
          try {
            await createMutation.mutateAsync({
              name: values.name,
              sortOrder: values.sortOrder,
              parentCategoryId: createParentId,
            })
            setCreateOpen(false)
            if (createParentId) {
              setExpanded((e) => new Set(e).add(createParentId))
            }
          } catch {
            /* */
          }
        }}
      />

      <CategoryFormModal
        title="Edit category"
        open={Boolean(editTarget)}
        initial={editTarget}
        allCategories={allCategories}
        submitLabel="Save"
        onClose={() => setEditTarget(null)}
        isPending={updateMutation.isPending}
        apiError={updateMutation.error ? toApiError(updateMutation.error) : null}
        onSubmit={async (values) => {
          if (!editTarget) return
          try {
            await updateMutation.mutateAsync({
              id: editTarget.id,
              request: { name: values.name, sortOrder: values.sortOrder },
            })
            setEditTarget(null)
          } catch {
            /* */
          }
        }}
      />

      <Modal
        title="Deactivate category"
        open={Boolean(deactivateTarget)}
        onClose={() => setDeactivateTarget(null)}
      >
        <p className="text-sm text-slate-700">
          Deactivate <strong>{deactivateTarget?.name}</strong>? Existing book assignments are
          preserved; the category will be hidden from assignment pickers.
        </p>
        <div className="mt-4 flex justify-end gap-2">
          <button
            type="button"
            className="rounded border border-slate-300 px-4 py-2 text-sm"
            onClick={() => setDeactivateTarget(null)}
          >
            Cancel
          </button>
          <button
            type="button"
            disabled={deactivateMutation.isPending}
            className="rounded bg-red-700 px-4 py-2 text-sm text-white disabled:opacity-50"
            onClick={() => {
              if (!deactivateTarget) return
              void (async () => {
                setActionError(null)
                try {
                  await deactivateMutation.mutateAsync(deactivateTarget.id)
                  setDeactivateTarget(null)
                } catch (err) {
                  setActionError(toApiError(err))
                }
              })()
            }}
          >
            Deactivate
          </button>
        </div>
      </Modal>

      <MoveParentModal
        category={moveTarget}
        allCategories={allCategories}
        open={Boolean(moveTarget)}
        onClose={() => setMoveTarget(null)}
        isPending={moveMutation.isPending}
        apiError={moveMutation.error ? toApiError(moveMutation.error) : null}
        onSubmit={async (values) => {
          if (!moveTarget) return
          try {
            await moveMutation.mutateAsync({
              id: moveTarget.id,
              request: { parentCategoryId: values.parentCategoryId },
            })
            setMoveTarget(null)
          } catch {
            /* */
          }
        }}
      />
    </div>
  )
}

function CategoryTreeRow({
  node,
  depth,
  expanded,
  onToggle,
  onAddChild,
  onEdit,
  onMove,
  onDeactivate,
  onReactivate,
}: {
  node: CategoryTreeNode
  depth: number
  expanded: Set<string>
  onToggle: (id: string) => void
  onAddChild: (parentId: string) => void
  onEdit: (c: CategoryDto) => void
  onMove: (c: CategoryDto) => void
  onDeactivate: (c: CategoryDto) => void
  onReactivate: (c: CategoryDto) => void
}) {
  const { category, children } = node
  const hasChildren = children.length > 0
  const isOpen = expanded.has(category.id)

  return (
    <li className="min-w-0">
      <div className="py-1 text-sm" style={{ paddingLeft: `${depth * 1.25}rem` }}>
        <div className="flex min-w-0 items-start gap-2">
          {hasChildren ? (
            <button
              type="button"
              className="mt-0.5 w-6 shrink-0 rounded border border-slate-300 text-xs"
              aria-expanded={isOpen}
              onClick={() => onToggle(category.id)}
            >
              {isOpen ? '−' : '+'}
            </button>
          ) : (
            <span className="mt-0.5 inline-block w-6 shrink-0" aria-hidden />
          )}
          <div className="min-w-0 flex-1">
            <div className="flex min-w-0 flex-wrap items-baseline gap-x-2 gap-y-1">
              <span
                className={
                  category.isActive
                    ? 'min-w-0 break-words font-medium text-slate-900'
                    : 'min-w-0 break-words text-slate-500 line-through'
                }
              >
                {category.name}
              </span>
              {!category.isActive ? (
                <span className="shrink-0 rounded bg-slate-200 px-1.5 py-0.5 text-xs text-slate-700">
                  Inactive
                </span>
              ) : null}
              <span className="shrink-0 text-xs text-slate-400">order {category.sortOrder}</span>
            </div>
            <div className="mt-1 flex flex-wrap gap-2">
              <button type="button" className="text-xs underline" onClick={() => onAddChild(category.id)}>
                Add child
              </button>
              <button type="button" className="text-xs underline" onClick={() => onEdit(category)}>
                Edit
              </button>
              <button type="button" className="text-xs underline" onClick={() => onMove(category)}>
                Move
              </button>
              {category.isActive ? (
                <button
                  type="button"
                  className="text-xs text-red-700 underline"
                  onClick={() => onDeactivate(category)}
                >
                  Deactivate
                </button>
              ) : (
                <button
                  type="button"
                  className="text-xs text-green-800 underline"
                  onClick={() => onReactivate(category)}
                >
                  Reactivate
                </button>
              )}
            </div>
          </div>
        </div>
      </div>
      {hasChildren && isOpen ? (
        <ul>
          {children.map((child) => (
            <CategoryTreeRow
              key={child.category.id}
              node={child}
              depth={depth + 1}
              expanded={expanded}
              onToggle={onToggle}
              onAddChild={onAddChild}
              onEdit={onEdit}
              onMove={onMove}
              onDeactivate={onDeactivate}
              onReactivate={onReactivate}
            />
          ))}
        </ul>
      ) : null}
    </li>
  )
}

function CategoryFormModal({
  title,
  open,
  onClose,
  onSubmit,
  submitLabel,
  isPending,
  apiError,
  initial,
  parentCategoryId,
  allCategories,
}: {
  title: string
  open: boolean
  onClose: () => void
  onSubmit: (values: CategoryFormValues) => void | Promise<void>
  submitLabel: string
  isPending: boolean
  apiError: ApiError | null
  initial?: CategoryDto | null
  parentCategoryId?: string | null
  allCategories: CategoryDto[]
}) {
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
    reset,
  } = useForm<CategoryFormValues>({
    resolver: zodResolver(categoryFormSchema),
    values: {
      name: initial?.name ?? '',
      sortOrder: initial?.sortOrder ?? 0,
      parentCategoryId: parentCategoryId ?? initial?.parentCategoryId ?? null,
    },
  })

  useEffect(() => {
    if (!apiError?.problem) return
    const fieldErrors = getValidationErrors(apiError.problem)
    for (const [field, message] of Object.entries(fieldErrors)) {
      if (field === 'name' || field === 'sortOrder') {
        setError(field as keyof CategoryFormValues, { message })
      }
    }
  }, [apiError, setError])

  const parentLabel =
    parentCategoryId != null
      ? allCategories.find((c) => c.id === parentCategoryId)?.name ?? 'Parent'
      : null

  return (
    <Modal title={title} open={open} onClose={onClose}>
      <form
        onSubmit={handleSubmit(async (values) => {
          await onSubmit(values)
          reset()
        })}
        noValidate
      >
        {parentLabel ? (
          <p className="mb-3 text-sm text-slate-600">
            Parent: <strong>{parentLabel}</strong>
          </p>
        ) : null}
        <FormField label="Name" htmlFor="cat-name" error={errors.name?.message}>
          <input id="cat-name" className={inputClassName} {...register('name')} />
        </FormField>
        <FormField label="Sort order" htmlFor="cat-sort" error={errors.sortOrder?.message}>
          <input
            id="cat-sort"
            type="number"
            className={inputClassName}
            {...register('sortOrder', { valueAsNumber: true })}
          />
        </FormField>
        {apiError?.message ? (
          <p className="mb-4 text-sm text-red-600" role="alert">
            {apiError.message}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button type="button" className="rounded border border-slate-300 px-4 py-2 text-sm" onClick={onClose}>
            Cancel
          </button>
          <button
            type="submit"
            disabled={isPending}
            className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
          >
            {isPending ? 'Saving…' : submitLabel}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function MoveParentModal({
  category,
  allCategories,
  open,
  onClose,
  onSubmit,
  isPending,
  apiError,
}: {
  category: CategoryDto | null
  allCategories: CategoryDto[]
  open: boolean
  onClose: () => void
  onSubmit: (values: MoveCategoryParentFormValues) => void | Promise<void>
  isPending: boolean
  apiError: ApiError | null
}) {
  const blocked = category ? collectDescendantIds(allCategories, category.id) : new Set<string>()
  const options = allCategories.filter((c) => !blocked.has(c.id))

  const { register, handleSubmit, formState: { errors } } = useForm<MoveCategoryParentFormValues>({
    resolver: zodResolver(moveCategoryParentSchema),
    values: { parentCategoryId: category?.parentCategoryId ?? null },
  })

  return (
    <Modal title="Move category" open={open} onClose={onClose}>
      <form onSubmit={handleSubmit(onSubmit)} noValidate>
        <p className="mb-3 text-sm text-slate-600">
          Move <strong>{category?.name}</strong>. A category cannot become its own parent or move
          under its descendants.
        </p>
        <FormField label="New parent" htmlFor="parent" error={errors.parentCategoryId?.message}>
          <select
            id="parent"
            className={inputClassName}
            {...register('parentCategoryId', {
              setValueAs: (v: string) => (v === '' ? null : v),
            })}
          >
            <option value="">(Root level)</option>
            {options.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
                {!c.isActive ? ' (inactive)' : ''}
              </option>
            ))}
          </select>
        </FormField>
        {apiError?.message ? (
          <p className="mb-4 text-sm text-red-600" role="alert">
            {apiError.message}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button type="button" className="rounded border border-slate-300 px-4 py-2 text-sm" onClick={onClose}>
            Cancel
          </button>
          <button
            type="submit"
            disabled={isPending}
            className="rounded bg-slate-800 px-4 py-2 text-sm text-white disabled:opacity-50"
          >
            {isPending ? 'Saving…' : 'Move'}
          </button>
        </div>
      </form>
    </Modal>
  )
}