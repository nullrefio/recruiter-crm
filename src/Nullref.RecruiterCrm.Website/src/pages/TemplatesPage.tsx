import { useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import { Field } from '../components/Field'
import { PageHeader } from '../components/PageHeader'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import type { Channel, MessageTemplateModel } from '../lib/api-types'
import { channelLabels, channels } from '../lib/labels'
import {
  estimateSmsSegments,
  findFieldNames,
  findUnknownFields,
  formatToken,
  hasStrayBraces,
  insertToken,
} from '../lib/mergeFields'
import {
  useCreateTemplate,
  useMergeFields,
  usePreviewTemplate,
  useProspects,
  useTemplate,
  useTemplates,
  useUpdateTemplate,
} from '../lib/queries'
import { useDebounced } from '../lib/useDebounced'

interface Draft {
  name: string
  channel: Channel
  subject: string
  body: string
  isActive: boolean
}
const blankDraft: Draft = { name: '', channel: 'Sms', subject: '', body: '', isActive: true }

function toDraft(t: MessageTemplateModel): Draft {
  return {
    name: t.name,
    channel: t.channel,
    subject: t.subject ?? '',
    body: t.body,
    isActive: t.isActive,
  }
}

function Editor({
  template,
  onSaved,
}: {
  template: MessageTemplateModel | null
  onSaved: (id: string) => void
}) {
  const { can } = useAuth()
  const canManage = can('ManageTemplates')
  const [draft, setDraft] = useState<Draft>(template ? toDraft(template) : blankDraft)
  const [prospectId, setProspectId] = useState('')
  const bodyRef = useRef<HTMLTextAreaElement>(null)
  const fields = useMergeFields()
  const create = useCreateTemplate()
  const update = useUpdateTemplate(template?.messageTemplateId ?? '')
  const prospects = useProspects({ pageSize: 20 })

  const set = <K extends keyof Draft>(key: K, value: Draft[K]) =>
    setDraft((d) => ({ ...d, [key]: value }))
  const known = fields.data?.items.map((f) => f.name) ?? []
  const used = findFieldNames(`${draft.subject} ${draft.body}`)
  const unknown = fields.data ? findUnknownFields(`${draft.subject} ${draft.body}`, known) : []
  const stray = hasStrayBraces(draft.body) || hasStrayBraces(draft.subject)
  const sms = estimateSmsSegments(draft.body)

  const debounced = useDebounced(draft, 600)
  const preview = usePreviewTemplate(
    debounced.body.trim()
      ? {
          channel: debounced.channel,
          subject: debounced.channel === 'Email' ? debounced.subject || undefined : undefined,
          body: debounced.body,
          prospectId: prospectId || undefined,
        }
      : null,
  )

  function insert(name: string) {
    const area = bodyRef.current
    const start = area?.selectionStart ?? draft.body.length
    const end = area?.selectionEnd ?? start
    const next = insertToken(draft.body, name, start, end)
    set('body', next.text)
    requestAnimationFrame(() => {
      area?.focus()
      area?.setSelectionRange(next.caret, next.caret)
    })
  }

  function save(event: FormEvent) {
    event.preventDefault()
    const model = {
      name: draft.name.trim(),
      channel: draft.channel,
      subject: draft.channel === 'Email' ? draft.subject.trim() || undefined : undefined,
      body: draft.body,
    }
    if (template) {
      update.mutate(
        { ...model, isActive: draft.isActive },
        { onSuccess: (t) => onSaved(t.messageTemplateId) },
      )
    } else {
      create.mutate(model, { onSuccess: (t) => onSaved(t.messageTemplateId) })
    }
  }

  const saving = create.isPending || update.isPending

  return (
    <div className="grid grid-2">
      <form className="panel stack" onSubmit={save} aria-label="Template editor">
        <h2>{template ? 'Edit template' : 'New template'}</h2>
        <fieldset disabled={!canManage} style={{ border: 'none', padding: 0 }}>
          <div className="stack">
            <div className="row">
              <Field label="Name">
                {(p) => (
                  <input
                    {...p}
                    required
                    value={draft.name}
                    onChange={(e) => set('name', e.target.value)}
                  />
                )}
              </Field>
              <Field
                label="Channel"
                hint={template ? 'A template keeps its channel after it is created.' : undefined}
              >
                {(p) => (
                  <select
                    {...p}
                    value={draft.channel}
                    disabled={!!template || !canManage}
                    onChange={(e) => set('channel', e.target.value as Channel)}
                  >
                    {channels.map((c) => (
                      <option key={c} value={c}>
                        {channelLabels[c]}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
            </div>
            {draft.channel === 'Email' && (
              <Field label="Subject">
                {(p) => (
                  <input
                    {...p}
                    value={draft.subject}
                    onChange={(e) => set('subject', e.target.value)}
                  />
                )}
              </Field>
            )}
            <Field label="Message">
              {(p) => (
                <textarea
                  {...p}
                  ref={bodyRef}
                  required
                  value={draft.body}
                  onChange={(e) => set('body', e.target.value)}
                />
              )}
            </Field>
            {template && (
              <label className="checks">
                <input
                  type="checkbox"
                  checked={draft.isActive}
                  onChange={(e) => set('isActive', e.target.checked)}
                />
                Active (can be chosen in a sequence)
              </label>
            )}
          </div>
        </fieldset>
        <div aria-live="polite">
          {draft.channel === 'Sms' && draft.body && (
            <small>
              {sms.characters} characters, about {sms.segments} text segment
              {sms.segments === 1 ? '' : 's'} before merge fields fill in.
            </small>
          )}
          {unknown.length > 0 && (
            <p className="inline-error">
              Not a merge field: {unknown.map((u) => formatToken(u)).join(', ')}. The server will
              refuse to save this.
            </p>
          )}
          {stray && (
            <p className="inline-error">
              There is a stray {'{{'} or {'}}'} that is not part of a merge field.
            </p>
          )}
          {used.length > 0 && unknown.length === 0 && (
            <small>Uses: {used.map((u) => formatToken(u)).join(', ')}</small>
          )}
        </div>
        <InlineError error={create.error ?? update.error} />
        {canManage ? (
          <button
            type="submit"
            className="btn btn-primary"
            disabled={saving || !draft.name.trim() || !draft.body.trim()}
          >
            {saving ? 'Saving...' : template ? 'Save changes' : 'Create template'}
          </button>
        ) : (
          <small>Your role can view templates but not change them.</small>
        )}
      </form>

      <div className="stack">
        <section className="panel" aria-labelledby="mf-h">
          <h2 id="mf-h">Merge fields</h2>
          {fields.isLoading && <LoadingState />}
          {fields.isError && (
            <ErrorState error={fields.error} onRetry={() => void fields.refetch()} />
          )}
          {fields.data && (
            <ul className="plain-list">
              {fields.data.items.map((f) => {
                const blocked = f.emailOnly && draft.channel === 'Sms'
                return (
                  <li key={f.name} className="row row-between">
                    <div>
                      <code>{formatToken(f.name)}</code>{' '}
                      {f.emailOnly && <span className="badge tone-muted">Email only</span>}
                      <div>
                        <small>
                          {f.description} Example: {f.example}. When missing:{' '}
                          {f.fallback ? `"${f.fallback}"` : 'empty'}.
                        </small>
                      </div>
                    </div>
                    {canManage && (
                      <button
                        type="button"
                        className="btn btn-small"
                        disabled={blocked}
                        title={blocked ? 'A text message cannot carry this field' : undefined}
                        aria-label={`Insert ${formatToken(f.name)}`}
                        onClick={() => insert(f.name)}
                      >
                        Insert
                      </button>
                    )}
                  </li>
                )
              })}
            </ul>
          )}
        </section>

        <section className="panel stack" aria-labelledby="preview-h">
          <h2 id="preview-h">Preview</h2>
          <Field label="Preview as" hint="Without a prospect the example values are used.">
            {(p) => (
              <select {...p} value={prospectId} onChange={(e) => setProspectId(e.target.value)}>
                <option value="">Example values</option>
                {prospects.data?.items.map((x) => (
                  <option key={x.prospectId} value={x.prospectId}>
                    {x.firstName} {x.lastName}
                  </option>
                ))}
              </select>
            )}
          </Field>
          {!debounced.body.trim() && (
            <EmptyState title="Nothing to preview yet">
              Type a message and its preview appears here.
            </EmptyState>
          )}
          {preview.isError && <InlineError error={preview.error} />}
          {preview.data && debounced.body.trim() && !preview.isError && (
            <div aria-live="polite">
              {preview.data.subject && (
                <p>
                  <strong>Subject:</strong> {preview.data.subject}
                </p>
              )}
              <div className="preview" data-testid="preview-body">
                {preview.data.body}
              </div>
              <small>
                {preview.data.usedProspect
                  ? 'Filled in with the chosen prospect.'
                  : 'Filled in with example values.'}
              </small>
            </div>
          )}
        </section>
      </div>
    </div>
  )
}

export default function TemplatesPage() {
  const { can } = useAuth()
  const [channel, setChannel] = useState<Channel | ''>('')
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [creating, setCreating] = useState(false)
  const list = useTemplates({ pageSize: 100, channelFilter: channel ? [channel] : undefined })
  const detail = useTemplate(selectedId)

  return (
    <>
      <PageHeader
        title="Message templates"
        subtitle="The text of the messages a sequence sends. Merge fields such as {{first_name}} are filled in per prospect, and an unknown field is refused when you save."
        actions={
          can('ManageTemplates') && (
            <button
              type="button"
              className="btn btn-primary"
              onClick={() => {
                setCreating(true)
                setSelectedId(null)
              }}
            >
              New template
            </button>
          )
        }
      />
      <div className="grid master-detail">
        <section className="stack" aria-label="Templates">
          <Field label="Channel">
            {(p) => (
              <select
                {...p}
                value={channel}
                onChange={(e) => setChannel(e.target.value as Channel | '')}
              >
                <option value="">All channels</option>
                {channels.map((c) => (
                  <option key={c} value={c}>
                    {channelLabels[c]}
                  </option>
                ))}
              </select>
            )}
          </Field>
          {list.isLoading && <LoadingState />}
          {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
          {list.data && list.data.items.length === 0 && (
            <EmptyState title="No templates">
              {can('ManageTemplates') ? 'Create the first one.' : 'None have been created yet.'}
            </EmptyState>
          )}
          {list.data && list.data.items.length > 0 && (
            <ul className="plain-list panel">
              {list.data.items.map((t) => (
                <li key={t.messageTemplateId}>
                  <button
                    type="button"
                    className="btn btn-quiet"
                    aria-current={selectedId === t.messageTemplateId}
                    onClick={() => {
                      setSelectedId(t.messageTemplateId)
                      setCreating(false)
                    }}
                  >
                    {t.name}
                  </button>{' '}
                  <small>
                    {channelLabels[t.channel]}
                    {!t.isActive && ', inactive'}
                  </small>
                </li>
              ))}
            </ul>
          )}
        </section>
        <div>
          {!creating && !selectedId && (
            <EmptyState title="Choose a template">
              Pick one on the left to read or edit it, or start a new one.
            </EmptyState>
          )}
          {creating && (
            <Editor
              key="new"
              template={null}
              onSaved={(id) => {
                setCreating(false)
                setSelectedId(id)
              }}
            />
          )}
          {selectedId && detail.isLoading && <LoadingState />}
          {selectedId && detail.isError && (
            <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
          )}
          {selectedId && detail.data && (
            <Editor
              key={`${detail.data.messageTemplateId}-${detail.dataUpdatedAt}`}
              template={detail.data}
              onSaved={setSelectedId}
            />
          )}
        </div>
      </div>
    </>
  )
}
