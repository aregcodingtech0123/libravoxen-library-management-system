import { z } from 'zod'

export const bookFormSchema = z
  .object({
    title: z.string().min(1, 'Title is required.').max(500, 'Title must be at most 500 characters.'),
    isbn: z.string().min(1, 'ISBN is required.').max(32, 'ISBN must be at most 32 characters.'),
    publicationYear: z
      .union([
        z.null(),
        z.number().int().min(1000, 'Publication year must be between 1000 and 9999.').max(9999),
      ])
      .optional(),
    publisherId: z.string().uuid().nullable().optional(),
    languageId: z.string().uuid('Select a language.'),
    authorIds: z.array(z.string().uuid()),
    categoryIds: z.array(z.string().uuid()),
    bibliographicIncomplete: z.boolean(),
  })
  .superRefine((data, ctx) => {
    if (!data.bibliographicIncomplete && data.authorIds.length === 0) {
      ctx.addIssue({
        code: 'custom',
        path: ['authorIds'],
        message: 'Select at least one author, or mark bibliographic data as incomplete.',
      })
    }
    if (data.authorIds.length !== new Set(data.authorIds).size) {
      ctx.addIssue({
        code: 'custom',
        path: ['authorIds'],
        message: 'Each author can only be selected once.',
      })
    }
  })

export type BookFormValues = z.infer<typeof bookFormSchema>

export const bookCopyFormSchema = z.object({
  barcode: z
    .string()
    .min(1, 'Barcode is required.')
    .max(64, 'Barcode must be at most 64 characters.'),
})

export type BookCopyFormValues = z.infer<typeof bookCopyFormSchema>

export const memberFormSchema = z.object({
  memberNumber: z
    .string()
    .min(1, 'Member number is required.')
    .max(32, 'Member number must be at most 32 characters.'),
  firstName: z
    .string()
    .min(1, 'First name is required.')
    .max(100, 'First name must be at most 100 characters.'),
  lastName: z
    .string()
    .min(1, 'Last name is required.')
    .max(100, 'Last name must be at most 100 characters.'),
  email: z
    .string()
    .min(1, 'Email is required.')
    .max(256, 'Email must be at most 256 characters.')
    .email('Enter a valid email address.'),
})

export type MemberFormValues = z.infer<typeof memberFormSchema>

export const checkoutFormSchema = z.object({
  memberId: z.string().uuid('Select a member.'),
  bookCopyId: z.string().uuid('Select a book copy.'),
})

export type CheckoutFormValues = z.infer<typeof checkoutFormSchema>

export const createReservationFormSchema = z.object({
  memberId: z.string().uuid('Select a member.'),
  bookId: z.string().uuid('Select a book.'),
})

export type CreateReservationFormValues = z.infer<typeof createReservationFormSchema>

export const cancelReservationFormSchema = z.object({
  cancellationReason: z
    .string()
    .trim()
    .min(1, 'Cancellation reason is required.'),
})

export type CancelReservationFormValues = z.infer<typeof cancelReservationFormSchema>