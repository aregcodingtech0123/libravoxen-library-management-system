import 'axios'

declare module 'axios' {
  export interface AxiosRequestConfig {
    skipAuthRedirect?: boolean
    skipCsrfRetry?: boolean
    _csrfRetried?: boolean
  }
}