import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { Field } from '../components/Field'
import { PageHeader } from '../components/PageHeader'
import { Pager } from '../components/Pager'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import type {
  ContactPointType,
  MessagingStatusModel,
  SuppressionModel,
  SuppressionReason,
} from '../lib/api-types'
import { formatDateTime } from '../lib/format'
import {
  contactTypeLabels,
  permissionLabels,
  roleLabels,
  suppressionLabels,
  suppressionReasons,
} from '../lib/labels'
import {
  useCreateSuppression,
  useDeleteSuppression,
  useMessagingStatus,
  useRoles,
  useSuppressions,
  useUsers,
} from '../lib/queries'
import { useDebounced } from '../lib/useDebounced'

type Tab = 'messaging' | 'suppression' | 'people'

function Switch({
  label,
  on,
  provider,
  configured,
}: {
  label: string
  on: boolean
  provider: string
  configured: boolean
}) {
  return (
    <div className="card">
      <h3>{label}</h3>
      <p>
        <span className={`badge ${on ? 'tone-warning' : 'tone-success'}`}>
          {on ? 'Real sending ON' : 'Off: log-only'}
        </span>
      </p>
      <dl className="kv">
        <dt>Provider in use</dt>
        <dd>{provider}</dd>
        <dt>Provider credentials</dt>
        <dd>{configured ? 'Present' : 'Not configured'}</dd>
      </dl>
    </div>
  )
}

function MessagingTab() {
  const status = useMessagingStatus()
  const s: MessagingStatusModel | undefined = status.data
  return (
    <section className="stack" aria-labelledby="msg-h">
      <h2 id="msg-h">Messaging kill switches</h2>
      <p>
        These are <strong>read-only</strong>. Whether texts and emails are really sent is server
        configuration, set by whoever runs the deployment; it cannot be changed from this website.
        Both are off by default, and while they are off every message is written to the log-only
        outbox.
      </p>
      {status.isLoading && <LoadingState />}
      {status.isError && <ErrorState error={status.error} onRetry={() => void status.refetch()} />}
      {s && (
        <>
          <div className="grid grid-2">
            <Switch
              label="Text messages"
              on={s.smsEnabled}
              provider={s.smsProvider}
              configured={s.smsProviderConfigured}
            />
            <Switch
              label="Email"
              on={s.emailEnabled}
              provider={s.emailProvider}
              configured={s.emailProviderConfigured}
            />
          </div>
          <dl className="kv panel">
            <dt>Unsubscribe link</dt>
            <dd>
              {s.unsubscribeConfigured ? 'Configured' : 'Not configured: email cannot be sent'}
            </dd>
            <dt>Postal address</dt>
            <dd>
              {s.postalAddressConfigured ? 'Configured' : 'Not configured: email cannot be sent'}
            </dd>
          </dl>
          <p className="notice">{s.notice}</p>
        </>
      )}
    </section>
  )
}

