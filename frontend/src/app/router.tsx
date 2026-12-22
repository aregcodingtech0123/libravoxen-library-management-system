import { createBrowserRouter } from 'react-router-dom'
import { AppLayout } from '../components/layout/AppLayout'
import { DashboardPage } from '../features/dashboard/DashboardPage'
import { BooksPage } from '../features/books/BooksPage'
import { MembersPage } from '../features/members/MembersPage'
import { LoansPage } from '../features/loans/LoansPage'

export const router = createBrowserRouter([
  {
    path: '/',
    element: <AppLayout />,
    children: [
      { index: true, element: <DashboardPage /> },
      { path: 'books', element: <BooksPage /> },
      { path: 'members', element: <MembersPage /> },
      { path: 'loans', element: <LoansPage /> },
    ],
  },
])