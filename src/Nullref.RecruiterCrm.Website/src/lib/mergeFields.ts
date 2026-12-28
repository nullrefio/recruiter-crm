/**
 * Client-side helpers for the template editor. The SERVER is the authority on which merge fields
 * exist and on what a template renders to (`POST message-template/preview`, and a save is refused
 * with the unknown field named). These helpers only help a person type: they find the `{{field}}`
 * tokens already in the text, insert one, and estimate how many text-message segments a body is.
 * The syntax mirrors `MergeFields` in the Infrastructure project: two braces, a name of letters,
 * digits and underscores, spaces inside the braces ignored, case-insensitive.
 */
const TOKEN = /\{\{\s*([A-Za-z0-9_]+)\s*\}\}/g

export function formatToken(name: string): string {
  return `{{${name}}}`
}

/** The distinct field names used, lower-cased, in order of first use. */
export function findFieldNames(text: string | null | undefined): string[] {
  if (!text) return []
  const seen = new Set<string>()
  for (const match of text.matchAll(TOKEN)) seen.add(match[1].toLowerCase())
  return [...seen]
}

/** Names used that are not in `known` (a hint while typing; a save is still checked by the server). */
export function findUnknownFields(
  text: string | null | undefined,
  known: readonly string[],
): string[] {
  const set = new Set(known.map((k) => k.toLowerCase()))
  return findFieldNames(text).filter((name) => !set.has(name))
}

/** True when `{{` or `}}` is left over that is not part of a well-formed token. */
export function hasStrayBraces(text: string | null | undefined): boolean {
  if (!text) return false
  return /\{\{|\}\}/.test(text.replace(TOKEN, ''))
}

/** Inserts a token at the caret (or replaces the selection). Returns the new text and caret. */
export function insertToken(
  text: string,
  name: string,
  selectionStart: number,
  selectionEnd: number = selectionStart,
): { text: string; caret: number } {
  const token = formatToken(name)
  const start = Math.max(0, Math.min(selectionStart, text.length))
  const end = Math.max(start, Math.min(selectionEnd, text.length))
  return { text: text.slice(0, start) + token + text.slice(end), caret: start + token.length }
}

/**
 * A rough GSM-7 / UCS-2 segment estimate of the TEMPLATE text (fields counted at their token length,
 * so it is only a guide). 160 characters per single segment, 153 when concatenated; UCS-2: 70 / 67.
 */
export function estimateSmsSegments(text: string): { characters: number; segments: number } {
  const characters = [...text].length
  if (characters === 0) return { characters, segments: 0 }
  // eslint-disable-next-line no-control-regex
  const gsm = /^[\x0A\x0D\x20-\x7E]*$/.test(text)
  const [single, multi] = gsm ? [160, 153] : [70, 67]
  return { characters, segments: characters <= single ? 1 : Math.ceil(characters / multi) }
}
