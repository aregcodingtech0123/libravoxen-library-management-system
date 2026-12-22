import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError } from '../../lib/api/errors'
import { loginFormSchema, type LoginFormValues } from '../../lib/validation/authSchemas'
import { isSafeInternalPath } from './authUtils'
import { useAuth } from './useAuth'

export function LoginPage() {
  const { login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [formError, setFormError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginFormSchema),
    defaultValues: { email: '', password: '' },
  })

  const onSubmit = async (values: LoginFormValues) => {
    setFormError(null)
    setSubmitting(true)
    try {
      await login(values)
      const fromState = location.state as { from?: { pathname?: string } } | null
      const target = isSafeInternalPath(fromState?.from?.pathname)
        ? fromState!.from!.pathname!
        : '/'
      navigate(target, { replace: true })
    } catch (error) {
      const apiError = toApiError(error)
      if (apiError.status === 401) {
        setFormError('Invalid email or password.')
      } else {
        setFormError(apiError.message)
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-50 px-4">
      <div className="w-full max-w-md rounded-lg border border-slate-200 bg-white p-6 shadow-sm">
        <h1 className="text-2xl font-semibold text-slate-900">Libravoxen</h1>
        <p className="mt-1 text-sm text-slate-600">Sign in to manage the library.</p>

        <form className="mt-6 space-y-4" onSubmit={handleSubmit(onSubmit)} noValidate>
          <FormField label="Email" htmlFor="login-email" error={errors.email?.message}>
            <input
              id="login-email"
              type="email"
              autoComplete="username"
              className={inputClassName}
              {...register('email')}
            />
          </FormField>

          <FormField label="Password" htmlFor="login-password" error={errors.password?.message}>
            <input
              id="login-password"
              type="password"
              autoComplete="current-password"
              className={inputClassName}
              {...register('password')}
            />
          </FormField>

          {formError && (
            <p className="text-sm text-red-700" role="alert">
              {formError}
            </p>
          )}

          <button
            type="submit"
            disabled={submitting}
            className="w-full rounded bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800 disabled:opacity-60"
          >
            {submitting ? 'Signing in…' : 'Sign in'}
          </button>
        </form>

        <p className="mt-4 text-center text-xs text-slate-500">
          Library staff accounts are provisioned by an administrator.{' '}
          <Link to="/" className="underline">
            Home
          </Link>
        </p>
      </div>
    </div>
  )
}