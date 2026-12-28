<div align="center">

<img src="src/Nullref.RecruiterCrm.Website/public/apple-touch-icon.png" width="88" alt="Recruiter CRM logo">

# Recruiter CRM

**A full-stack CRM for healthcare recruiting, built around one hard rule:<br>
no message goes out unless the person agreed to receive it.**

Designed and built by **Chris Davis**.

![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![React](https://img.shields.io/badge/React-18-61DAFB)
![TypeScript](https://img.shields.io/badge/TypeScript-5-3178C6)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1)
![Status](https://img.shields.io/badge/status-proof%20of%20concept-orange)

[What it does](#what-it-does) · [Screenshots](#screenshots) · [Engineering highlights](#engineering-highlights) · [Architecture](#architecture) · [Run it](#run-it) · [License](#license)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="documentation/screenshots/today-dark.png">
  <img src="documentation/screenshots/today.png" alt="The Today page: overdue and due follow-ups beside new replies">
</picture>

</div>

## The problem

Recruiters contact clinicians long before anyone applies for a job. That early outreach is where the legal risk is: texting someone who never agreed, messaging them at night, or writing again after they said stop.

An applicant tracking system is not designed for this stage. Recruiter CRM covers it, and hands a person over to the hiring system only once they show interest.

```mermaid
flowchart LR
    N["NpiData<br/>public provider registry"] -->|search and add| C["Recruiter CRM<br/>prospects and outreach"]
    C -->|interested| H["HireHub<br/>candidates, jobs, hiring"]
    C <-->|"text and email"| M["Twilio / Amazon SES"]
```

## What it does

| Area | What a recruiter can do |
|---|---|
| **Find clinicians** | Search a provider registry by name, specialty, credential, state or distance from a ZIP code, save searches and add people as prospects |
| **Keep one record each** | Stage, owner, phone numbers and email addresses, consent history, notes and a timeline of activity |
| **Record consent** | Store how each person agreed, when, who captured it and the exact wording they saw, separately for each number or address |
| **Write outreach once** | Templates with merge fields such as `{{first_name}}`, checked on save and previewed before use |
| **Run sequences** | Multi-step text and email campaigns with delays and send windows |
| **Plan the day** | Overdue follow-ups, what is due today and new replies on one screen |
| **See every message** | An outbox of everything composed or received, including blocked messages and the reason |
| **Hand off** | Send an interested prospect to the applicant tracking system as a candidate |
| **Control access** | Admin, Team lead, Recruiter and Viewer roles, with own, team or all visibility |

## Screenshots

*All people and data are fictional. These are the real web pages running on sample responses, not a live server.*

### Prospects
![Prospect list with stage, specialty, location and owner](documentation/screenshots/prospects.png)

### Can we contact this person?
Each record answers the question directly, for text and for email, with the reason.

![A prospect's record showing whether text and email are allowed](documentation/screenshots/prospect-detail.png)

### Sourcing
![Provider registry search results with distance from a ZIP code](documentation/screenshots/sourcing.png)

### Sequences and templates
| Sequences | Templates |
|---|---|
| ![A three-step outreach sequence](documentation/screenshots/sequences.png) | ![Template editor with merge fields and preview](documentation/screenshots/templates.png) |

### Outbox
![Outbox showing logged, queued, received and blocked messages](documentation/screenshots/outbox.png)

<details>
<summary><b>Public home page</b></summary>

![Public home page](documentation/screenshots/home.png)

</details>

## Engineering highlights

### One gate for every message

All contact rules live in one place. Each message is checked when it is queued and **again just before it is sent**, so an opt-out that arrives in between still counts.

```mermaid
flowchart LR
    D["Step is due"] --> G1{"Allowed?"}
    G1 -->|no| B["Blocked<br/>reason recorded"]
    G1 -->|yes| Q["Queued"]
    Q --> G2{"Still allowed?"}
    G2 -->|no| B
    G2 -->|yes| S["Sent<br/>and logged"]
```

The gate enforces:

- Recorded consent for that exact number or address
- A global suppression list, which overrides consent
- STOP replies and one-click unsubscribe (RFC 8058)
- Texts only from 8:00 am to 9:00 pm in the recipient's own time zone, and none if that zone is unknown
- No texts to practice phone numbers from the registry

Only one class can reach a message sender, and a test fails the build's test run if another one gains access.

### Designed to fail safely

- **Sending is off by default**, with separate switches for text and email. When off, messages are recorded and nothing leaves the system.
- **A crash mid-send does not send twice.** The message is marked as failed and the sequence pauses for a person to look.
- **Inbound webhooks are verified** (provider signatures) and rate limited.
- **Integrations return results instead of throwing**, so an outage at a provider does not break the app.
- **Permissions are read from the database on the server**, not trusted from the sign-in token.

### Testing

About 1,500 .NET tests (xUnit and Moq) and 200 website tests (Vitest), including structural tests that protect the design rules above. All of them pass.

This is not legal advice and has had no legal review. [Compliance notes](documentation/tech-docs/compliance.md) list what is enforced and what is still missing.

## Architecture

```mermaid
flowchart TB
    W["Website<br/>React, TypeScript, Vite, TanStack Query"] -->|"REST + JWT, client types generated from OpenAPI"| A["Web API<br/>.NET 10, MediatR, background jobs"]
    A --> S["Services<br/>one folder per feature, contact gate"]
    S --> D[("PostgreSQL<br/>Entity Framework Core")]
    S --> I["Integrations<br/>Twilio, Amazon SES, HireHub, NpiData"]
```

| | |
|---|---|
| **Back end** | .NET 10, 15 projects in layers, 63 REST operations, 16 tables |
| **Front end** | React 18 and TypeScript, light and dark themes |
| **Background work** | Scheduled jobs for sending sequence steps and syncing hand-offs |
| **Deployment** | [Docker Compose template](deploy-example/README.md) with nginx |

More detail: [architecture](documentation/tech-docs/architecture.md) · [API](documentation/tech-docs/api.md) · [integrations](documentation/tech-docs/ecosystem.md) · [messaging](documentation/tech-docs/messaging.md)

## Project status

This is a **proof of concept**, not a live service.

| | |
|---|---|
| Working in code and covered by tests | Contact rules, sequences, templates, consent, suppression, roles, unsubscribe |
| Built but never run against the real service | NpiData, HireHub, Twilio and Amazon SES |
| Not built | A "new jobs near you" message field, an "assignment ending" trigger, user management screens for adding or editing people |

## Run it

<details>
<summary><b>Setup steps</b></summary>

> [!NOTE]
> The `Nullref.*` packages restore from https://nuget.nullref.io, which `src/nuget.config` already lists. These steps have not been verified end to end.

**You need:** .NET SDK 10, Node.js 22.22.2 or later with npm, and PostgreSQL.

1. Create an empty database named `crm`.
2. In the `WebsiteApi`, `DataStorage.Migrations` and `MockData.TestHarness` projects under `src/`, create `appsettings.development.json` as described in [running locally](documentation/tech-docs/running-locally.md).
3. Create the tables and load demo data. **The loader deletes every row first**, so use a throwaway database.

   ```bash
   cd src
   dotnet run --project Nullref.RecruiterCrm.DataStorage.Migrations
   dotnet run --project Nullref.RecruiterCrm.MockData.TestHarness
   ```

4. Start the API:

   ```bash
   dotnet run --project Nullref.RecruiterCrm.WebsiteApi
   ```

5. In a second terminal, from `src/`, start the website:

   ```bash
   cd Nullref.RecruiterCrm.Website
   npm install
   npm run dev
   ```

The website is at http://localhost:5714 and Swagger at http://localhost:6270/api/swagger.

Demo sign-in (local demo data only), password `Demo-password-1`: `morgan.hale@example.com` (Admin), `dana.whitfield@example.com` (Team lead), `priya.raman@example.com` (Recruiter), `riley.chen@example.com` (Viewer).

</details>

## License

Copyright (c) 2026 Chris Davis. Free for noncommercial use under the [PolyForm Noncommercial License 1.0.0](LICENSE).
All other rights are reserved. **For commercial use, contact Chris Davis at [cdavis@nullref.io](mailto:cdavis@nullref.io).**
