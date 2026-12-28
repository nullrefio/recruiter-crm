import { describe, expect, it } from 'vitest'
import type { Permission } from './api-types'
import { canReassign, hasAny, hasPermission, prospectScope } from './permissions'
import { appRoutes, routeFor, visibleRoutes } from '../routes'

const user = (permissions: Permission[]) => ({ permissions })

describe('permission helpers', () => {
  it('hasPermission is false for no user', () => {
    expect(hasPermission(null, 'EditProspects')).toBe(false)
    expect(hasPermission(undefined, 'EditProspects')).toBe(false)
  })

  it('hasAny is an OR, like the API attribute', () => {
    const u = user(['ViewOutbox'])
    expect(hasAny(u, ['ManageUsers', 'ViewOutbox'])).toBe(true)
    expect(hasAny(u, ['ManageUsers', 'ManageSettings'])).toBe(false)
  })

  it('an empty list means any signed-in user', () => {
    expect(hasAny(user([]), [])).toBe(true)
    expect(hasAny(null, [])).toBe(false)
  })

  it('tolerates a user whose permission list is absent', () => {
    expect(
      hasPermission({ permissions: undefined as unknown as Permission[] }, 'EditProspects'),
    ).toBe(false)
  })

  it('works out the prospect scope, widest first', () => {
    expect(prospectScope(user(['ViewOwnProspects', 'ViewAllProspects']))).toBe('all')
    expect(prospectScope(user(['ViewOwnProspects', 'ViewTeamProspects']))).toBe('team')
    expect(prospectScope(user(['ViewOwnProspects']))).toBe('own')
    expect(prospectScope(user([]))).toBe('none')
    expect(prospectScope(null)).toBe('none')
  })

  it('only a team or all viewer who can edit may reassign', () => {
    expect(canReassign(user(['EditProspects', 'ViewOwnProspects']))).toBe(false)
    expect(canReassign(user(['EditProspects', 'ViewTeamProspects']))).toBe(true)
    expect(canReassign(user(['ViewAllProspects']))).toBe(false)
  })
})

describe('route gating table', () => {
  const labels = (permissions: Permission[]) => visibleRoutes(user(permissions)).map((r) => r.label)

  it('shows a signed-out visitor no app routes', () => {
    expect(visibleRoutes(null)).toEqual([])
  })

  it('shows a viewer only Today and Prospects', () => {
    expect(labels(['ViewOwnProspects'])).toEqual(['Today', 'Prospects'])
  })

  it('shows each gated page only with its permission', () => {
    expect(labels(['SourceProspects'])).toContain('Sourcing')
    expect(labels(['ViewSequences'])).toContain('Sequences')
    expect(labels(['ViewTemplates'])).toContain('Templates')
    expect(labels(['ViewOutbox'])).toContain('Outbox')
    expect(labels(['ManageSuppression'])).toContain('Admin')
    expect(labels(['ManageUsers'])).toContain('Admin')
    expect(labels(['EditProspects'])).not.toContain('Admin')
  })

  it('finds the route that owns a path, including detail paths', () => {
    expect(routeFor('/prospects/abc')?.label).toBe('Prospects')
    expect(routeFor('/nowhere')).toBeUndefined()
  })

  it('has unique paths', () => {
    const paths = appRoutes.map((r) => r.path)
    expect(new Set(paths).size).toBe(paths.length)
  })
})
