import type { SequenceStepModel, WriteSequenceStepModel } from './api-types'

export const MAX_STEPS = 10
export const MAX_DELAY_HOURS = 24 * 90

export function newStep(templateId = ''): WriteSequenceStepModel {
  return {
    channel: 'Sms',
    messageTemplateId: templateId,
    delayHours: 24,
    sendWindowStartHour: 9,
    sendWindowEndHour: 17,
  }
}

export function toWriteSteps(
  steps: SequenceStepModel[] | null | undefined,
): WriteSequenceStepModel[] {
  return [...(steps ?? [])]
    .sort((a, b) => a.stepNumber - b.stepNumber)
    .map((s) => ({
      channel: s.channel,
      messageTemplateId: s.messageTemplateId,
      delayHours: s.delayHours,
      sendWindowStartHour: s.sendWindowStartHour,
      sendWindowEndHour: s.sendWindowEndHour,
    }))
}

/** Why a step cannot be saved yet, or null. Mirrors the server's rules so the button can be disabled. */
export function stepProblem(step: WriteSequenceStepModel): string | null {
  if (!step.messageTemplateId) return 'Choose a template.'
  if (
    !Number.isInteger(step.delayHours) ||
    step.delayHours < 0 ||
    step.delayHours > MAX_DELAY_HOURS
  )
    return `The delay must be between 0 and ${MAX_DELAY_HOURS} hours.`
  if (step.sendWindowStartHour < 0 || step.sendWindowStartHour > 23)
    return 'The window must start between 0 and 23.'
  if (step.sendWindowEndHour < 1 || step.sendWindowEndHour > 24)
    return 'The window must end between 1 and 24.'
  if (step.sendWindowStartHour >= step.sendWindowEndHour)
    return 'The window must end after it starts.'
  return null
}

export function stepsProblem(steps: WriteSequenceStepModel[]): string | null {
  if (steps.length === 0) return 'Add at least one step.'
  if (steps.length > MAX_STEPS) return `A sequence has at most ${MAX_STEPS} steps.`
  for (const [i, step] of steps.entries()) {
    const problem = stepProblem(step)
    if (problem) return `Step ${i + 1}: ${problem}`
  }
  return null
}

export function moveStep<T>(steps: T[], index: number, by: -1 | 1): T[] {
  const target = index + by
  if (target < 0 || target >= steps.length) return steps
  const copy = [...steps]
  ;[copy[index], copy[target]] = [copy[target], copy[index]]
  return copy
}
