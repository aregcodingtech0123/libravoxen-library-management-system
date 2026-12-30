import { useState } from 'react'
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { getPrimaryRole } from '../../features/auth/authUtils'
import { useAuth } from '../../features/auth/useAuth'

const mainNavItems = [
  { to: '/', label: 'Dashboard', end: true },
  { to: '/members', label: 'Members', end: false },
  { to: '/loans', label: 'Loans', end: false },
  { to: '/reservations', label: 'Reservations', end: false },
] as const

const catalogNavItems = [
  { to: '/books', label: 'Books', end: false },
  { to: '/authors', label: 'Authors', end: false },
  { to: '/publishers', label: 'Publishers', end: false },
  { to: '/categories', label: 'Categories', end: false },
] as const

const pageTitles: Record<string, string> = {
  '/': 'Dashboard',
  '/books': 'Books',
  '/authors': 'Authors',
  '/publishers': 'Publishers',
  '/categories': 'Categories',
  '/members': 'Members',
  '/loans': 'Loans',
  '/reservations': 'Reservations',
  '/users': 'Staff accounts',
  '/account': 'Account',
}

function getPageTitle(pathname: string): string {
  return pageTitles[pathname] ?? 'Libravoxen'
}

const navLinkClass = ({ isActive }: { isActive: boolean }) =>
  [
    'block rounded px-3 py-2 text-sm font-medium focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-slate-800',
    isActive ? 'bg-slate-800 text-white' : 'text-slate-700 hover:bg-slate-100',
  ].join(' ')

export function AppLayout() {
  const [menuOpen, setMenuOpen] = useState(false)
  const { pathname } = useLocation()
  const navigate = useNavigate()
  const { user, isAdmin, logout } = useAuth()
  const pageTitle = getPageTitle(pathname)
  const roleLabel = getPrimaryRole(user)

  const closeMobile = () => setMenuOpen(false)

  const handleLogout = async () => {
    await logout()
    navigate('/login', { replace: true })
  }

  return (
    <div className="min-h-screen md:flex">
      <header className="flex items-center justify-between border-b border-slate-200 bg-white px-4 py-3 md:hidden">
        <Link to="/" className="text-lg font-semibold text-slate-900">
          Libravoxen
        </Link>
        <button
          type="button"
          className="rounded border border-slate-300 px-3 py-1 text-sm focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-slate-800"
          onClick={() => setMenuOpen((o) => !o)}
          aria-expanded={menuOpen}
          aria-controls="mobile-nav"
        >
          Menu
        </button>
      </header>

      <aside
        id="mobile-nav"
        className={[
          'flex flex-col border-r border-slate-200 bg-white md:w-56 md:shrink-0',
          menuOpen ? 'block' : 'hidden md:flex',
        ].join(' ')}
      >
        <div className="hidden p-4 md:block">
          <Link to="/" className="text-xl font-semibold text-slate-900">
            Libravoxen
          </Link>
          <p className="mt-1 text-xs text-slate-500">Library administration</p>
        </div>
        <nav className="space-y-1 p-3" aria-label="Main">
          {mainNavItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              className={navLinkClass}
              onClick={closeMobile}
            >
              {item.label}
            </NavLink>
          ))}
          <p className="px-3 pt-3 text-xs font-semibold uppercase tracking-wide text-slate-500">
            Catalog
          </p>
          {catalogNavItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              className={navLinkClass}
              onClick={closeMobile}
            >
              {item.label}
            </NavLink>
          ))}
          {isAdmin ? (
            <NavLink to="/users" className={navLinkClass} onClick={closeMobile}>
              Users
            </NavLink>
          ) : null}
        </nav>
        <div className="mt-auto border-t border-slate-200 p-3 text-sm">
          <p className="font-medium text-slate-900">{user?.displayName}</p>
          <p className="text-xs text-slate-500">{roleLabel ?? 'Staff'}</p>
          <Link to="/account" className="mt-2 block text-slate-700 hover:underline" onClick={closeMobile}>
            Change password
          </Link>
          <button
            type="button"
            className="mt-2 text-left text-slate-700 hover:underline"
            onClick={() => void handleLogout()}
          >
            Sign out
          </button>
        </div>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="hidden items-center justify-between border-b border-slate-200 bg-white px-6 py-4 md:flex">
          <h1 className="text-2xl font-semibold text-slate-900">{pageTitle}</h1>
          <div className="text-right text-sm">
            <p className="font-medium text-slate-900">{user?.displayName}</p>
            <p className="text-xs text-slate-500">{user?.email}</p>
          </div>
        </header>
        <main className="flex-1 p-4 md:p-6">
          <h1 className="mb-4 text-xl font-semibold md:hidden">{pageTitle}</h1>
          <Outlet />
        </main>
      </div>
    </div>
  )
}