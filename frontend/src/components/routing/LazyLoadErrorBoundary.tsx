import { Component, type ErrorInfo, type ReactNode } from 'react'

interface Props {
  children: ReactNode
}

interface State {
  failed: boolean
}

export class LazyLoadErrorBoundary extends Component<Props, State> {
  state: State = { failed: false }

  static getDerivedStateFromError(): State {
    return { failed: true }
  }

  componentDidCatch(error: Error, info: ErrorInfo): void {
    console.error('Failed to load route chunk', error, info.componentStack)
  }

  private handleRetry = (): void => {
    this.setState({ failed: false })
    window.location.reload()
  }

  render(): ReactNode {
    if (this.state.failed) {
      return (
        <div
          className="rounded-lg border border-red-200 bg-red-50 px-4 py-6 text-center text-sm text-red-800"
          role="alert"
        >
          <p className="font-medium">This page could not be loaded.</p>
          <p className="mt-1 text-red-700">Check your connection and try again.</p>
          <button
            type="button"
            className="mt-4 rounded bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
            onClick={this.handleRetry}
          >
            Reload application
          </button>
        </div>
      )
    }

    return this.props.children
  }
}