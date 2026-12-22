import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { FormField, inputClassName } from '../../components/forms/FormField'
import { toApiError, getValidationErrors } from '../../lib/api/errors'
import {
  changePasswordFormSchema,
  type ChangePasswordFormValues,
} from '../../lib/validation/authSchemas'
import * as authApi from './authApi'

export function ChangePasswordPage() {
  const [success, setSuccess] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<ChangePasswordFormValues>({
    resolver: zodResolver(changePasswordFormSchema),
    defaultValues: {
      currentPassword: '',
      newPassword: '',
      confirmNewPassword: '',
    },
  })

  const onSubmit = async (values: ChangePasswordFormValues) => {
    setSuccess(false)
    setFormError(null)
    setSubmitting(true)
    try {
      await authApi.changePassword(values)
      setSuccess(true)
      reset()
    } catch (error) {
      const apiError = toApiError(error)
      const fieldErrors = getValidationErrors(apiError.problem)
      let general: string | null = null
      for (const [field, message] of Object.entries(fieldErrors)) {
        if (field === '_form') {
          general = message
        } else if (field in values) {
          setError(field as keyof ChangePasswordFormValues, { message })
        }
      }
      setFormError(general ?? apiError.message)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="mx-auto max-w-lg">
      <p className="mb-4 text-sm text-slate-600">
        Change your staff account password. Passwords must meet the library security policy.
      </p>

      <form
        className="space-y-4 rounded-lg border border-slate-200 bg-white p-4"
        onSubmit={handleSubmit(onSubmit)}
        noValidate
      >
        <FormField
          label="Current password"
          htmlFor="current-password"
          error={errors.currentPassword?.message}
        >
          <input
            id="current-password"
            type="password"
            autoComplete="current-password"
            className={inputClassName}
            {...register('currentPassword')}
          />
        </FormField>

        <FormField label="New password" htmlFor="new-password" error={errors.newPassword?.message}>
          <input
            id="new-password"
            type="password"
            autoComplete="new-password"
            className={inputClassName}
            {...register('newPassword')}
          />
        </FormField>

        <FormField
          label="Confirm new password"
          htmlFor="confirm-new-password"
          error={errors.confirmNewPassword?.message}
        >
          <input
            id="confirm-new-password"
            type="password"
            autoComplete="new-password"
            className={inputClassName}
            {...register('confirmNewPassword')}
          />
        </FormField>

        {formError && (
          <p className="text-sm text-red-700" role="alert">
            {formError}
          </p>
        )}

        {success && (
          <p className="text-sm text-green-800" role="status">
            Your password was updated successfully.
          </p>
        )}

        <button
          type="submit"
          disabled={submitting}
          className="rounded bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800 disabled:opacity-60"
        >
          {submitting ? 'Updating…' : 'Update password'}
        </button>
      </form>
    </div>
  )
}