function SuppressionTab() {
  const [page, setPage] = useState(1)
  const [text, setText] = useState('')
  const search = useDebounced(text.trim(), 400)
  const [type, setType] = useState<ContactPointType | ''>('')
  const list = useSuppressions({
    pageNumber: page,
    pageSize: 25,
    search: search || undefined,
    typeFilter: type ? [type] : undefined,
  })
  const create = useCreateSuppression()
  const remove = useDeleteSuppression()
  const [newType, setNewType] = useState<ContactPointType>('Email')
  const [value, setValue] = useState('')
  const [reason, setReason] = useState<SuppressionReason>('Manual')
  const [detail, setDetail] = useState('')
  const [removing, setRemoving] = useState<SuppressionModel | null>(null)

  function add(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      { type: newType, value: value.trim(), reason, detail: detail.trim() || undefined },
      {
        onSuccess: () => {
          setValue('')
          setDetail('')
        },
      },
    )
  }

  return (
    <section className="stack" aria-labelledby="sup-h">
      <h2 id="sup-h">Suppression list</h2>
      <p>
        Addresses and numbers on this list are never messaged, whatever consent says. A STOP reply,
        an unsubscribe and a hard bounce add to it automatically.
      </p>

      <form className="panel row" onSubmit={add} aria-label="Add to the suppression list">
        <Field label="Type">
          {(p) => (
            <select
              {...p}
              value={newType}
              onChange={(e) => setNewType(e.target.value as ContactPointType)}
            >
              <option value="Email">Email</option>
              <option value="Phone">Phone</option>
            </select>
          )}
        </Field>
        <Field label={newType === 'Email' ? 'Email address' : 'Phone number'}>
          {(p) => (
            <input {...p} required value={value} onChange={(e) => setValue(e.target.value)} />
          )}
        </Field>
        <Field label="Reason">
          {(p) => (
            <select
              {...p}
              value={reason}
              onChange={(e) => setReason(e.target.value as SuppressionReason)}
            >
              {suppressionReasons.map((r) => (
                <option key={r} value={r}>
                  {suppressionLabels[r]}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Note (optional)">
          {(p) => <input {...p} value={detail} onChange={(e) => setDetail(e.target.value)} />}
        </Field>
        <button
          type="submit"
          className="btn btn-primary"
          disabled={create.isPending || !value.trim()}
        >
          Add to list
        </button>
      </form>
      <InlineError error={create.error} />

      <div className="row" role="search" aria-label="Filter the suppression list">
        <Field label="Search">
          {(p) => (
            <input
              {...p}
              type="search"
              value={text}
              onChange={(e) => {
                setText(e.target.value)
                setPage(1)
              }}
            />
          )}
        </Field>
        <Field label="Type">
          {(p) => (
            <select
              {...p}
              value={type}
              onChange={(e) => {
                setType(e.target.value as ContactPointType | '')
                setPage(1)
              }}
            >
              <option value="">All</option>
              <option value="Email">Email</option>
              <option value="Phone">Phone</option>
            </select>
          )}
        </Field>
      </div>

      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && list.data.items.length === 0 && (
        <EmptyState title="Nothing on the list">
          {search || type ? 'No entry matches.' : 'No address or number is suppressed yet.'}
        </EmptyState>
      )}
      {list.data && list.data.items.length > 0 && (
        <>
          <div className="table-wrap">
            <table>
              <caption className="sr-only">Suppressed addresses and numbers</caption>
              <thead>
                <tr>
                  <th scope="col">Value</th>
                  <th scope="col">Type</th>
                  <th scope="col">Reason</th>
                  <th scope="col">Added</th>
                  <th scope="col">
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {list.data.items.map((s) => (
                  <tr key={s.suppressionId}>
                    <td className="mono">
                      {s.normalizedValue}
                      {s.detail && (
                        <div>
                          <small>{s.detail}</small>
                        </div>
                      )}
                    </td>
                    <td>{contactTypeLabels[s.type]}</td>
                    <td>{suppressionLabels[s.reason]}</td>
                    <td>{formatDateTime(s.createdTimestamp)}</td>
                    <td className="actions">
                      <button
                        type="button"
                        className="btn btn-small"
                        aria-label={`Remove ${s.normalizedValue}`}
                        onClick={() => setRemoving(s)}
                      >
                        Remove
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pager
            pageNumber={list.data.pageNumber}
            totalPages={list.data.totalPages}
            totalItems={list.data.totalItems}
            onPage={setPage}
          />
        </>
      )}

      {removing && (
        <ConfirmDialog
          title="Remove from the suppression list"
          danger
          confirmLabel="Remove from list"
          busy={remove.isPending}
          error={remove.error}
          consequence={
            <p>
              <strong className="mono">{removing.normalizedValue}</strong> (
              {suppressionLabels[removing.reason].toLowerCase()}) can be messaged again wherever
              consent is recorded for it. If this person opted out or the address bounced,
              contacting them again may breach their request. Remove it only if you are sure.
            </p>
          }
          onCancel={() => setRemoving(null)}
          onConfirm={() =>
            remove.mutate(removing.suppressionId, { onSuccess: () => setRemoving(null) })
          }
        />
      )}
    </section>
  )
}

function PeopleTab() {
  const { can } = useAuth()
  const roles = useRoles(can('ManageUsers'))
  const users = useUsers({ pageSize: 100 })
  return (
    <section className="stack" aria-labelledby="roles-h">
      <h2 id="roles-h">Roles and people</h2>
      <p>Read-only. Users and teams are managed outside this website for now.</p>
      {can('ManageUsers') && (
        <>
          {roles.isLoading && <LoadingState />}
          {roles.isError && <ErrorState error={roles.error} onRetry={() => void roles.refetch()} />}
          {roles.data && (
            <div className="grid grid-2">
              {roles.data.items.map((r) => (
                <div className="card" key={r.role}>
                  <h3>{roleLabels[r.role]}</h3>
                  <ul>
                    {(r.permissions ?? []).map((p) => (
                      <li key={p}>{permissionLabels[p]}</li>
                    ))}
                  </ul>
                </div>
              ))}
            </div>
          )}
        </>
      )}
      <h3>People you can see</h3>
      {users.isLoading && <LoadingState />}
      {users.isError && <ErrorState error={users.error} onRetry={() => void users.refetch()} />}
      {users.data && (
        <div className="table-wrap">
          <table>
            <caption className="sr-only">People</caption>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Email</th>
                <th scope="col">Role</th>
                <th scope="col">Team</th>
                <th scope="col">Active</th>
              </tr>
            </thead>
            <tbody>
              {users.data.items.map((u) => (
                <tr key={u.userId}>
                  <td>
                    {u.firstName} {u.lastName}
                  </td>
                  <td>{u.email}</td>
                  <td>{roleLabels[u.role]}</td>
                  <td>{u.teamName ?? ''}</td>
                  <td>{u.isActive ? 'Yes' : 'No'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

export default function AdminPage() {
  const { can } = useAuth()
  const tabs: { id: Tab; label: string; allowed: boolean }[] = [
    { id: 'messaging', label: 'Messaging', allowed: true },
    { id: 'suppression', label: 'Suppression list', allowed: can('ManageSuppression') },
    {
      id: 'people',
      label: 'Roles and people',
      allowed: can('ManageUsers') || can('ManageSettings'),
    },
  ]
  const visible = tabs.filter((t) => t.allowed)
  const [tab, setTab] = useState<Tab>('messaging')

  return (
    <>
      <PageHeader title="Admin" subtitle="Messaging status, the suppression list, and roles." />
      <div className="tabs" role="tablist" aria-label="Admin sections">
        {visible.map((t) => (
          <button
            key={t.id}
            type="button"
            role="tab"
            id={`tab-${t.id}`}
            aria-selected={tab === t.id}
            aria-controls={`panel-${t.id}`}
            onClick={() => setTab(t.id)}
          >
            {t.label}
          </button>
        ))}
      </div>
      <div role="tabpanel" id={`panel-${tab}`} aria-labelledby={`tab-${tab}`}>
        {tab === 'messaging' && <MessagingTab />}
        {tab === 'suppression' && can('ManageSuppression') && <SuppressionTab />}
        {tab === 'people' && <PeopleTab />}
      </div>
    </>
  )
}
