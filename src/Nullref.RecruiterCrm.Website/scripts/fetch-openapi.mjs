// Pulls the live contract from a running API into openapi.json (the committed contract).
// Usage: npm run generate                (API on http://localhost:6270, `dotnet run` in WebsiteApi)
//        API_URL=http://host:port npm run generate
// The API serves Swagger in Development only. The usual route is ApiSpecTest in
// Nullref.RecruiterCrm.WebsiteApi.Tests, which regenerates the same file without a running API.
import { writeFile } from 'node:fs/promises'

const base = process.env.API_URL ?? 'http://localhost:6270'
const url = `${base}/api/swagger/v1/swagger.json`
const res = await fetch(url)
if (!res.ok) {
  console.error(`GET ${url} failed with ${res.status}`)
  process.exit(1)
}
const json = JSON.stringify(await res.json(), null, 2).replace(/\n/g, '\r\n') + '\r\n'
await writeFile(new URL('../openapi.json', import.meta.url), json)
console.log(`openapi.json updated from ${url}`)
