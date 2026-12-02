import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import {
  ApiError,
  PRIORITY_OPTIONS,
  STATUS_OPTIONS,
  clearSession,
  createTicket,
  deleteTicket,
  getSummary,
  listTickets,
  loadSession,
  login,
  saveSession,
  signup,
  updateTicket,
} from './api'
import type { AuthSession, Ticket, TicketList, TicketPriority, TicketStatus, TicketSummary } from './types'

const PAGE_SIZE = 10

export default function App() {
  const [session, setSession] = useState<AuthSession | null>(() => loadSession())
  const signOut = useCallback(() => {
    clearSession()
    setSession(null)
  }, [])

  if (!session) {
    return (
      <AuthPage
        onSignedIn={(next) => {
          saveSession(next)
          setSession(next)
        }}
      />
    )
  }

  return <Desk session={session} onSignOut={signOut} />
}

function Desk({ session, onSignOut }: { session: AuthSession; onSignOut: () => void }) {
  const [statusFilter, setStatusFilter] = useState<TicketStatus | ''>('')
  const [priorityFilter, setPriorityFilter] = useState<TicketPriority | ''>('')
  const [searchInput, setSearchInput] = useState('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [list, setList] = useState<TicketList | null>(null)
  const [summary, setSummary] = useState<TicketSummary | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [creating, setCreating] = useState(false)
  const [profileOpen, setProfileOpen] = useState(false)

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setSearch(searchInput.trim())
      setPage(1)
    }, 300)
    return () => window.clearTimeout(timer)
  }, [searchInput])

  useEffect(() => {
    const controller = new AbortController()
    setLoading(true)
    setError(null)

    Promise.all([
      listTickets(
        { status: statusFilter, priority: priorityFilter, search, page, pageSize: PAGE_SIZE },
        controller.signal,
      ),
      getSummary(controller.signal),
    ])
      .then(([nextList, nextSummary]) => {
        setList(nextList)
        setSummary(nextSummary)
      })
      .catch((caught: unknown) => {
        if (caught instanceof DOMException && caught.name === 'AbortError') return
        if (caught instanceof ApiError && caught.status === 401) {
          onSignOut()
          return
        }
        setError(caught instanceof Error ? caught.message : 'Something went wrong.')
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false)
      })

    return () => controller.abort()
  }, [statusFilter, priorityFilter, search, page, reloadKey, onSignOut])

  function refresh() {
    setReloadKey((value) => value + 1)
  }

  const filtersOn = statusFilter !== '' || priorityFilter !== '' || search !== ''

  return (
    <div className="page">
      <header className="top">
        <div>
          <p className="eyebrow">Support desk</p>
          <h1>Tickets</h1>
        </div>
        <div className="session">
          <button type="button" className="primary" onClick={() => setCreating(true)}>
            Create ticket
          </button>
          <button type="button" className="profile" aria-label="Account" onClick={() => setProfileOpen(true)}>
            <AccountIcon />
          </button>
        </div>
      </header>

      {summary && <SummaryPanel summary={summary} />}

      {error && (
        <div className="banner" role="alert">
          <p>{error}</p>
          <button type="button" onClick={refresh}>
            Retry
          </button>
        </div>
      )}

      {creating && (
        <CreateDialog
          onClose={() => setCreating(false)}
          onCreated={() => {
            setPage(1)
            refresh()
          }}
        />
      )}
      {profileOpen && (
        <ProfileDialog
          email={session.email}
          onClose={() => setProfileOpen(false)}
          onSignOut={onSignOut}
        />
      )}

      <section className="list-panel">
        <div className="filters">
          <label>
            Status
            <select
              value={statusFilter}
              onChange={(event) => {
                setStatusFilter(event.target.value as TicketStatus | '')
                setPage(1)
              }}
            >
              <option value="">All</option>
              {STATUS_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
          <label>
            Priority
            <select
              value={priorityFilter}
              onChange={(event) => {
                setPriorityFilter(event.target.value as TicketPriority | '')
                setPage(1)
              }}
            >
              <option value="">All</option>
              {PRIORITY_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
          <label className="search">
            Search title
            <input
              type="search"
              value={searchInput}
              maxLength={120}
              placeholder="Search by title"
              onChange={(event) => setSearchInput(event.target.value)}
            />
          </label>
        </div>

        {loading && <p className="status-line">Loading tickets…</p>}
        {!loading && list && list.items.length === 0 && (
          <p className="status-line">
            {filtersOn ? 'No tickets match these filters.' : 'No tickets yet.'}
          </p>
        )}
        {list && list.items.length > 0 && (
          <ul className="tickets">
            {list.items.map((ticket) => (
              <TicketRow key={ticket.id} ticket={ticket} onChanged={refresh} />
            ))}
          </ul>
        )}
        {list && list.totalCount > list.pageSize && (
          <div className="pager">
            <button type="button" disabled={page <= 1} onClick={() => setPage((value) => value - 1)}>
              Previous
            </button>
            <span>
              Page {list.page} of {Math.ceil(list.totalCount / list.pageSize)}
            </span>
            <button
              type="button"
              disabled={page * list.pageSize >= list.totalCount}
              onClick={() => setPage((value) => value + 1)}
            >
              Next
            </button>
          </div>
        )}
      </section>
    </div>
  )
}

function AuthPage({ onSignedIn }: { onSignedIn: (session: AuthSession) => void }) {
  const [mode, setMode] = useState<'signup' | 'login'>('login')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmedEmail = email.trim()
    if (!trimmedEmail.includes('@')) {
      setFormError('Enter a valid email address.')
      return
    }
    if (password.length < 8) {
      setFormError('Password must be at least 8 characters.')
      return
    }

    setFormError(null)
    setSaving(true)
    try {
      const session = mode === 'signup'
        ? await signup(trimmedEmail, password)
        : await login(trimmedEmail, password)
      onSignedIn(session)
    } catch (caught) {
      setFormError(caught instanceof ApiError ? caught.message : 'Could not sign in.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <main className="auth-page">
      <form className="auth-card" onSubmit={onSubmit}>
        <p className="eyebrow">Support desk</p>
        <h1>{mode === 'signup' ? 'Create account' : 'Sign in'}</h1>
        <p className="lede">
          {mode === 'signup'
            ? 'Create an account to see and manage tickets.'
            : 'Sign in to see and manage tickets.'}
        </p>
        <label>
          Email
          <input
            type="email"
            autoComplete="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
          />
        </label>
        <label>
          Password
          <input
            type="password"
            autoComplete={mode === 'signup' ? 'new-password' : 'current-password'}
            value={password}
            onChange={(event) => setPassword(event.target.value)}
          />
        </label>
        {formError && <p className="field-error">{formError}</p>}
        <button type="submit" disabled={saving}>
          {saving ? 'Please wait…' : mode === 'signup' ? 'Create account' : 'Sign in'}
        </button>
        <button
          type="button"
          className="link"
          onClick={() => {
            setMode(mode === 'signup' ? 'login' : 'signup')
            setFormError(null)
          }}
        >
          {mode === 'signup' ? 'Already have an account? Sign in' : 'New here? Create an account'}
        </button>
      </form>
    </main>
  )
}

function SummaryPanel({ summary }: { summary: TicketSummary }) {
  return (
    <section className="summary" aria-label="Ticket counts">
      <CountGroup title="By status" options={STATUS_OPTIONS} counts={summary.byStatus} />
      <CountGroup title="By priority" options={PRIORITY_OPTIONS} counts={summary.byPriority} />
    </section>
  )
}

function CountGroup<T extends string>({
  title,
  options,
  counts,
}: {
  title: string
  options: { value: T; label: string }[]
  counts: Record<string, number>
}) {
  const max = Math.max(1, ...options.map((option) => counts[option.value] ?? 0))
  return (
    <div>
      <h2>{title}</h2>
      <ul className="counts">
        {options.map((option) => {
          const count = counts[option.value] ?? 0
          return (
            <li key={option.value}>
              <span>{option.label}</span>
              <span className="count-track" aria-hidden="true">
                <span className="count-fill" style={{ width: `${Math.round((count / max) * 100)}%` }} />
              </span>
              <span>{count}</span>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

function AccountIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <circle cx="12" cy="8" r="3.2" fill="none" stroke="currentColor" strokeWidth="1.8" />
      <path d="M5 19.2c1.4-3 4-4.5 7-4.5s5.6 1.5 7 4.5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
    </svg>
  )
}

function ProfileDialog({
  email,
  onClose,
  onSignOut,
}: {
  email: string
  onClose: () => void
  onSignOut: () => void
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog || dialog.open) return
    dialog.showModal()
  }, [])

  return (
    <dialog
      ref={dialogRef}
      className="modal profile-modal"
      aria-labelledby="profile-title"
      onClose={onClose}
      onClick={(event) => {
        if (event.target === dialogRef.current) dialogRef.current?.close()
      }}
    >
      <h2 id="profile-title">Account</h2>
      <p className="profile-email">{email}</p>
      <div className="modal-actions">
        <button type="button" onClick={() => dialogRef.current?.close()}>
          Close
        </button>
        <button type="button" onClick={onSignOut}>
          Log out
        </button>
      </div>
    </dialog>
  )
}

function CreateDialog({ onClose, onCreated }: { onClose: () => void; onCreated: () => void }) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [status, setStatus] = useState<TicketStatus>('open')
  const [priority, setPriority] = useState<TicketPriority>('medium')
  const [titleError, setTitleError] = useState<string | null>(null)
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog || dialog.open) return
    dialog.showModal()
  }, [])

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = title.trim()
    if (!trimmed) {
      setTitleError('Title is required.')
      return
    }
    if (trimmed.length > 120) {
      setTitleError('Title must be at most 120 characters.')
      return
    }

    setTitleError(null)
    setFormError(null)
    setSaving(true)
    try {
      await createTicket({
        title: trimmed,
        description: description.trim() || null,
        status,
        priority,
      })
      onCreated()
      dialogRef.current?.close()
    } catch (caught) {
      setFormError(caught instanceof ApiError ? caught.message : 'Could not create the ticket.')
      setSaving(false)
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className="modal"
      aria-labelledby="create-ticket-title"
      onClose={onClose}
      onClick={(event) => {
        if (event.target === dialogRef.current) dialogRef.current?.close()
      }}
    >
      <form onSubmit={onSubmit}>
        <h2 id="create-ticket-title">New ticket</h2>
        <label>
          <span className="label-line">
            <span>Title</span>
            <span className="hint">{title.trim().length}/120</span>
          </span>
          <input
            autoFocus
            value={title}
            maxLength={140}
            aria-invalid={titleError ? true : undefined}
            aria-describedby={titleError ? 'title-error' : undefined}
            onChange={(event) => {
              setTitle(event.target.value)
              setTitleError(null)
            }}
          />
        </label>
        {titleError && (
          <p id="title-error" className="field-error">
            {titleError}
          </p>
        )}
        <label>
          Description
          <textarea
            value={description}
            rows={4}
            maxLength={4000}
            onChange={(event) => setDescription(event.target.value)}
          />
        </label>
        <div className="pair">
          <label>
            Status
            <select value={status} onChange={(event) => setStatus(event.target.value as TicketStatus)}>
              {STATUS_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
          <label>
            Priority
            <select value={priority} onChange={(event) => setPriority(event.target.value as TicketPriority)}>
              {PRIORITY_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
        </div>
        {formError && <p className="field-error">{formError}</p>}
        <div className="modal-actions">
          <button type="button" onClick={() => dialogRef.current?.close()} disabled={saving}>
            Cancel
          </button>
          <button type="submit" className="primary" disabled={saving}>
            {saving ? 'Saving…' : 'Create ticket'}
          </button>
        </div>
      </form>
    </dialog>
  )
}

function TicketRow({ ticket, onChanged }: { ticket: Ticket; onChanged: () => void }) {
  const [pending, setPending] = useState(false)
  const [rowError, setRowError] = useState<string | null>(null)

  async function changeStatus(status: TicketStatus) {
    if (status === ticket.status) return
    setPending(true)
    setRowError(null)
    try {
      await updateTicket(ticket.id, {
        title: ticket.title,
        description: ticket.description,
        status,
        priority: ticket.priority,
      })
      onChanged()
    } catch (caught) {
      setRowError(caught instanceof ApiError ? caught.message : 'Could not update the ticket.')
    } finally {
      setPending(false)
    }
  }

  async function remove() {
    if (!window.confirm(`Delete "${ticket.title}"?`)) return
    setPending(true)
    setRowError(null)
    try {
      await deleteTicket(ticket.id)
      onChanged()
    } catch (caught) {
      setRowError(caught instanceof ApiError ? caught.message : 'Could not delete the ticket.')
      setPending(false)
    }
  }

  return (
    <li className="ticket">
      <div className="ticket-main">
        <h3>{ticket.title}</h3>
        {ticket.description && <p>{ticket.description}</p>}
        <p className="meta">Updated {new Date(ticket.updatedAt).toLocaleString()}</p>
      </div>
      <span className={`tag priority-${ticket.priority}`}>{labelFor(PRIORITY_OPTIONS, ticket.priority)}</span>
      <label>
        Status
        <select
          value={ticket.status}
          disabled={pending}
          onChange={(event) => void changeStatus(event.target.value as TicketStatus)}
        >
          {STATUS_OPTIONS.map((option) => (
            <option key={option.value} value={option.value}>
              {option.label}
            </option>
          ))}
        </select>
      </label>
      <button type="button" className="danger" disabled={pending} onClick={() => void remove()}>
        {pending ? 'Working…' : 'Delete'}
      </button>
      {rowError && <p className="field-error wide">{rowError}</p>}
    </li>
  )
}

function labelFor<T extends string>(options: { value: T; label: string }[], value: T): string {
  return options.find((option) => option.value === value)?.label ?? value
}
