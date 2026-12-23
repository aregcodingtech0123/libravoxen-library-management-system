import { Suspense, type ReactNode } from 'react'
import { LazyLoadErrorBoundary } from './LazyLoadErrorBoundary'
import { RouteLoadingFallback } from './RouteLoadingFallback'

export function SuspenseRoute({ children }: { children: ReactNode }) {
  return (
    <LazyLoadErrorBoundary>
      <Suspense fallback={<RouteLoadingFallback />}>{children}</Suspense>
    </LazyLoadErrorBoundary>
  )
}