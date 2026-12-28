import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, UNAUTHORIZED_EVENT, api, errorMessage, setAuthToken, toQuery } from './api'

function respond(status: number, body?: unknown) {
  return vi
    .spyOn(globalThis, 'fetch')
    .mockResolvedValue(new Response(body === undefined ? null : JSON.stringify(body), { status }))
}

afterEach(() => setAuthToken(null))

describe('toQuery', () => {
  it('repeats the key for arrays and leaves out empty values', () => {
    expect(
      toQuery({
        stageFilter: ['New', 'Engaged'],
        search: '',
        pageNumber: 2,
        ownerFilter: undefined,
        x: null,
      }),
    ).toBe('?stageFilter=New&stageFilter=Engaged&pageNumber=2')
  })
  it('keeps false and zero, which are real values', () => {
    expect(toQuery({ isActive: false, pageNumber: 0 })).toBe('?isActive=false&pageNumber=0')
  })
  it('is empty with no parameters', () => {
    expect(toQuery(undefined)).toBe('')
    expect(toQuery({})).toBe('')
  })
})

describe('request handling', () => {
  it('sends the bearer token once one is set', async () => {
    const fetchMock = respond(200, { smsEnabled: false })
    setAuthToken('abc')
    await api.messagingStatus()
    const init = fetchMock.mock.calls[0][1] as RequestInit
    expect((init.headers as Record<string, string>).Authorization).toBe('Bearer abc')
  })

  it('sends no Authorization header when signed out', async () => {
    const fetchMock = respond(200, {})
    await api.login({ email: 'a@example.com', password: 'x' })
    const init = fetchMock.mock.calls[0][1] as RequestInit
    expect((init.headers as Record<string, string>).Authorization).toBeUndefined()
  })

  it('raises UNAUTHORIZED_EVENT once, for an authenticated 401', async () => {
    const heard = vi.fn()
    window.addEventListener(UNAUTHORIZED_EVENT, heard)
    respond(401)
    setAuthToken('abc')
    await expect(api.followUpSummary()).rejects.toMatchObject({ status: 401 })
    expect(heard).toHaveBeenCalledTimes(1)
    window.removeEventListener(UNAUTHORIZED_EVENT, heard)
  })

  it('does not sign anyone out for a failed login (no token was sent)', async () => {
    const heard = vi.fn()
    window.addEventListener(UNAUTHORIZED_EVENT, heard)
    respond(401, { title: 'Unauthorized' })
    await expect(api.login({ email: 'a@example.com', password: 'bad' })).rejects.toBeInstanceOf(
      ApiError,
    )
    expect(heard).not.toHaveBeenCalled()
    window.removeEventListener(UNAUTHORIZED_EVENT, heard)
  })

  it('treats a 423 (invalid token) as a sign-out', async () => {
    const heard = vi.fn()
    window.addEventListener(UNAUTHORIZED_EVENT, heard)
    respond(423)
    setAuthToken('stale')
    await expect(api.followUpSummary()).rejects.toMatchObject({ status: 423 })
    expect(heard).toHaveBeenCalledTimes(1)
    window.removeEventListener(UNAUTHORIZED_EVENT, heard)
  })

  it('does not sign out for a 403 on an ordinary action, but does when auth/me itself is refused', async () => {
    const heard = vi.fn()
    window.addEventListener(UNAUTHORIZED_EVENT, heard)
    setAuthToken('abc')
    respond(403)
    await expect(api.suppressions()).rejects.toMatchObject({ status: 403 })
    expect(heard).not.toHaveBeenCalled()
    respond(403)
    await expect(api.me()).rejects.toMatchObject({ status: 403 })
    expect(heard).toHaveBeenCalledTimes(1)
    window.removeEventListener(UNAUTHORIZED_EVENT, heard)
  })

  it("carries a 422 body's field errors, with the first as the message", async () => {
    respond(422, {
      title: 'Validation',
      status: 422,
      errors: {
        Body: [{ message: 'The body uses unknown merge fields: {{shoe_size}}.', errorNumber: 1 }],
      },
    })
    const error = await api
      .previewTemplate({ channel: 'Sms', body: '{{shoe_size}}' })
      .catch((e) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(422)
    expect(error.message).toContain('unknown merge fields')
    expect(error.fieldErrors.Body).toHaveLength(1)
  })

  it('uses errorMessage from other error bodies', async () => {
    respond(409, { errorMessage: 'Already exists.', status: 409 })
    await expect(
      api.createSuppression({ type: 'Email', value: 'a@b.c', reason: 'Manual' }),
    ).rejects.toThrow('Already exists.')
  })

  it('returns undefined for a 204', async () => {
    respond(204)
    await expect(api.deleteSuppression('id')).resolves.toBeUndefined()
  })

  it("puts a GET's filters in the query string", async () => {
    const fetchMock = respond(200, { items: [] })
    await api.prospects({ stageFilter: ['New'], pageNumber: 1 })
    expect(fetchMock.mock.calls[0][0]).toBe('/api/v1/prospect?stageFilter=New&pageNumber=1')
  })
})

describe('errorMessage', () => {
  it('words a 403 as a role problem and hides server detail on a 5xx', () => {
    expect(errorMessage(new ApiError(403, 'x'))).toMatch(/role/i)
    expect(errorMessage(new ApiError(500, 'stack trace here'))).not.toContain('stack')
    expect(errorMessage(new ApiError(404, 'Not here'))).toBe('Not here')
    expect(errorMessage('weird')).toBe('Something went wrong.')
  })
})
