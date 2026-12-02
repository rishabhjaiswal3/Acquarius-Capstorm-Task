import type { AuthSession, Ticket, TicketList, TicketPriority, TicketStatus, TicketSummary, TicketWrite } from './types'

const apiBase = import.meta.env.VITE_API_URL ?? ''
const tokenKey = 'ticket-tracker-token'
const emailKey = 'ticket-tracker-email'

export class ApiError extends Error {
  readonly status: number

  constructor(message: string, status: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

export function loadSession(): AuthSession | null {
  const token = localStorage.getItem(tokenKey)
  const email = localStorage.getItem(emailKey)
  if (!token || !email) return null
  return { token, email }
}

export function saveSession(session: AuthSession) {
  localStorage.setItem(tokenKey, session.token)
  localStorage.setItem(emailKey, session.email)
}

export function clearSession() {
  localStorage.removeItem(tokenKey)
  localStorage.removeItem(emailKey)
}

export function signup(email: string, password: string): Promise<AuthSession> {
  return request<AuthSession>('/auth/signup', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  })
}

export function login(email: string, password: string): Promise<AuthSession> {
  return request<AuthSession>('/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  })
}

export function listTickets(
  query: {
    status: TicketStatus | ''
    priority: TicketPriority | ''
    search: string
    page: number
    pageSize: number
  },
  signal: AbortSignal,
): Promise<TicketList> {
  const params = new URLSearchParams()
  if (query.status) params.set('status', query.status)
  if (query.priority) params.set('priority', query.priority)
  if (query.search) params.set('search', query.search)
  params.set('page', String(query.page))
  params.set('pageSize', String(query.pageSize))
  return request<TicketList>(`/tickets?${params}`, { signal })
}

export function getSummary(signal: AbortSignal): Promise<TicketSummary> {
  return request<TicketSummary>('/tickets/summary', { signal })
}

export function createTicket(body: TicketWrite): Promise<Ticket> {
  return request<Ticket>('/tickets', { method: 'POST', body: JSON.stringify(body) })
}

export function updateTicket(id: number, body: TicketWrite): Promise<Ticket> {
  return request<Ticket>(`/tickets/${id}`, { method: 'PUT', body: JSON.stringify(body) })
}

export function deleteTicket(id: number): Promise<void> {
  return request<void>(`/tickets/${id}`, { method: 'DELETE' })
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  let response: Response
  try {
    response = await fetch(`${apiBase}${path}`, {
      ...init,
      headers: {
        Accept: 'application/json',
        ...(init.body ? { 'Content-Type': 'application/json' } : {}),
        ...authHeader(),
        ...init.headers,
      },
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError('Cannot reach the API. Start the backend, then try again.', 0)
  }

  if (!response.ok) throw new ApiError(await readError(response), response.status)
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

function authHeader(): Record<string, string> {
  const token = localStorage.getItem(tokenKey)
  return token ? { Authorization: `Bearer ${token}` } : {}
}

async function readError(response: Response): Promise<string> {
  try {
    const body: unknown = await response.json()
    if (isRecord(body)) {
      const messages = fieldErrors(body.errors)
      if (messages.length > 0) return messages.join(' ')
      if (typeof body.title === 'string' && body.title.length > 0) return body.title
    }
  } catch {
    return `Request failed (${response.status}).`
  }
  return `Request failed (${response.status}).`
}

function fieldErrors(value: unknown): string[] {
  if (!isRecord(value)) return []
  return Object.values(value).flatMap((item) => (Array.isArray(item) ? item.filter(isString) : []))
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function isString(value: unknown): value is string {
  return typeof value === 'string'
}

export const STATUS_OPTIONS: { value: TicketStatus; label: string }[] = [
  { value: 'open', label: 'Open' },
  { value: 'in_progress', label: 'In progress' },
  { value: 'closed', label: 'Closed' },
]

export const PRIORITY_OPTIONS: { value: TicketPriority; label: string }[] = [
  { value: 'low', label: 'Low' },
  { value: 'medium', label: 'Medium' },
  { value: 'high', label: 'High' },
]
