import type * as T from './api-types'

/**
 * The only module that calls `fetch`. Components reach it through `queries.ts` and never directly.
 *
 * Auth has one source: `AuthProvider` hands the token to `setAuthToken`. A 401 (no or bad token) or a
 * 423 (invalid token) on an authenticated request fires `UNAUTHORIZED_EVENT`, which `AuthProvider`
 * alone handles by signing out. A 403 is a refusal of one action (the role lacks the permission) and
 * does not sign anyone out, except on `auth/me`, where it means the seat itself is deactivated.
 */
const BASE = (import.meta.env?.VITE_API_URL as string | undefined) ?? '/api/v1'

export const UNAUTHORIZED_EVENT = 'recruitercrm:unauthorized'

let authToken: string | null = null

export function setAuthToken(token: string | null): void {
  authToken = token
}

export class ApiError extends Error {
  readonly status: number
  /** Field name to messages, from a 422 body. */
  readonly fieldErrors: Record<string, string[]>

  constructor(status: number, message: string, fieldErrors: Record<string, string[]> = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

/** A message safe to show a person: the API's own wording where it gave one. */
export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 403) return 'Your role does not allow this.'
    if (error.status === 429) return 'Too many requests. Wait a moment and try again.'
    if (error.status >= 500) return 'The server had a problem. Try again in a moment.'
    return error.message
  }
  if (error instanceof Error) return error.message
  return 'Something went wrong.'
}

function notifyUnauthorized(): void {
  if (typeof window !== 'undefined') window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
}

/** Builds `?a=1&b=x&b=y`: arrays repeat the key, empty values are left out. */
export function toQuery(params: object | undefined): string {
  if (!params) return ''
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === '') continue
    if (Array.isArray(value)) {
      for (const item of value)
        if (item !== undefined && item !== null && item !== '') search.append(key, String(item))
    } else {
      search.append(key, String(value))
    }
  }
  const text = search.toString()
  return text ? `?${text}` : ''
}

function readFieldErrors(body: T.ErrorResponseModel): Record<string, string[]> {
  const out: Record<string, string[]> = {}
  for (const [field, errors] of Object.entries(body.errors ?? {})) {
    out[field] = errors.map((e) => e.message)
  }
  return out
}

