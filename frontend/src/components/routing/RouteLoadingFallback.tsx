export function RouteLoadingFallback() {
  return (
    <div className="flex items-center justify-center py-16" role="status" aria-live="polite">
      <div className="flex flex-col items-center gap-3 text-sm text-slate-500">
        <span
          className="size-8 animate-spin rounded-full border-2 border-slate-300 border-t-slate-700"
          aria-hidden
        />
        Loading page…
      </div>
    </div>
  )
}