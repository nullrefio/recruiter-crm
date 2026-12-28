import { describe, expect, it } from 'vitest'
import {
  estimateSmsSegments,
  findFieldNames,
  findUnknownFields,
  formatToken,
  hasStrayBraces,
  insertToken,
} from './mergeFields'

describe('merge-field helpers (a typing aid; the server is the authority)', () => {
  it('formats a token with two braces', () => {
    expect(formatToken('first_name')).toBe('{{first_name}}')
  })

  it('finds distinct field names, lower-cased, ignoring spaces inside the braces', () => {
    expect(findFieldNames('Hi {{ First_Name }}, {{city}} and {{first_name}} again')).toEqual([
      'first_name',
      'city',
    ])
  })

  it('returns nothing for empty text', () => {
    expect(findFieldNames('')).toEqual([])
    expect(findFieldNames(null)).toEqual([])
    expect(findFieldNames(undefined)).toEqual([])
  })

  it('reports names that are not in the known list, case-insensitively', () => {
    const known = ['first_name', 'city']
    expect(findUnknownFields('{{FIRST_NAME}} {{shoe_size}}', known)).toEqual(['shoe_size'])
  })

  it('detects stray braces that are not part of a well-formed token', () => {
    expect(hasStrayBraces('Hello {{first_name}}')).toBe(false)
    expect(hasStrayBraces('Hello {{first_name')).toBe(true)
    expect(hasStrayBraces('Hello }} there')).toBe(true)
    expect(hasStrayBraces('{{ }}')).toBe(true)
  })

  it('inserts a token at the caret and returns the new caret', () => {
    expect(insertToken('Hi , welcome', 'first_name', 3)).toEqual({
      text: 'Hi {{first_name}}, welcome',
      caret: 3 + '{{first_name}}'.length,
    })
  })

  it('replaces the selection when inserting', () => {
    expect(insertToken('Hi NAME!', 'first_name', 3, 7).text).toBe('Hi {{first_name}}!')
  })

  it('clamps an out-of-range caret', () => {
    expect(insertToken('abc', 'city', 99).text).toBe('abc{{city}}')
  })

  describe('estimateSmsSegments', () => {
    it('counts zero segments for empty text', () => {
      expect(estimateSmsSegments('')).toEqual({ characters: 0, segments: 0 })
    })
    it('uses 160 characters for one GSM segment and 153 when joined', () => {
      expect(estimateSmsSegments('a'.repeat(160)).segments).toBe(1)
      expect(estimateSmsSegments('a'.repeat(161)).segments).toBe(2)
      expect(estimateSmsSegments('a'.repeat(306)).segments).toBe(2)
      expect(estimateSmsSegments('a'.repeat(307)).segments).toBe(3)
    })
    it('falls back to the 70 / 67 UCS-2 limits for non-GSM characters', () => {
      expect(estimateSmsSegments('é'.repeat(70)).segments).toBe(1)
      expect(estimateSmsSegments('é'.repeat(71)).segments).toBe(2)
    })
  })
})
