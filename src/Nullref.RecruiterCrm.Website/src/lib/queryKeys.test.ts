import { describe, expect, it } from 'vitest'
import { shouldRetry } from './queryClient'
import { ApiError } from './api'
import { queryKeys } from './queries'

describe('queryKeys factory', () => {
  it('is deterministic: the same inputs give equal keys', () => {
    expect(queryKeys.prospects.list({ pageNumber: 2, search: 'a' })).toEqual(
      queryKeys.prospects.list({ pageNumber: 2, search: 'a' }),
    )
    expect(queryKeys.prospects.detail('x')).toEqual(queryKeys.prospects.detail('x'))
  })

  it('differs when a parameter or an id differs', () => {
    expect(queryKeys.prospects.list({ pageNumber: 1 })).not.toEqual(
      queryKeys.prospects.list({ pageNumber: 2 }),
    )
    expect(queryKeys.prospects.detail('a')).not.toEqual(queryKeys.prospects.detail('b'))
  })

  it("nests a prospect's sub-resources under its detail key, so one invalidation refreshes them all", () => {
    const detail = queryKeys.prospects.detail('p1')
    for (const key of [
      queryKeys.prospects.contactability('p1'),
      queryKeys.prospects.contactPoints('p1'),
      queryKeys.prospects.consents('p1'),
      queryKeys.prospects.activities('p1'),
      queryKeys.prospects.handoff('p1'),
    ]) {
      expect(key.slice(0, detail.length)).toEqual([...detail])
    }
  })

  it('keeps lists under the resource root so a write can invalidate every page of it', () => {
    expect(queryKeys.prospects.list()[0]).toBe(queryKeys.prospects.all()[0])
    expect(queryKeys.sequences.detail('s')[0]).toBe(queryKeys.sequences.all()[0])
    expect(queryKeys.templates.preview({ channel: 'Sms', body: 'x' })[0]).toBe(
      queryKeys.templates.all()[0],
    )
    expect(queryKeys.followUps.summary()[0]).toBe(queryKeys.followUps.all()[0])
  })

  it('uses a distinct root for each resource', () => {
    const roots = [
      queryKeys.prospects.all()[0],
      queryKeys.followUps.all()[0],
      queryKeys.templates.all()[0],
      queryKeys.sequences.all()[0],
      queryKeys.enrollments.all()[0],
      queryKeys.messages.all()[0],
      queryKeys.suppressions.all()[0],
      queryKeys.me()[0],
    ]
    expect(new Set(roots).size).toBe(roots.length)
  })
})

describe('retry policy', () => {
  it('never retries a 4xx: it is a statement about the request', () => {
    for (const status of [400, 401, 403, 404, 409, 422, 423, 429]) {
      expect(shouldRetry(0, new ApiError(status, 'x'))).toBe(false)
    }
  })
  it('retries a 5xx or a network failure twice', () => {
    expect(shouldRetry(0, new ApiError(500, 'x'))).toBe(true)
    expect(shouldRetry(1, new TypeError('network'))).toBe(true)
    expect(shouldRetry(2, new ApiError(503, 'x'))).toBe(false)
  })
})
