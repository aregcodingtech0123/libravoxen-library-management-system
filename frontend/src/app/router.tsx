import { createBrowserRouter, Navigate } from 'react-router-dom'
import { GuestRoute } from '../components/auth/GuestRoute'
import { ProtectedRoute } from '../components/auth/ProtectedRoute'
import { RequireRole } from '../components/auth/RequireRole'
import { AppLayout } from '../components/layout/AppLayout'
import { SuspenseRoute } from '../components/routing/SuspenseRoute'
import { ROLES } from '../types/auth'
import {
  AccessDeniedPage,
  AuthorsPage,
  BooksPage,
  CategoriesPage,
  ChangePasswordPage,
  PublishersPage,
  DashboardPage,
  LoansPage,
  LoginPage,
  MembersPage,
  ReservationsPage,
  UsersPage,
} from './lazyPages'

export const router = createBrowserRouter([
  {
    path: '/login',
    element: <GuestRoute />,
    children: [
      {
        index: true,
        element: (
          <SuspenseRoute>
            <LoginPage />
          </SuspenseRoute>
        ),
      },
    ],
  },
  {
    element: <ProtectedRoute />,
    children: [
      {
        element: <AppLayout />,
        children: [
          {
            index: true,
            element: (
              <SuspenseRoute>
                <DashboardPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'books',
            element: (
              <SuspenseRoute>
                <BooksPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'authors',
            element: (
              <SuspenseRoute>
                <AuthorsPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'publishers',
            element: (
              <SuspenseRoute>
                <PublishersPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'categories',
            element: (
              <SuspenseRoute>
                <CategoriesPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'members',
            element: (
              <SuspenseRoute>
                <MembersPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'loans',
            element: (
              <SuspenseRoute>
                <LoansPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'reservations',
            element: (
              <SuspenseRoute>
                <ReservationsPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'account',
            element: (
              <SuspenseRoute>
                <ChangePasswordPage />
              </SuspenseRoute>
            ),
          },
          {
            path: 'users',
            element: (
              <RequireRole role={ROLES.ADMIN}>
                <SuspenseRoute>
                  <UsersPage />
                </SuspenseRoute>
              </RequireRole>
            ),
          },
          {
            path: 'access-denied',
            element: (
              <SuspenseRoute>
                <AccessDeniedPage />
              </SuspenseRoute>
            ),
          },
        ],
      },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
])