// `npm run generate:check` (the first step of `npm run verify`).
//
// Fails unless src/lib/api-schema.d.ts is exactly what openapi-typescript generates from the
// committed contract (openapi.json). openapi.json is produced by ApiSpecTest in
// Nullref.RecruiterCrm.WebsiteApi.Tests (Debug build) or fetched from a running API by
// `npm run generate`; it is never edited by hand. Fix a failure with `npm run generate:types`.
//
// Plain Node rather than a shell one-liner so it runs the same on Windows and Linux. Line endings
// are normalised before comparing, because git may check the file out as CRLF.
import { spawnSync } from 'node:child_process'
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const spec = path.join(root, 'openapi.json')
const schema = path.join(root, 'src', 'lib', 'api-schema.d.ts')
const cli = path.join(root, 'node_modules', 'openapi-typescript', 'bin', 'cli.js')

if (!existsSync(spec)) {
  console.error(
    'generate:check: openapi.json is missing. Generate it with ApiSpecTest (see AGENTS.md) or `npm run generate`.',
  )
  process.exit(1)
}

const dir = mkdtempSync(path.join(tmpdir(), 'rc-api-schema-'))
const fresh = path.join(dir, 'api-schema.d.ts')
try {
  const run = spawnSync(process.execPath, [cli, spec, '-o', fresh], {
    cwd: root,
    stdio: ['ignore', 'ignore', 'inherit'],
  })
  if (run.status !== 0) {
    console.error('generate:check: openapi-typescript failed')
    process.exit(run.status ?? 1)
  }
  const normalise = (file) => readFileSync(file, 'utf8').replace(/\r\n/g, '\n')
  if (!existsSync(schema)) {
    console.error(
      'generate:check: src/lib/api-schema.d.ts is missing. Run `npm run generate:types`.',
    )
    process.exit(1)
  }
  if (normalise(schema) !== normalise(fresh)) {
    console.error(
      'generate:check: src/lib/api-schema.d.ts is out of date with openapi.json. Run `npm run generate:types`.',
    )
    process.exit(1)
  }
  console.log('generate:check: api-schema.d.ts matches openapi.json')
} finally {
  rmSync(dir, { recursive: true, force: true })
}
