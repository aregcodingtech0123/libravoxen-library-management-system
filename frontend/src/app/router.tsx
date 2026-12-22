import { createBrowserRouter, Navigate } from 'react-router-dom'
import { AccessDeniedPage } from '../components/auth/AccessDeniedPage'
import { GuestRoute } from '../components/auth/GuestRoute'
import { ProtectedRoute } from '../components/auth/ProtectedRoute'
import { RequireRole } from '../components/auth/RequireRole'
import { AppLayout } from '../components/layout/AppLayout'
import { ChangePasswordPage } from '../features/auth/ChangePasswordPage'
import { LoginPage } from '../features/auth/LoginPage'
import { BooksPage } from '../features/books/BooksPage'
import { DashboardPage } from '../features/dashboard/DashboardPage'
import { LoansPage } from '../features/loans/LoansPage'
import { MembersPage } from '../features/members/MembersPage'
import { UsersPage } from '../features/users/UsersPage'
import { ROLES } from '../types/auth'

export const router = createBrowserRouter([
  {
    path: '/login',
    element: <GuestRoute />,
    children: [{ index: true, element: <LoginPage /> }],
  },
  {
    element: <ProtectedRoute />,
    children: [
      {
        element: <AppLayout />,
        children: [
          { index: true, element: <DashboardPage /> },
          { path: 'books', element: <BooksPage /> },
          { path: 'members', element: <MembersPage /> },
          { path: 'loans', element: <LoansPage /> },
          { path: 'account', element: <ChangePasswordPage /> },
          {
            path: 'users',
            element: (
              <RequireRole role={ROLES.ADMIN}>
                <UsersPage />
              </RequireRole>
            ),
          },
          { path: 'access-denied', element: <AccessDeniedPage /> },
        ],
      },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
])