export type TicketStatus = 'open' | 'in_progress' | 'closed'
export type TicketPriority = 'low' | 'medium' | 'high'

export interface Ticket {
  id: number
  title: string
  description: string | null
  status: TicketStatus
  priority: TicketPriority
  createdAt: string
  updatedAt: string
}

export interface TicketList {
  items: Ticket[]
  page: number
  pageSize: number
  totalCount: number
}

export interface TicketSummary {
  byStatus: Record<TicketStatus, number>
  byPriority: Record<TicketPriority, number>
}

export interface TicketWrite {
  title: string
  description: string | null
  status: TicketStatus
  priority: TicketPriority
}

export interface AuthSession {
  token: string
  email: string
}
