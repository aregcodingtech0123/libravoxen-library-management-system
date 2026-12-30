import { lazy, type ComponentType } from 'react'

function lazyNamed<T extends Record<string, unknown>>(
  factory: () => Promise<T>,
  exportName: keyof T,
) {
  return lazy(() =>
    factory().then((module) => ({
      default: module[exportName] as ComponentType,
    })),
  )
}

export const LoginPage = lazyNamed(
  () => import('../features/auth/LoginPage'),
  'LoginPage',
)
export const ChangePasswordPage = lazyNamed(
  () => import('../features/auth/ChangePasswordPage'),
  'ChangePasswordPage',
)
export const DashboardPage = lazyNamed(
  () => import('../features/dashboard/DashboardPage'),
  'DashboardPage',
)
export const BooksPage = lazyNamed(() => import('../features/books/BooksPage'), 'BooksPage')
export const AuthorsPage = lazyNamed(
  () => import('../features/catalog/AuthorsPage'),
  'AuthorsPage',
)
export const PublishersPage = lazyNamed(
  () => import('../features/catalog/PublishersPage'),
  'PublishersPage',
)
export const CategoriesPage = lazyNamed(
  () => import('../features/catalog/CategoriesPage'),
  'CategoriesPage',
)
export const MembersPage = lazyNamed(
  () => import('../features/members/MembersPage'),
  'MembersPage',
)
export const LoansPage = lazyNamed(() => import('../features/loans/LoansPage'), 'LoansPage')
export const ReservationsPage = lazyNamed(
  () => import('../features/reservations/ReservationsPage'),
  'ReservationsPage',
)
export const UsersPage = lazyNamed(() => import('../features/users/UsersPage'), 'UsersPage')
export const AccessDeniedPage = lazyNamed(
  () => import('../components/auth/AccessDeniedPage'),
  'AccessDeniedPage',
)