import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { type ApiError, getValidationErrors } from '../../lib/api/errors'
import { memberFormSchema, type MemberFormValues } from '../../lib/validation/schemas'
import type { MemberDto } from '../../types/api'
import { FormField, inputClassName } from './FormField'

interface MemberFormProps {
  initial?: MemberDto | null
  apiError?: ApiError | null
  isPending: boolean
  onSubmit: (values: MemberFormValues) => void
  onCancel: () => void
  submitLabel: string
}

export function MemberForm({
  initial,
  apiError,
  isPending,
  onSubmit,
  onCancel,
  submitLabel,
}: MemberFormProps) {
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<MemberFormValues>({
    resolver: zodResolver(memberFormSchema),
    defaultValues: {
      memberNumber: initial?.memberNumber ?? '',
      firstName: initial?.firstName ?? '',
      lastName: initial?.lastName ?? '',
      email: initial?.email ?? '',
    },
  })

  useEffect(() => {
    if (!apiError?.problem) return
    const fieldErrors = getValidationErrors(apiError.problem)
    for (const [field, message] of Object.entries(fieldErrors)) {
      if (field === '_form') continue
      setError(field as keyof MemberFormValues, { message })
    }
  }, [apiError, setError])

  const formLevelError = apiError?.problem
    ? getValidationErrors(apiError.problem)._form
    : undefined

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate>
      <FormField label="Member number" htmlFor="memberNumber" error={errors.memberNumber?.message}>
        <input id="memberNumber" className={inputClassName} {...register('memberNumber')} />
      </FormField>
      <FormField label="First name" htmlFor="firstName" error={errors.firstName?.message}>
        <input id="firstName" className={inputClassName} {...register('firstName')} />
      </FormField>
      <FormField label="Last name" htmlFor="lastName" error={errors.lastName?.message}>
        <input id="lastName" className={inputClassName} {...register('lastName')} />
      </FormField>
      <FormField label="Email" htmlFor="email" error={errors.email?.message}>
        <input id="email" type="email" className={inputClassName} {...register('email')} />
      </FormField>
      {formLevelError || apiError?.message ? (
        <p className="mb-4 text-sm text-red-600" role="alert">
          {formLevelError ?? apiError?.message}
        </p>
      ) : null}
      <div className="flex justify-end gap-2">
        <button
          type="button"
          className="rounded border border-slate-300 px-4 py-2 text-sm hover:bg-slate-50"
          onClick={onCancel}
        >
          Cancel
        </button>
        <button
          type="submit"
          disabled={isPending}
          className="rounded bg-slate-800 px-4 py-2 text-sm text-white hover:bg-slate-700 disabled:opacity-50"
        >
          {isPending ? 'Saving…' : submitLabel}
        </button>
      </div>
    </form>
  )
}