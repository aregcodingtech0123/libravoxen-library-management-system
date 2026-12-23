import {
  DashboardStatsSkeleton,
  EmptyBlock,
  ErrorBlock,
} from '../../components/common/AsyncState'
import { useDashboardStats } from './useDashboardStats'

const statMeta = [
  { key: 'totalBooks', label: 'Total books', hint: 'Registered titles in the catalog' },
  { key: 'totalMembers', label: 'Total members', hint: 'Active member profiles' },
  { key: 'totalLoans', label: 'Total loans', hint: 'All checkout records' },
  { key: 'activeLoans', label: 'Active loans', hint: 'Copies currently checked out' },
  { key: 'overdueLoans', label: 'Overdue loans', hint: 'Past due date and not returned' },
] as const

type StatKey = (typeof statMeta)[number]['key']

function StatCard({ label, hint, value }: { label: string; hint: string; value: number }) {
  return (
    <article className="rounded-lg border border-slate-200 bg-white p-5 shadow-sm">
      <p className="text-sm font-medium text-slate-500">{label}</p>
      <p className="mt-2 text-3xl font-semibold tabular-nums text-slate-900">
        {value.toLocaleString()}
      </p>
      <p className="mt-2 text-xs text-slate-500">{hint}</p>
    </article>
  )
}

export function DashboardPage() {
  const { isLoading, isError, error, refetch, stats } = useDashboardStats()

  return (
    <div className="space-y-6">
      <header>
        <h2 className="text-lg font-semibold text-slate-900">Library overview</h2>
        <p className="mt-1 max-w-2xl text-sm text-slate-600">
          Summary counts come from existing list endpoints using each response&apos;s{' '}
          <code className="rounded bg-slate-100 px-1 text-xs">totalCount</code>. Overdue loans use
          the{' '}
          <code className="rounded bg-slate-100 px-1 text-xs">overdueOnly</code> filter on the loans
          API.
        </p>
      </header>

      {isLoading ? <DashboardStatsSkeleton /> : null}
      {isError ? <ErrorBlock error={error} onRetry={refetch} /> : null}

      {!isLoading && !isError ? (
        <>
          {statMeta.every(({ key }) => (stats[key] ?? 0) === 0) ? (
            <EmptyBlock
              title="No library data yet"
              message="Add books, members, and loans to see activity here."
            />
          ) : (
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              {statMeta.map(({ key, label, hint }) => (
                <StatCard
                  key={key}
                  label={label}
                  hint={hint}
                  value={stats[key as StatKey] ?? 0}
                />
              ))}
            </div>
          )}
        </>
      ) : null}
    </div>
  )
}