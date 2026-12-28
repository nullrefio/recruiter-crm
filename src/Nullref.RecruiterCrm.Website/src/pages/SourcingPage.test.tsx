import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../lib/api'
import type { SourcedProviderModel } from '../lib/api-types'
import { renderApp } from '../test/render'
import SourcingPage from './SourcingPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return {
    ...actual,
    api: {
      sourcingSearch: vi.fn(),
      addSourced: vi.fn(),
      savedSearches: vi.fn(),
      createSavedSearch: vi.fn(),
      deleteSavedSearch: vi.fn(),
      runSavedSearch: vi.fn(),
    },
  }
})
import { api } from '../lib/api'

const provider = (over: Partial<SourcedProviderModel>): SourcedProviderModel => ({
  npi: '1000000001',
  firstName: 'Casey',
  lastName: 'Ng',
  credential: 'MD',
  primaryTaxonomy: 'Family Medicine',
  practiceCity: 'Atlanta',
  practiceState: 'GA',
  practicePhone: '+14045550142',
  isAlreadyProspect: false,
  ...over,
})
const page = <T,>(items: T[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 25,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})

beforeEach(() => {
  vi.mocked(api.savedSearches).mockResolvedValue({ items: [] })
  vi.mocked(api.sourcingSearch).mockResolvedValue(
    page([
      provider({}),
      provider({
        npi: '1000000002',
        firstName: 'Dana',
        lastName: 'Kim',
        isAlreadyProspect: true,
        existingProspectId: 'p9',
      }),
    ]),
  )
})

async function search() {
  await userEvent.type(screen.getByLabelText('Specialty'), 'family medicine')
  await userEvent.type(screen.getByLabelText('States'), 'ga')
  await userEvent.click(screen.getByRole('button', { name: 'Search' }))
}

describe('SourcingPage', () => {
  it('will not search without a criterion', () => {
    renderApp(<SourcingPage />)
    expect(screen.getByRole('button', { name: 'Search' })).toBeDisabled()
    expect(screen.getByText('Search the registry')).toBeInTheDocument()
  })

  it('sends the filters to the registry search, with states upper-cased', async () => {
    renderApp(<SourcingPage />)
    await search()
    await screen.findByText('Casey Ng')
    expect(api.sourcingSearch).toHaveBeenCalledWith(
      expect.objectContaining({
        specialty: 'family medicine',
        stateFilter: ['GA'],
        pageNumber: 1,
        pageSize: 25,
      }),
    )
  })

  it('does not let someone who is already a prospect be added again, and links to them', async () => {
    renderApp(<SourcingPage />)
    await search()
    expect(await screen.findByText('Already a prospect')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Dana Kim' })).toHaveAttribute('href', '/prospects/p9')
    expect(screen.queryByRole('checkbox', { name: 'Select Dana Kim' })).not.toBeInTheDocument()
  })

  it('adds the selected providers and reports each result', async () => {
    vi.mocked(api.addSourced).mockResolvedValue({
      items: [{ npi: '1000000001', added: true, prospectId: 'p10', message: 'Added.' }],
    })
    renderApp(<SourcingPage />)
    await search()
    const add = await screen.findByRole('button', { name: 'Add 0 selected as prospects' })
    expect(add).toBeDisabled()
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select Casey Ng' }))
    await userEvent.click(screen.getByRole('button', { name: 'Add 1 selected as prospects' }))
    expect(api.addSourced).toHaveBeenCalledWith({
      npiList: ['1000000001'],
      importPracticePhone: false,
    })
    const results = await screen.findByLabelText('Add results')
    expect(within(results).getByText(/Added/)).toBeInTheDocument()
  })

  it('shows the real reason when the registry cannot be searched, with no stub results', async () => {
    vi.mocked(api.sourcingSearch).mockRejectedValue(new ApiError(422, 'NpiData is not configured.'))
    renderApp(<SourcingPage />)
    await search()
    expect(await screen.findByRole('alert')).toHaveTextContent('NpiData is not configured.')
    expect(screen.queryByText('Casey Ng')).not.toBeInTheDocument()
  })

  it('saves a search under a name', async () => {
    vi.mocked(api.createSavedSearch).mockResolvedValue({
      savedSearchId: 's1',
      name: 'GA family medicine',
      query: { pageNumber: 1, pageSize: 25, primaryTaxonomyOnly: false },
    })
    renderApp(<SourcingPage />)
    await userEvent.type(screen.getByLabelText('Specialty'), 'family medicine')
    await userEvent.type(screen.getByLabelText('Save this search as'), 'GA family medicine')
    await userEvent.click(screen.getByRole('button', { name: 'Save search' }))
    expect(api.createSavedSearch).toHaveBeenCalledWith(
      expect.objectContaining({
        name: 'GA family medicine',
        query: expect.objectContaining({ specialty: 'family medicine' }),
      }),
    )
  })

  it('runs a saved search and confirms before deleting one', async () => {
    vi.mocked(api.savedSearches).mockResolvedValue({
      items: [
        {
          savedSearchId: 's1',
          name: 'Texas cardiology',
          query: {
            pageNumber: 1,
            pageSize: 25,
            primaryTaxonomyOnly: false,
            specialty: 'cardiology',
          },
          lastRunTimestamp: '2026-10-20T09:00:00',
          lastResultCount: 12,
        },
      ],
    })
    vi.mocked(api.runSavedSearch).mockResolvedValue(
      page([provider({ firstName: 'Riley', lastName: 'Cho', npi: '1000000003' })]),
    )
    vi.mocked(api.deleteSavedSearch).mockResolvedValue(undefined)
    renderApp(<SourcingPage />)
    expect(
      await screen.findByText(/Last run Oct 20, 2026, 9:00 AM, 12 results/),
    ).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Run Texas cardiology' }))
    expect(await screen.findByText('Riley Cho')).toBeInTheDocument()
    expect(api.runSavedSearch).toHaveBeenCalledWith('s1', 1)

    await userEvent.click(screen.getByRole('button', { name: 'Delete Texas cardiology' }))
    const dialog = screen.getByRole('dialog', { name: 'Delete saved search' })
    expect(dialog).toHaveTextContent('Prospects already added from it are not affected')
    expect(api.deleteSavedSearch).not.toHaveBeenCalled()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Delete saved search' }))
    expect(api.deleteSavedSearch).toHaveBeenCalledWith('s1')
  })
})
