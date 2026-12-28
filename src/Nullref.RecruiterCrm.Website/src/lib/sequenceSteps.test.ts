import { describe, expect, it } from 'vitest'
import {
  MAX_STEPS,
  moveStep,
  newStep,
  stepProblem,
  stepsProblem,
  toWriteSteps,
} from './sequenceSteps'

const ok = { ...newStep('tpl-1') }

describe('sequence step rules', () => {
  it('starts a new step with a daytime window and a day of delay', () => {
    expect(newStep()).toMatchObject({
      delayHours: 24,
      sendWindowStartHour: 9,
      sendWindowEndHour: 17,
    })
  })
  it('accepts a complete step', () => {
    expect(stepProblem(ok)).toBeNull()
  })
  it('needs a template', () => {
    expect(stepProblem(newStep())).toMatch(/template/i)
  })
  it('bounds the delay', () => {
    expect(stepProblem({ ...ok, delayHours: -1 })).toMatch(/delay/i)
    expect(stepProblem({ ...ok, delayHours: 24 * 90 + 1 })).toMatch(/delay/i)
    expect(stepProblem({ ...ok, delayHours: 24 * 90 })).toBeNull()
  })
  it('needs the window to end after it starts, within 0-23 and 1-24', () => {
    expect(stepProblem({ ...ok, sendWindowStartHour: 17, sendWindowEndHour: 9 })).toMatch(/after/i)
    expect(stepProblem({ ...ok, sendWindowStartHour: 9, sendWindowEndHour: 9 })).toMatch(/after/i)
    expect(stepProblem({ ...ok, sendWindowStartHour: 24, sendWindowEndHour: 24 })).toMatch(/start/i)
    expect(stepProblem({ ...ok, sendWindowStartHour: 0, sendWindowEndHour: 24 })).toBeNull()
  })
  it('limits the number of steps and names the failing one', () => {
    expect(stepsProblem([])).toMatch(/at least one/i)
    expect(stepsProblem(Array.from({ length: MAX_STEPS + 1 }, () => ok))).toMatch(/at most/i)
    expect(stepsProblem([ok, newStep()])).toMatch(/^Step 2:/)
    expect(stepsProblem([ok])).toBeNull()
  })
  it('moves a step and ignores a move off either end', () => {
    expect(moveStep([1, 2, 3], 0, 1)).toEqual([2, 1, 3])
    expect(moveStep([1, 2, 3], 2, -1)).toEqual([1, 3, 2])
    expect(moveStep([1, 2, 3], 0, -1)).toEqual([1, 2, 3])
    expect(moveStep([1, 2, 3], 2, 1)).toEqual([1, 2, 3])
  })
  it('turns saved steps into writable ones, in step order', () => {
    const saved = [
      {
        sequenceStepId: 'b',
        stepNumber: 2,
        channel: 'Email',
        messageTemplateId: 't2',
        messageTemplateName: 'Two',
        delayHours: 48,
        sendWindowStartHour: 8,
        sendWindowEndHour: 12,
      },
      {
        sequenceStepId: 'a',
        stepNumber: 1,
        channel: 'Sms',
        messageTemplateId: 't1',
        messageTemplateName: 'One',
        delayHours: 0,
        sendWindowStartHour: 9,
        sendWindowEndHour: 17,
      },
    ] as const
    const written = toWriteSteps([...saved])
    expect(written.map((s) => s.messageTemplateId)).toEqual(['t1', 't2'])
    expect(written[0]).not.toHaveProperty('sequenceStepId')
    expect(toWriteSteps(null)).toEqual([])
  })
})
