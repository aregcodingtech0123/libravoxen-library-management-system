import { toApiError } from '../../lib/api/errors'

export function LoadingBlock({ label = 'Loading…' }: { label?: string }) {
  return (
    <p className="py-8 text-center text-sm text-slate-500" role="status">
      {label}
    </p>
  )
}

export function ErrorBlock({ error }: { error: unknown }) {
  const apiError = toApiError(error)
  return (
    <div
      className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800"
      role="alert"
    >
      {apiError.message}
    </div>
  )
}

export function EmptyBlock({ message }: { message: string }) {
  return <p className="py-8 text-center text-sm text-slate-500">{message}</p>
}