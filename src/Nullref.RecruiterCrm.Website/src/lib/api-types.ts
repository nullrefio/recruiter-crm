import type { components, paths } from './api-schema'

/**
 * THE ONE MODULE the rest of the app imports wire types from. Everything here is an alias onto
 * `api-schema.d.ts`, which `npm run generate:types` writes from the committed contract
 * (`openapi.json`, produced by `ApiSpecTest`). Nothing is declared by hand: a renamed or retyped
 * field in the API becomes a compile error in the page that uses it.
 *
 * The schema names carry the C# suffixes (`ProspectStageConstants`, `...PaginatedResponseModel`);
 * the short names below are what the UI code uses.
 */
type S = components['schemas']

export type Guid = string
export type LocalDateTime = string

// ---- enums (names on the wire) -----------------------------------------------------------------
export type ProspectStage = S['ProspectStageConstants']
export type Channel = S['ChannelConstants']
export type ActivityType = S['ActivityTypeConstants']
export type Direction = S['DirectionConstants']
export type ConsentMethod = S['ConsentMethodConstants']
export type ConsentStatus = S['ConsentStatusConstants']
export type ContactDecisionReason = S['ContactDecisionReasonConstants']
export type ContactPointKind = S['ContactPointKindConstants']
export type ContactPointSource = S['ContactPointSourceConstants']
export type ContactPointType = S['ContactPointTypeConstants']
export type EnrollmentStatus = S['EnrollmentStatusConstants']
export type FollowUpTaskView = S['FollowUpTaskViewConstants']
export type HandoffSyncStatus = S['HandoffSyncStatusConstants']
export type MessageStatus = S['MessageStatusConstants']
export type SuppressionReason = S['SuppressionReasonConstants']
export type UserRole = S['UserRoleConstants']
export type Permission = S['PermissionConstants']

// ---- envelopes ---------------------------------------------------------------------------------
/** `PaginatedResponseModel<T>`; the schema has one concrete type per item type, all this shape. */
export type PagedResponse<T> = Omit<S['ProspectListModelPaginatedResponseModel'], 'items'> & {
  items: T[]
}
/** `ListItemsModel<T>`. */
export type ListResponse<T> = Omit<S['ConsentModelListItemsModel'], 'items'> & { items: T[] }
export type FieldErrorModel = S['FieldErrorModel']
/** 422 carries `errors`; other error bodies carry `errorMessage`. */
export type ErrorResponseModel = Partial<S['UnprocessableEntityResponseModel']> &
  Partial<S['ErrorMessageResponseModel']>

// ---- models ------------------------------------------------------------------------------------
export type LoginModel = S['LoginModel']
export type TokenResultModel = S['TokenResultModel']
export type CurrentUserModel = S['CurrentUserModel']
export type ChangePasswordModel = S['ChangePasswordModel']
export type RolePermissionsModel = S['RolePermissionsModel']
export type UserModel = S['UserModel']
export type TeamModel = S['TeamModel']

export type ContactPointModel = S['ContactPointModel']
export type ProspectListModel = S['ProspectListModel']
export type ProspectModel = S['ProspectModel']
export type ChangeProspectStageModel = S['ChangeProspectStageModel']
export type ReassignProspectModel = S['ReassignProspectModel']
export type ContactDecisionModel = S['ContactDecisionModel']
export type ProspectContactabilityModel = S['ProspectContactabilityModel']
export type CreateContactPointModel = S['CreateContactPointModel']
export type UpdateContactPointModel = S['UpdateContactPointModel']
export type ConsentModel = S['ConsentModel']
export type RecordConsentModel = S['RecordConsentModel']
export type WithdrawConsentModel = S['WithdrawConsentModel']
export type ActivityModel = S['ActivityModel']
export type LogActivityModel = S['LogActivityModel']
export type HandoffModel = S['HandoffModel']

export type FollowUpTaskModel = S['FollowUpTaskModel']
export type FollowUpSummaryModel = S['FollowUpSummaryModel']
export type CreateFollowUpTaskModel = S['CreateFollowUpTaskModel']
export type WriteFollowUpTaskModel = S['CreateFollowUpTaskModel']

export type MergeFieldModel = S['MergeFieldModel']
export type MessageTemplateListModel = S['MessageTemplateListModel']
export type MessageTemplateModel = S['MessageTemplateModel']
export type CreateMessageTemplateModel = S['CreateMessageTemplateModel']
export type UpdateMessageTemplateModel = S['UpdateMessageTemplateModel']
export type PreviewMessageTemplateModel = S['PreviewMessageTemplateModel']
export type MessageTemplatePreviewModel = S['MessageTemplatePreviewModel']

export type SequenceStepModel = S['SequenceStepModel']
export type SequenceListModel = S['SequenceListModel']
export type SequenceModel = S['SequenceModel']
export type WriteSequenceStepModel = S['WriteSequenceStepModel']
export type CreateSequenceModel = S['CreateSequenceModel']
export type UpdateSequenceModel = S['UpdateSequenceModel']
export type ReplaceSequenceStepsModel = S['ReplaceSequenceStepsModel']
export type EnrollmentModel = S['EnrollmentModel']
export type EnrollProspectsModel = S['EnrollProspectsModel']
export type EnrollmentResultModel = S['EnrollmentResultModel']

export type MessageModel = S['MessageModel']
export type MessagingStatusModel = S['MessagingStatusModel']
export type SuppressionModel = S['SuppressionModel']
export type CreateSuppressionModel = S['CreateSuppressionModel']

export type SourcingSearchQuery = S['SourcingSearchQueryModel']
export type SourcedProviderModel = S['SourcedProviderModel']
export type AddSourcedProspectsModel = S['AddSourcedProspectsModel']
export type SourcedProspectResultModel = S['SourcedProspectResultModel']
export type SavedSearchModel = S['SavedSearchModel']
export type WriteSavedSearchModel = S['WriteSavedSearchModel']

// ---- list queries -------------------------------------------------------------------------------
/** Query-string parameters of a GET route, camel-cased (ASP.NET binds them case-insensitively). */
type Camel<T> = { [K in keyof T as Uncapitalize<K & string>]?: T[K] }
type QueryOf<P extends keyof paths> = paths[P] extends { get: { parameters: { query: infer Q } } }
  ? Camel<Q>
  : never

export type ProspectListQuery = QueryOf<'/api/v1/prospect'>
export type FollowUpTaskListQuery = QueryOf<'/api/v1/follow-up'>
export type ActivityListQuery = QueryOf<'/api/v1/prospect/{prospectId}/activity'>
export type MessageTemplateListQuery = QueryOf<'/api/v1/message-template'>
export type SequenceListQuery = QueryOf<'/api/v1/sequence'>
export type EnrollmentListQuery = QueryOf<'/api/v1/enrollment'>
export type MessageListQuery = QueryOf<'/api/v1/message'>
export type SuppressionListQuery = QueryOf<'/api/v1/suppression'>
