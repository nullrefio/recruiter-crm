import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { QueryClient } from '@tanstack/react-query'
import { ApiError, api } from './api'
import type * as T from './api-types'

/**
 * Every server read and write goes through this file. Pages call these hooks and never `fetch`, and
 * never copy server data into component state. `queryKeys` is the single place keys are built, so an
 * invalidation names exactly what it refreshes.
 */
export const queryKeys = {
  me: () => ['auth', 'me'] as const,
  messagingStatus: () => ['messaging-status'] as const,
  users: (params?: object) => ['users', params ?? {}] as const,
  teams: () => ['teams'] as const,
  roles: () => ['roles'] as const,
  followUps: {
    all: () => ['follow-ups'] as const,
    list: (params?: T.FollowUpTaskListQuery) => ['follow-ups', 'list', params ?? {}] as const,
    summary: () => ['follow-ups', 'summary'] as const,
  },
  prospects: {
    all: () => ['prospects'] as const,
    list: (params?: T.ProspectListQuery) => ['prospects', 'list', params ?? {}] as const,
    detail: (id: string) => ['prospects', 'detail', id] as const,
    contactability: (id: string) => ['prospects', 'detail', id, 'contactability'] as const,
    contactPoints: (id: string) => ['prospects', 'detail', id, 'contact-points'] as const,
    consents: (id: string) => ['prospects', 'detail', id, 'consents'] as const,
    activities: (id: string, params?: T.ActivityListQuery) =>
      ['prospects', 'detail', id, 'activities', params ?? {}] as const,
    handoff: (id: string) => ['prospects', 'detail', id, 'handoff'] as const,
  },
  sourcing: {
    search: (params: T.SourcingSearchQuery | null) => ['sourcing', 'search', params] as const,
    saved: () => ['sourcing', 'saved'] as const,
  },
  templates: {
    all: () => ['templates'] as const,
    list: (params?: T.MessageTemplateListQuery) => ['templates', 'list', params ?? {}] as const,
    detail: (id: string) => ['templates', 'detail', id] as const,
    mergeFields: () => ['templates', 'merge-fields'] as const,
    preview: (model: T.PreviewMessageTemplateModel) => ['templates', 'preview', model] as const,
  },
  sequences: {
    all: () => ['sequences'] as const,
    list: (params?: T.SequenceListQuery) => ['sequences', 'list', params ?? {}] as const,
    detail: (id: string) => ['sequences', 'detail', id] as const,
  },
  enrollments: {
    all: () => ['enrollments'] as const,
    list: (params?: T.EnrollmentListQuery) => ['enrollments', 'list', params ?? {}] as const,
  },
  messages: {
    all: () => ['messages'] as const,
    list: (params?: T.MessageListQuery) => ['messages', 'list', params ?? {}] as const,
  },
  suppressions: {
    all: () => ['suppressions'] as const,
    list: (params?: T.SuppressionListQuery) => ['suppressions', 'list', params ?? {}] as const,
  },
}

// ---- reads -------------------------------------------------------------------------------------

export const useMe = (enabled: boolean) =>
  useQuery({ queryKey: queryKeys.me(), queryFn: api.me, enabled, staleTime: 60_000 })

export const useMessagingStatus = (enabled = true) =>
  useQuery({ queryKey: queryKeys.messagingStatus(), queryFn: api.messagingStatus, enabled })

export const useUsers = (params: object = { pageSize: 100 }) =>
  useQuery({ queryKey: queryKeys.users(params), queryFn: () => api.users(params) })

export const useTeams = (enabled = true) =>
  useQuery({ queryKey: queryKeys.teams(), queryFn: api.teams, enabled })

export const useRoles = (enabled = true) =>
  useQuery({ queryKey: queryKeys.roles(), queryFn: api.roles, enabled })

export const useFollowUps = (params: T.FollowUpTaskListQuery) =>
  useQuery({ queryKey: queryKeys.followUps.list(params), queryFn: () => api.followUps(params) })

export const useFollowUpSummary = () =>
  useQuery({ queryKey: queryKeys.followUps.summary(), queryFn: api.followUpSummary })

export const useProspects = (params: T.ProspectListQuery) =>
  useQuery({
    queryKey: queryKeys.prospects.list(params),
    queryFn: () => api.prospects(params),
    placeholderData: (previous) => previous,
  })

