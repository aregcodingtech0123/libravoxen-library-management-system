interface SessionErrorScreenProps {
  message: string
  onRetry: () => void
}

export function SessionErrorScreen({ message, onRetry }: SessionErrorScreenProps) {
  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-50 p-6">
      <div className="w-full max-w-md rounded-lg border border-slate-200 bg-white p-6 shadow-sm">
        <h2 className="text-lg font-semibold text-slate-900">Connection problem</h2>
        <p className="mt-2 text-sm text-slate-600">{message}</p>
        <p className="mt-2 text-sm text-slate-500">
          We could not verify your session. This is not the same as being signed out.
        </p>
        <button
          type="button"
          className="mt-4 rounded bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
          onClick={onRetry}
        >
          Retry
        </button>
      </div>
    </div>
  )
}