import type {
  EnrollmentStatus,
  HandoffSyncStatus,
  MessageStatus,
  ProspectStage,
} from '../lib/api-types'
import { enrollmentView, handoffView, messageView, stageView } from '../lib/status'
import type { StatusView } from '../lib/status'

type Props =
  | { kind: 'stage'; status: ProspectStage }
  | { kind: 'enrollment'; status: EnrollmentStatus }
  | { kind: 'message'; status: MessageStatus }
  | { kind: 'handoff'; status: HandoffSyncStatus }

function view(props: Props): StatusView {
  switch (props.kind) {
    case 'stage':
      return stageView(props.status)
    case 'enrollment':
      return enrollmentView(props.status)
    case 'message':
      return messageView(props.status)
    case 'handoff':
      return handoffView(props.status)
  }
}

/**
 * The only place a status is turned into text and colour. The words carry the meaning; the tone
 * class is reinforcement, so colour is never the only signal.
 */
export function StatusBadge(props: Props) {
  const { text, tone } = view(props)
  return <span className={`badge tone-${tone}`}>{text}</span>
}