export const useProspect = (id: string) =>
  useQuery({ queryKey: queryKeys.prospects.detail(id), queryFn: () => api.prospect(id) })

export const useContactability = (id: string) =>
  useQuery({
    queryKey: queryKeys.prospects.contactability(id),
    queryFn: () => api.contactability(id),
  })

export const useConsents = (id: string) =>
  useQuery({ queryKey: queryKeys.prospects.consents(id), queryFn: () => api.consents(id) })

export const useActivities = (id: string, params: T.ActivityListQuery = { pageSize: 50 }) =>
  useQuery({
    queryKey: queryKeys.prospects.activities(id, params),
    queryFn: () => api.activities(id, params),
  })

/** `null` is the real answer "this prospect has not been handed off" (the API says 404), not a stub. */
export const useHandoff = (id: string) =>
  useQuery({
    queryKey: queryKeys.prospects.handoff(id),
    queryFn: async (): Promise<T.HandoffModel | null> => {
      try {
        return await api.handoff(id)
      } catch (error) {
        if (error instanceof ApiError && error.status === 404) return null
        throw error
      }
    },
  })

export const useSourcingSearch = (params: T.SourcingSearchQuery | null) =>
  useQuery({
    queryKey: queryKeys.sourcing.search(params),
    queryFn: () => api.sourcingSearch(params as T.SourcingSearchQuery),
    enabled: params !== null,
    placeholderData: (previous) => previous,
  })

export const useSavedSearches = (enabled = true) =>
  useQuery({ queryKey: queryKeys.sourcing.saved(), queryFn: api.savedSearches, enabled })

export const useTemplates = (params: T.MessageTemplateListQuery = { pageSize: 100 }) =>
  useQuery({ queryKey: queryKeys.templates.list(params), queryFn: () => api.templates(params) })

export const useTemplate = (id: string | null) =>
  useQuery({
    queryKey: queryKeys.templates.detail(id ?? ''),
    queryFn: () => api.template(id ?? ''),
    enabled: id !== null,
  })

export const useMergeFields = () =>
  useQuery({
    queryKey: queryKeys.templates.mergeFields(),
    queryFn: api.mergeFields,
    staleTime: Infinity,
  })

export const useSequences = (params: T.SequenceListQuery = { pageSize: 100 }) =>
  useQuery({ queryKey: queryKeys.sequences.list(params), queryFn: () => api.sequences(params) })

export const useSequence = (id: string | null) =>
  useQuery({
    queryKey: queryKeys.sequences.detail(id ?? ''),
    queryFn: () => api.sequence(id ?? ''),
    enabled: id !== null,
  })

export const useEnrollments = (params: T.EnrollmentListQuery, enabled = true) =>
  useQuery({
    queryKey: queryKeys.enrollments.list(params),
    queryFn: () => api.enrollments(params),
    enabled,
  })

export const useMessages = (params: T.MessageListQuery, enabled = true) =>
  useQuery({
    queryKey: queryKeys.messages.list(params),
    queryFn: () => api.messages(params),
    enabled,
    placeholderData: (previous) => previous,
  })

export const useSuppressions = (params: T.SuppressionListQuery, enabled = true) =>
  useQuery({
    queryKey: queryKeys.suppressions.list(params),
    queryFn: () => api.suppressions(params),
    enabled,
    placeholderData: (previous) => previous,
  })

// ---- writes ------------------------------------------------------------------------------------

/** What changes on a prospect's page and in the lists that show it. */
function refreshProspect(qc: QueryClient, id: string): Promise<unknown> {
  return Promise.all([
    qc.invalidateQueries({ queryKey: queryKeys.prospects.detail(id) }),
    qc.invalidateQueries({ queryKey: [...queryKeys.prospects.all(), 'list'] }),
    qc.invalidateQueries({ queryKey: queryKeys.followUps.all() }),
  ])
}

export function useCompleteFollowUp() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => api.completeFollowUp(id),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.followUps.all() }),
  })
}

export function useReopenFollowUp() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => api.reopenFollowUp(id),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.followUps.all() }),
  })
}

export function useCreateFollowUp(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.WriteFollowUpTaskModel) => api.createFollowUp(prospectId, model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.followUps.all() }),
  })
}

