import { ErrorBlock, LoadingBlock } from '../../components/common/AsyncState'
import { useDashboardStats } from './useDashboardStats'

function StatCard({ label, value }: { label: string; value: number | undefined }) {
  return (
    <div className="rounded-lg border border-slate-200 bg-white p-5 shadow-sm">
      <p className="text-sm font-medium text-slate-500">{label}</p>
      <p className="mt-2 text-3xl font-semibold text-slate-900">
        {value === undefined ? '—' : value.toLocaleString()}
      </p>
    </div>
  )
}

export function DashboardPage() {
  const { isLoading, isError, error, stats } = useDashboardStats()

  if (isLoading) return <LoadingBlock label="Loading summary…" />
  if (isError) return <ErrorBlock error={error} />

  const cards = [
    { label: 'Total books', value: stats.totalBooks },
    { label: 'Total members', value: stats.totalMembers },
    { label: 'Total loans', value: stats.totalLoans },
    { label: 'Active loans', value: stats.activeLoans },
    { label: 'Overdue loans', value: stats.overdueLoans },
  ] as const

  return (
    <div>
      <p className="mb-6 text-sm text-slate-600">
        Counts use paginated list endpoints (<code className="rounded bg-slate-100 px-1">totalCount</code>
        ). Overdue loans use the{' '}
        <code className="rounded bg-slate-100 px-1">overdueOnly</code> filter.
      </p>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {cards.map((card) => (
          <StatCard key={card.label} label={card.label} value={card.value} />
        ))}
      </div>
    </div>
  )
}