# Phase-4 extras: findings and design, nothing built

**Status: investigated by reading code and OpenAPI files in the sibling repos on 2026-10-24. No live service was called and nothing here was compiled or run. Neither extra is built.** Both are marked *planned* in the website's "How it works" page and in the feature tour, which is accurate.

## 1. "New jobs near you" merge field: planned, not built

### What was looked at

Candidate job board APIs expose an anonymous search of published jobs, but their request contracts differ: most filter by coordinates and radius, some only by state or city, and filter ids and date types vary. A Recruiter CRM prospect has a city, state and postal code but **no coordinates**.

### Why it is not built

The brief for this step was: build it only if one clean, documented API is confirmed, otherwise write the design and do not invent one. None is confirmed:

1. **No single contract.** Each board has its own request shape, so a gateway would be one adapter per board, each against a service nobody has called from this repo.
2. **The filters need ids the CRM does not have.** Specialty, state and discipline filters are Guid ids from each board's own reference data. A prospect carries an NPI taxonomy and a two-letter state. Mapping them needs a reference lookup per board, or an unfiltered "newest jobs" list, which is not "near you".
3. **Location needs coordinates or a geocoder.** See above.
4. **No public link.** A job card is linked by a canonical URL built from slugs and a public host. The public hosts are deployment facts that are not recorded in any contract file, and this repo must not invent them.
5. **It touches the send path.** The merge values are built in `MergeValueBuilder` (pure) and used by `MessageComposer` (pure, no I/O) inside `MessageDeliveryService`. Adding a network call there changes a class that is the only holder of a sender, in a code base that has not yet been run end to end. That is the wrong place to add an untested external dependency.
6. **Timing.** Searching at compose time makes a send depend on another service being up. See the design below for how that is avoided.

### Design for when it is built (still a plan)

- `IJobBoardGateway` in a new `Nullref.RecruiterCrm.Integrations.JobBoards` project, same shape as `INpiDataGateway` and the HireHub gateway: **never throws**, returns a result object (`Ok`, `Jobs`, `Reason`), has a null implementation that returns an empty list, and is the default.
- Settings `JobBoards:Enabled` (default **false**, the kill switch), `JobBoards:Boards` (a list of base URLs and kinds), `JobBoards:TimeoutSeconds`, `JobBoards:MaxJobs`. Nothing is called while `Enabled` is false.
- Start with **one** board, preferably one that accepts a postal code, with a 50 mile radius, jobs posted in the last 30 days and `pageSize = MaxJobs`. Add others as adapters once each is confirmed against a running service.
- New merge field `{{nearby_jobs}}` in `MergeFields.All` (not email-only), fallback text such as "Tell me what you are looking for and I will watch for roles." Unknown fields stay rejected at save time, exactly as today.
- Resolve the value **before** `CanContact`, outside the send transaction, cache it per (postal code, day), and give it a short timeout. A failure, a timeout, a disabled gateway or an empty list all produce the fallback text. The gate is asked after the value is resolved and again after the message is queued, as it is for every message today, so the gateway can never cause a send and can never block the gate.
- Output is plain text, a few lines, each job's title, city, state and link; values go through the same control-character clean-up as every merge value, and a job title containing `{{x}}` is inserted as written, never expanded.
- Preview in the template editor uses a fixed sample, never the live boards.
- Tests: the null gateway, the fallback on failure, timeout and empty, unknown-field rejection, the preview, and a structural test that the gateway is not reachable from anything that can send.

## 2. "Assignment ending" trigger: blocked

The plan says this depends on Timesheets exposing assignment end dates. Timesheets (`C:\code\timesheets`) does store them: the `assignment` table has `start_date` and `end_date` (the last day, inclusive), the clinician has an optional `npi`. But:

- **Nothing exposes them to another system.** The only system-to-system endpoint is the **inbound** `POST api/v1/integration/placement` (a shared `X-Integration-Key`; another platform reports a placement to Timesheets). Assignment reads are for signed-in staff and clinicians of Timesheets itself.
- **There is no way to match** a Timesheets clinician to a Recruiter CRM prospect except by an optional NPI.
- **It is not a prospect event.** A person with a running assignment has applied and been placed. In the model this product uses, they are HireHub's candidate (or a Timesheets clinician), not a prospect, so a prospect trigger would need a decision about stage and consent that has not been made.

So it is **not built**. To unblock it Timesheets needs a read endpoint (or an event) giving a clinician's NPI and assignment end date, with its own key; Recruiter CRM would then need a decision on whether a handed-off or former prospect can re-enter a "re-engagement" sequence and under which consent. Nothing was written for it.

## 3. What changed in the product because of this step

Nothing in code. The website's "How it works" text already says job boards and resume parsers are "Planned, optional" and "This is not built", which stays true, so `howItWorksContent.ts` and its tests were left alone.
