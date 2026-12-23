import { useState } from 'react'
import { ErrorBlock, LoadingBlock, EmptyBlock } from '../../components/common/AsyncState'
import { Modal } from '../../components/common/Modal'
import { Pagination } from '../../components/common/Pagination'
import { MemberForm } from '../../components/forms/MemberForm'
import { toApiError, type ApiError } from '../../lib/api/errors'
import { DEFAULT_PAGE_SIZE } from '../../lib/utils/pagination'
import type { MemberFormValues } from '../../lib/validation/schemas'
import type { MemberDto } from '../../types/api'
import {
  useCreateMember,
  useDeactivateMember,
  useMembersList,
  useUpdateMember,
} from './useMembers'

function StatusBadge({ active }: { active: boolean }) {
  return (
    <span
      className={[
        'inline-flex rounded px-2 py-0.5 text-xs font-medium',
        active ? 'bg-green-100 text-green-800' : 'bg-slate-200 text-slate-700',
      ].join(' ')}
    >
      {active ? 'Active' : 'Inactive'}
    </span>
  )
}

export function MembersPage() {
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [editMember, setEditMember] = useState<MemberDto | null>(null)
  const [deactivateTarget, setDeactivateTarget] = useState<MemberDto | null>(null)
  const [deactivateError, setDeactivateError] = useState<ApiError | null>(null)

  const listQuery = useMembersList({ page, pageSize: DEFAULT_PAGE_SIZE })
  const createMutation = useCreateMember()
  const updateMutation = useUpdateMember()
  const deactivateMutation = useDeactivateMember()

  const handleCreate = async (values: MemberFormValues) => {
    createMutation.reset()
    try {
      await createMutation.mutateAsync(values)
      setCreateOpen(false)
    } catch {
      /* mutation error surfaced in form */
    }
  }

  const handleUpdate = async (values: MemberFormValues) => {
    if (!editMember) return
    updateMutation.reset()
    try {
      await updateMutation.mutateAsync({ id: editMember.id, request: values })
      setEditMember(null)
    } catch {
      /* mutation error surfaced in form */
    }
  }

  const handleDeactivate = async () => {
    if (!deactivateTarget) return
    setDeactivateError(null)
    deactivateMutation.reset()
    try {
      await deactivateMutation.mutateAsync(deactivateTarget.id)
      setDeactivateTarget(null)
    } catch (err) {
      setDeactivateError(toApiError(err))
    }
  }

  return (
    <div>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm text-slate-600">Library members. Deactivation is permanent for checkout eligibility.</p>
        <button
          type="button"
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700"
          onClick={() => {
            createMutation.reset()
            setCreateOpen(true)
          }}
        >
          Add member
        </button>
      </div>

      {listQuery.isLoading ? <LoadingBlock /> : null}
      {listQuery.isError ? (
        <ErrorBlock error={listQuery.error} onRetry={() => void listQuery.refetch()} />
      ) : null}

      {listQuery.data ? (
        <>
          {listQuery.data.items.length === 0 ? (
            <EmptyBlock message="No members yet." />
          ) : (
            <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
              <table className="min-w-full text-left text-sm">
                <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
                  <tr>
                    <th className="px-4 py-3 font-medium">Member #</th>
                    <th className="px-4 py-3 font-medium">Name</th>
                    <th className="px-4 py-3 font-medium">Email</th>
                    <th className="px-4 py-3 font-medium">Status</th>
                    <th className="px-4 py-3 font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {listQuery.data.items.map((member) => (
                    <tr key={member.id} className="border-b border-slate-100 last:border-0">
                      <td className="px-4 py-3 font-mono text-xs">{member.memberNumber}</td>
                      <td className="px-4 py-3">
                        {member.firstName} {member.lastName}
                      </td>
                      <td className="px-4 py-3">{member.email}</td>
                      <td className="px-4 py-3">
                        <StatusBadge active={member.isActive} />
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex flex-wrap gap-2">
                          <button
                            type="button"
                            className="text-slate-700 underline hover:text-slate-900"
                            onClick={() => {
                              updateMutation.reset()
                              setEditMember(member)
                            }}
                          >
                            Edit
                          </button>
                          {member.isActive ? (
                            <button
                              type="button"
                              className="text-red-700 underline hover:text-red-900"
                              onClick={() => {
                                setDeactivateError(null)
                                setDeactivateTarget(member)
                              }}
                            >
                              Deactivate
                            </button>
                          ) : null}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <Pagination
            page={listQuery.data.page}
            totalPages={listQuery.data.totalPages}
            totalCount={listQuery.data.totalCount}
            onPageChange={setPage}
          />
        </>
      ) : null}

      <Modal title="Add member" open={createOpen} onClose={() => setCreateOpen(false)}>
        <MemberForm
          apiError={createMutation.error ? toApiError(createMutation.error) : null}
          isPending={createMutation.isPending}
          submitLabel="Create"
          onCancel={() => setCreateOpen(false)}
          onSubmit={(v) => void handleCreate(v)}
        />
      </Modal>

      <Modal title="Edit member" open={Boolean(editMember)} onClose={() => setEditMember(null)}>
        {editMember ? (
          <MemberForm
            initial={editMember}
            apiError={updateMutation.error ? toApiError(updateMutation.error) : null}
            isPending={updateMutation.isPending}
            submitLabel="Save"
            onCancel={() => setEditMember(null)}
            onSubmit={(v) => void handleUpdate(v)}
          />
        ) : null}
      </Modal>

      <Modal
        title="Deactivate member"
        open={Boolean(deactivateTarget)}
        onClose={() => setDeactivateTarget(null)}
      >
        {deactivateTarget ? (
          <div>
            <p className="mb-4 text-sm text-slate-700">
              Deactivate {deactivateTarget.firstName} {deactivateTarget.lastName}? They will no longer be able
              to check out books. Loan history is preserved.
            </p>
            {deactivateError ? (
              <p className="mb-4 text-sm text-red-600" role="alert">
                {deactivateError.message}
              </p>
            ) : null}
            <div className="flex justify-end gap-2">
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
                onClick={() => void handleDeactivate()}
              >
                {deactivateMutation.isPending ? 'Deactivating…' : 'Deactivate'}
              </button>
            </div>
          </div>
        ) : null}
      </Modal>
    </div>
  )
}