import type { CurrentUserModel, Permission } from './lib/api-types'
import { hasAny } from './lib/permissions'

/**
 * The signed-in areas of the site, in nav order. `anyOf` is the permission list a user needs to see
 * the page (an OR, like the API's `[HasPermission(a, b)]`); an empty list means any signed-in user.
 * Both the nav (which hides what a user lacks) and the route guard (which refuses a typed-in URL)
 * read this one table. The server still answers 403/404 for anything the UI let through by mistake.
 */
export interface AppRoute {
  path: string
  label: string
  anyOf: readonly Permission[]
}

export const appRoutes: readonly AppRoute[] = [
  { path: '/today', label: 'Today', anyOf: [] },
  { path: '/prospects', label: 'Prospects', anyOf: [] },
  { path: '/sourcing', label: 'Sourcing', anyOf: ['SourceProspects'] },
  { path: '/sequences', label: 'Sequences', anyOf: ['ViewSequences'] },
  { path: '/templates', label: 'Templates', anyOf: ['ViewTemplates'] },
  { path: '/outbox', label: 'Outbox', anyOf: ['ViewOutbox'] },
  { path: '/admin', label: 'Admin', anyOf: ['ManageSuppression', 'ManageUsers', 'ManageSettings'] },
]

export function routeFor(path: string): AppRoute | undefined {
  return appRoutes.find((r) => path === r.path || path.startsWith(`${r.path}/`))
}

/** The nav entries a user may see: what they lack is hidden (the server still answers 403 if asked). */
export function visibleRoutes(
  user: Pick<CurrentUserModel, 'permissions'> | null | undefined,
): AppRoute[] {
  if (!user) return []
  return appRoutes.filter((r) => r.anyOf.length === 0 || hasAny(user, r.anyOf))
}
