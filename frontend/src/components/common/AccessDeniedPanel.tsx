import { Link } from 'react-router-dom'

interface AccessDeniedPanelProps {
  variant?: 'page' | 'inline'
  detail?: string
  titleId?: string
}

export function AccessDeniedPanel({
  variant = 'page',
  detail,
  titleId = 'access-denied-title',
}: AccessDeniedPanelProps) {
  const Heading = variant === 'page' ? 'h1' : 'h2'

  return (
    <section
      className="mx-auto max-w-lg rounded-lg border border-amber-200 bg-amber-50 p-6 text-slate-800"
      aria-labelledby={titleId}
    >
      <Heading id={titleId} className="text-lg font-semibold text-amber-900">
        Access denied
      </Heading>
      <p className="mt-2 text-sm">
        You are signed in, but your account does not have permission to access this resource.
      </p>
      {detail ? (
        <p className="mt-2 text-sm text-amber-900/90" role="status">
          {detail}
        </p>
      ) : null}
      <Link
        to="/"
        className="mt-4 inline-block rounded bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-slate-900"
      >
        Back to dashboard
      </Link>
    </section>
  )
}