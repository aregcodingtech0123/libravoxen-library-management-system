import { z } from 'zod'

export const authorFormSchema = z.object({
  displayName: z
    .string()
    .min(1, 'Display name is required.')
    .max(300, 'Display name must be at most 300 characters.'),
})

export type AuthorFormValues = z.infer<typeof authorFormSchema>

export const publisherFormSchema = z.object({
  name: z.string().min(1, 'Name is required.').max(200, 'Name must be at most 200 characters.'),
})

export type PublisherFormValues = z.infer<typeof publisherFormSchema>

export const categoryFormSchema = z.object({
  name: z.string().min(1, 'Name is required.').max(200, 'Name must be at most 200 characters.'),
  sortOrder: z.number().int().min(0).max(9999),
  parentCategoryId: z.string().uuid().nullable().optional(),
})

export type CategoryFormValues = z.infer<typeof categoryFormSchema>

export const moveCategoryParentSchema = z.object({
  parentCategoryId: z.string().uuid().nullable(),
})

export type MoveCategoryParentFormValues = z.infer<typeof moveCategoryParentSchema>