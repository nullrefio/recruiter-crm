import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../lib/api'
import { adminPermissions, makeUser, renderApp, viewerPermissions } from '../test/render'
import TemplatesPage from './TemplatesPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return {
    ...actual,
    api: {
      templates: vi.fn(),
      template: vi.fn(),
      mergeFields: vi.fn(),
      previewTemplate: vi.fn(),
      prospects: vi.fn(),
      createTemplate: vi.fn(),
      updateTemplate: vi.fn(),
    },
  }
})
import { api } from '../lib/api'

const page = <T,>(items: T[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 100,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})
const admin = makeUser([...adminPermissions, 'ViewTemplates'], { role: 'Admin' })

beforeEach(() => {
  vi.mocked(api.templates).mockResolvedValue(page([]))
  vi.mocked(api.prospects).mockResolvedValue(page([]))
  vi.mocked(api.mergeFields).mockResolvedValue({
    items: [
      {
        name: 'first_name',
        description: 'First name.',
        example: 'Alex',
        fallback: 'there',
        emailOnly: false,
      },
      {
        name: 'unsubscribe_url',
        description: 'Unsubscribe link.',
        example: 'https://x/u',
        fallback: '',
        emailOnly: true,
      },
    ],
  })
  vi.mocked(api.previewTemplate).mockImplementation(async (m) => ({
    body: m.body.replace('{{first_name}}', 'Alex'),
    usedProspect: false,
  }))
})

async function openNewEditor() {
  await userEvent.click(await screen.findByRole('button', { name: 'New template' }))
  return screen.findByLabelText('Message')
}

describe('TemplatesPage', () => {
  it('shows an empty state with a call to create the first template', async () => {
    renderApp(<TemplatesPage />, { user: admin })
    expect(await screen.findByText('No templates')).toBeInTheDocument()
    expect(screen.getByText('Create the first one.')).toBeInTheDocument()
  })

  it('lists the merge fields and disables an email-only field for a text template', async () => {
    renderApp(<TemplatesPage />, { user: admin })
    await openNewEditor()
    expect(await screen.findByText('{{first_name}}')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Insert {{unsubscribe_url}}' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Insert {{first_name}}' })).toBeEnabled()
  })

  it('inserts a merge field into the message', async () => {
    renderApp(<TemplatesPage />, { user: admin })
    const body = await openNewEditor()
    await userEvent.click(await screen.findByRole('button', { name: 'Insert {{first_name}}' }))
    expect(body).toHaveValue('{{first_name}}')
  })

  it('previews the message through the server, live', async () => {
    renderApp(<TemplatesPage />, { user: admin })
    const body = await openNewEditor()
    await userEvent.type(body, 'Hi {{{{first_name}}')
    await waitFor(() => expect(screen.getByTestId('preview-body')).toHaveTextContent('Hi Alex'), {
      timeout: 3000,
    })
    expect(api.previewTemplate).toHaveBeenCalledWith(
      expect.objectContaining({ channel: 'Sms', body: 'Hi {{first_name}}' }),
    )
  })

  it("shows the server's unknown-field error instead of a preview", async () => {
    vi.mocked(api.previewTemplate).mockRejectedValue(
      new ApiError(422, 'The body uses unknown merge fields: {{shoe_size}}.', {
        Body: ['The body uses unknown merge fields: {{shoe_size}}.'],
      }),
    )
    renderApp(<TemplatesPage />, { user: admin })
    const body = await openNewEditor()
    await userEvent.type(body, 'Hi {{{{shoe_size}}')
    expect(
      await screen.findByText(/unknown merge fields: \{\{shoe_size\}\}/, {}, { timeout: 3000 }),
    ).toBeInTheDocument()
    // The local hint also flags it before the server is asked.
    expect(screen.getByText(/Not a merge field/)).toBeInTheDocument()
  })

  it('lets a viewer read templates but not create them', async () => {
    renderApp(<TemplatesPage />, { user: makeUser([...viewerPermissions, 'ViewTemplates']) })
    await screen.findByText('No templates')
    expect(screen.queryByRole('button', { name: 'New template' })).not.toBeInTheDocument()
    expect(screen.getByText('None have been created yet.')).toBeInTheDocument()
  })
})