export function useChangeStage(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.ChangeProspectStageModel) => api.changeStage(prospectId, model),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useReassign(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.ReassignProspectModel) => api.reassign(prospectId, model),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useCreateContactPoint(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.CreateContactPointModel) => api.createContactPoint(prospectId, model),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useUpdateContactPoint(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (v: { contactPointId: string; model: T.UpdateContactPointModel }) =>
      api.updateContactPoint(prospectId, v.contactPointId, v.model),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useRecordConsent(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.RecordConsentModel) => api.recordConsent(prospectId, model),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useWithdrawConsent(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (v: { consentId: string; reason?: string }) =>
      api.withdrawConsent(prospectId, v.consentId, { reason: v.reason }),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useLogActivity(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.LogActivityModel) => api.logActivity(prospectId, model),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useHandOff(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: () => api.handOff(prospectId),
    onSuccess: () =>
      Promise.all([
        refreshProspect(qc, prospectId),
        qc.invalidateQueries({ queryKey: queryKeys.enrollments.all() }),
      ]),
  })
}

export function useRetryHandoff(prospectId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: () => api.retryHandoff(prospectId),
    onSuccess: () => refreshProspect(qc, prospectId),
  })
}

export function useAddSourced() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.AddSourcedProspectsModel) => api.addSourced(model),
    onSuccess: () =>
      Promise.all([
        qc.invalidateQueries({ queryKey: ['sourcing', 'search'] }),
        qc.invalidateQueries({ queryKey: [...queryKeys.prospects.all(), 'list'] }),
      ]),
  })
}

export function useCreateSavedSearch() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.WriteSavedSearchModel) => api.createSavedSearch(model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.sourcing.saved() }),
  })
}

export function useDeleteSavedSearch() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => api.deleteSavedSearch(id),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.sourcing.saved() }),
  })
}

/** Running a saved search updates its last-run fields, so the saved list is refreshed too. */
export function useRunSavedSearch() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (v: { id: string; pageNumber?: number }) => api.runSavedSearch(v.id, v.pageNumber),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.sourcing.saved() }),
  })
}

/** The server renders the preview (and names any unknown merge field); `null` means nothing to preview yet. */
export const usePreviewTemplate = (model: T.PreviewMessageTemplateModel | null) =>
  useQuery({
    queryKey: queryKeys.templates.preview(model ?? { channel: 'Sms', body: '' }),
    queryFn: () => api.previewTemplate(model as T.PreviewMessageTemplateModel),
    enabled: model !== null,
    staleTime: 0,
    placeholderData: (previous) => previous,
  })

export function useCreateTemplate() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.CreateMessageTemplateModel) => api.createTemplate(model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.templates.all() }),
  })
}

export function useUpdateTemplate(id: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.UpdateMessageTemplateModel) => api.updateTemplate(id, model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.templates.all() }),
  })
}

export function useCreateSequence() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.CreateSequenceModel) => api.createSequence(model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.sequences.all() }),
  })
}

export function useUpdateSequence(id: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.UpdateSequenceModel) => api.updateSequence(id, model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.sequences.all() }),
  })
}

export function useReplaceSteps(id: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.ReplaceSequenceStepsModel) => api.replaceSteps(id, model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.sequences.all() }),
  })
}

function refreshEnrollments(qc: QueryClient): Promise<unknown> {
  return Promise.all([
    qc.invalidateQueries({ queryKey: queryKeys.enrollments.all() }),
    qc.invalidateQueries({ queryKey: queryKeys.sequences.all() }),
  ])
}

export function useEnroll(sequenceId: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (prospectIds: string[]) => api.enroll(sequenceId, { prospectIds }),
    onSuccess: () => refreshEnrollments(qc),
  })
}

export function useEnrollmentAction(action: 'pause' | 'resume' | 'remove') {
  const qc = useQueryClient()
  const call = {
    pause: api.pauseEnrollment,
    resume: api.resumeEnrollment,
    remove: api.removeEnrollment,
  }[action]
  return useMutation({
    mutationFn: (id: string) => call(id),
    onSuccess: () => refreshEnrollments(qc),
  })
}

export function useCreateSuppression() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (model: T.CreateSuppressionModel) => api.createSuppression(model),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.suppressions.all() }),
  })
}

export function useDeleteSuppression() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => api.deleteSuppression(id),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.suppressions.all() }),
  })
}
