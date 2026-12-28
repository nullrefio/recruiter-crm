import type { CurrentUserModel, Permission } from './api-types'

/**
 * Permission helpers. The server is the authority (it answers 403 or 404); these only decide what to
 * show. `hasAny` mirrors the API's `[HasPermission(a, b)]`, which is an OR.
 */
export function hasPermission(
  user: Pick<CurrentUserModel, 'permissions'> | null | undefined,
  permission: Permission,
): boolean {
  return !!user && (user.permissions ?? []).includes(permission)
}

export function hasAny(
  user: Pick<CurrentUserModel, 'permissions'> | null | undefined,
  permissions: readonly Permission[],
): boolean {
  if (permissions.length === 0) return !!user
  return permissions.some((permission) => hasPermission(user, permission))
}

/** What the "which prospects can I see" scope of this user is, for a hint under the list. */
export function prospectScope(
  user: Pick<CurrentUserModel, 'permissions'> | null,
): 'all' | 'team' | 'own' | 'none' {
  if (hasPermission(user, 'ViewAllProspects')) return 'all'
  if (hasPermission(user, 'ViewTeamProspects')) return 'team'
  if (hasPermission(user, 'ViewOwnProspects')) return 'own'
  return 'none'
}

/** Reassigning is a team-lead / admin action: the API needs the team or all view permission for it. */
export function canReassign(user: Pick<CurrentUserModel, 'permissions'> | null): boolean {
  return (
    hasPermission(user, 'EditProspects') &&
    (hasPermission(user, 'ViewTeamProspects') || hasPermission(user, 'ViewAllProspects'))
  )
}