async function request<R>(method: string, path: string, body?: unknown): Promise<R> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  const authenticated = authToken !== null
  if (authToken) headers.Authorization = `Bearer ${authToken}`

  const res = await fetch(`${BASE}${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (!res.ok) {
    if (authenticated && (res.status === 401 || res.status === 423)) notifyUnauthorized()
    if (authenticated && res.status === 403 && path === '/auth/me') notifyUnauthorized()

    let message = `Request failed with status ${res.status}`
    let fieldErrors: Record<string, string[]> = {}
    try {
      const parsed = (await res.json()) as T.ErrorResponseModel
      fieldErrors = readFieldErrors(parsed)
      const first = Object.values(fieldErrors)[0]?.[0]
      if (parsed.errorMessage) message = parsed.errorMessage
      else if (first) message = first
      else if (parsed.title) message = parsed.title
    } catch {
      // The body was not JSON: keep the status-based message.
    }
    throw new ApiError(res.status, message, fieldErrors)
  }

  if (res.status === 204) return undefined as R
  const text = await res.text()
  return (text ? JSON.parse(text) : undefined) as R
}

const get = <R>(path: string, query?: object) => request<R>('GET', `${path}${toQuery(query)}`)
const post = <R>(path: string, body?: unknown) => request<R>('POST', path, body ?? {})
const put = <R>(path: string, body?: unknown) => request<R>('PUT', path, body ?? {})
const del = (path: string) => request<void>('DELETE', path)

type Paged<R> = Promise<T.PagedResponse<R>>
type Listed<R> = Promise<T.ListResponse<R>>
const p = (id: string) => `/prospect/${id}`

export const api = {
  // auth
  login: (model: T.LoginModel) => post<T.TokenResultModel>('/auth/login', model),
  me: () => get<T.CurrentUserModel>('/auth/me'),
  // lookups
  users: (query?: object): Paged<T.UserModel> => get('/user', query),
  teams: (): Listed<T.TeamModel> => get('/team'),
  roles: (): Listed<T.RolePermissionsModel> => get('/role'),
  messagingStatus: () => get<T.MessagingStatusModel>('/messaging-status'),
  // follow-ups
  followUps: (query?: T.FollowUpTaskListQuery): Paged<T.FollowUpTaskModel> =>
    get('/follow-up', query),
  followUpSummary: () => get<T.FollowUpSummaryModel>('/follow-up/summary'),
  completeFollowUp: (id: string) => post<T.FollowUpTaskModel>(`/follow-up/${id}/complete`),
  reopenFollowUp: (id: string) => post<T.FollowUpTaskModel>(`/follow-up/${id}/reopen`),
  createFollowUp: (prospectId: string, model: T.WriteFollowUpTaskModel) =>
    post<T.FollowUpTaskModel>(`${p(prospectId)}/follow-up`, model),
  // prospects
  prospects: (query?: T.ProspectListQuery): Paged<T.ProspectListModel> => get('/prospect', query),
  prospect: (id: string) => get<T.ProspectModel>(p(id)),
  contactability: (id: string) => get<T.ProspectContactabilityModel>(`${p(id)}/contactability`),
  changeStage: (id: string, model: T.ChangeProspectStageModel) =>
    put<T.ProspectModel>(`${p(id)}/stage`, model),
  reassign: (id: string, model: T.ReassignProspectModel) =>
    put<T.ProspectModel>(`${p(id)}/owner`, model),
  contactPoints: (id: string): Listed<T.ContactPointModel> => get(`${p(id)}/contact-point`),
  createContactPoint: (id: string, model: T.CreateContactPointModel) =>
    post<T.ContactPointModel>(`${p(id)}/contact-point`, model),
  updateContactPoint: (id: string, contactPointId: string, model: T.UpdateContactPointModel) =>
    put<T.ContactPointModel>(`${p(id)}/contact-point/${contactPointId}`, model),
  consents: (id: string): Listed<T.ConsentModel> => get(`${p(id)}/consent`),
  recordConsent: (id: string, model: T.RecordConsentModel) =>
    post<T.ConsentModel>(`${p(id)}/consent`, model),
  withdrawConsent: (id: string, consentId: string, model: T.WithdrawConsentModel) =>
    post<T.ConsentModel>(`${p(id)}/consent/${consentId}/withdraw`, model),
  activities: (id: string, query?: T.ActivityListQuery): Paged<T.ActivityModel> =>
    get(`${p(id)}/activity`, query),
  logActivity: (id: string, model: T.LogActivityModel) =>
    post<T.ActivityModel>(`${p(id)}/activity`, model),
  handoff: (id: string) => get<T.HandoffModel>(`${p(id)}/handoff`),
  handOff: (id: string) => post<T.HandoffModel>(`${p(id)}/handoff`),
  retryHandoff: (id: string) => post<T.HandoffModel>(`${p(id)}/handoff/retry`),
  // sourcing
  sourcingSearch: (query: T.SourcingSearchQuery): Paged<T.SourcedProviderModel> =>
    get('/sourcing/search', query),
  addSourced: (model: T.AddSourcedProspectsModel): Listed<T.SourcedProspectResultModel> =>
    post('/sourcing/prospect', model),
  savedSearches: (): Listed<T.SavedSearchModel> => get('/saved-search'),
  createSavedSearch: (model: T.WriteSavedSearchModel) =>
    post<T.SavedSearchModel>('/saved-search', model),
  deleteSavedSearch: (id: string) => del(`/saved-search/${id}`),
  runSavedSearch: (id: string, pageNumber = 1, pageSize = 25): Paged<T.SourcedProviderModel> =>
    post(`/saved-search/${id}/run?pageNumber=${pageNumber}&pageSize=${pageSize}`),
  // templates
  templates: (query?: T.MessageTemplateListQuery): Paged<T.MessageTemplateListModel> =>
    get('/message-template', query),
  template: (id: string) => get<T.MessageTemplateModel>(`/message-template/${id}`),
  mergeFields: (): Listed<T.MergeFieldModel> => get('/message-template/merge-field'),
  previewTemplate: (model: T.PreviewMessageTemplateModel) =>
    post<T.MessageTemplatePreviewModel>('/message-template/preview', model),
  createTemplate: (model: T.CreateMessageTemplateModel) =>
    post<T.MessageTemplateModel>('/message-template', model),
  updateTemplate: (id: string, model: T.UpdateMessageTemplateModel) =>
    put<T.MessageTemplateModel>(`/message-template/${id}`, model),
  // sequences and enrolments
  sequences: (query?: T.SequenceListQuery): Paged<T.SequenceListModel> => get('/sequence', query),
  sequence: (id: string) => get<T.SequenceModel>(`/sequence/${id}`),
  createSequence: (model: T.CreateSequenceModel) => post<T.SequenceModel>('/sequence', model),
  updateSequence: (id: string, model: T.UpdateSequenceModel) =>
    put<T.SequenceModel>(`/sequence/${id}`, model),
  replaceSteps: (id: string, model: T.ReplaceSequenceStepsModel) =>
    put<T.SequenceModel>(`/sequence/${id}/step`, model),
  enroll: (sequenceId: string, model: T.EnrollProspectsModel): Listed<T.EnrollmentResultModel> =>
    post(`/sequence/${sequenceId}/enrollment`, model),
  enrollments: (query?: T.EnrollmentListQuery): Paged<T.EnrollmentModel> =>
    get('/enrollment', query),
  pauseEnrollment: (id: string) => post<T.EnrollmentModel>(`/enrollment/${id}/pause`),
  resumeEnrollment: (id: string) => post<T.EnrollmentModel>(`/enrollment/${id}/resume`),
  removeEnrollment: (id: string) => post<T.EnrollmentModel>(`/enrollment/${id}/remove`),
  // outbox
  messages: (query?: T.MessageListQuery): Paged<T.MessageModel> => get('/message', query),
  // suppression
  suppressions: (query?: T.SuppressionListQuery): Paged<T.SuppressionModel> =>
    get('/suppression', query),
  createSuppression: (model: T.CreateSuppressionModel) =>
    post<T.SuppressionModel>('/suppression', model),
  deleteSuppression: (id: string) => del(`/suppression/${id}`),
}
