import { z } from 'zod'

const passwordPolicy = z
  .string()
  .min(12, 'Password must be at least 12 characters.')
  .regex(/[a-z]/, 'Password must include a lowercase letter.')
  .regex(/[A-Z]/, 'Password must include an uppercase letter.')
  .regex(/\d/, 'Password must include a digit.')
  .regex(/[^a-zA-Z0-9]/, 'Password must include a non-alphanumeric character.')

export const loginFormSchema = z.object({
  email: z.string().min(1, 'Email is required.').email('Enter a valid email address.'),
  password: z.string().min(1, 'Password is required.'),
})

export type LoginFormValues = z.infer<typeof loginFormSchema>

export const changePasswordFormSchema = z
  .object({
    currentPassword: z.string().min(1, 'Current password is required.'),
    newPassword: passwordPolicy,
    confirmNewPassword: z.string().min(1, 'Confirm your new password.'),
  })
  .refine((data) => data.newPassword === data.confirmNewPassword, {
    message: 'New passwords do not match.',
    path: ['confirmNewPassword'],
  })

export type ChangePasswordFormValues = z.infer<typeof changePasswordFormSchema>

export const createSystemAccountFormSchema = z.object({
  displayName: z
    .string()
    .min(1, 'Display name is required.')
    .max(200, 'Display name must be at most 200 characters.'),
  email: z.string().min(1, 'Email is required.').email('Enter a valid email address.'),
  password: passwordPolicy,
})

export type CreateSystemAccountFormValues = z.infer<typeof createSystemAccountFormSchema>