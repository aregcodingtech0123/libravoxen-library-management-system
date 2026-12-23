import { toApiError } from '../../lib/api/errors'
import { AccessDeniedPanel } from './AccessDeniedPanel'

export function LoadingBlock({ label = 'Loading…' }: { label?: string }) {
  return (
    <p className="py-8 text-center text-sm text-slate-500" role="status" aria-live="polite">
      {label}
    </p>
  )
}

export function StatCardSkeleton() {
  return (
    <div
      className="animate-pulse rounded-lg border border-slate-200 bg-white p-5 shadow-sm"
      aria-hidden
    >
      <div className="h-4 w-24 rounded bg-slate-200" />
      <div className="mt-3 h-9 w-16 rounded bg-slate-200" />
    </div>
  )
}

export function DashboardStatsSkeleton({ count = 5 }: { count?: number }) {
  return (
    <div
      className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
      role="status"
      aria-label="Loading statistics"
    >
      {Array.from({ length: count }, (_, i) => (
        <StatCardSkeleton key={i} />
      ))}
    </div>
  )
}

interface ErrorBlockProps {
  error: unknown
  onRetry?: () => void
}

export function ErrorBlock({ error, onRetry }: ErrorBlockProps) {
  const apiError = toApiError(error)

  if (apiError.status === 403) {
    return <AccessDeniedPanel variant="inline" detail={apiError.message} />
  }

  return (
    <div
      className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800"
      role="alert"
    >
      <p>{apiError.message}</p>
      {onRetry ? (
        <button
          type="button"
          className="mt-3 rounded border border-red-300 bg-white px-3 py-1.5 text-sm font-medium text-red-900 hover:bg-red-100 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-red-700"
          onClick={onRetry}
        >
          Try again
        </button>
      ) : null}
    </div>
  )
}

interface EmptyBlockProps {
  message: string
  title?: string
}

export function EmptyBlock({ message, title }: EmptyBlockProps) {
  return (
    <div className="rounded-lg border border-dashed border-slate-200 bg-slate-50 px-4 py-10 text-center">
      {title ? <p className="text-sm font-medium text-slate-700">{title}</p> : null}
      <p className={`text-sm text-slate-500 ${title ? 'mt-1' : ''}`}>{message}</p>
    </div>
  )
}