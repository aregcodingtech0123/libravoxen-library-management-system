import { Link } from 'react-router-dom'

export function AccessDeniedPage() {
  return (
    <div className="mx-auto max-w-lg rounded-lg border border-amber-200 bg-amber-50 p-6 text-slate-800">
      <h2 className="text-lg font-semibold text-amber-900">Access denied</h2>
      <p className="mt-2 text-sm">
        You are signed in, but your account does not have permission to view this page.
      </p>
      <Link
        to="/"
        className="mt-4 inline-block rounded bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
      >
        Back to dashboard
      </Link>
    </div>
  )
}