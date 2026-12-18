# BankAssist

A customer banking app with AI help on both sides. An admin chooses where the AI answers come from: an open model on Groq, or Claude on Amazon Bedrock. Customers apply for products, upload KYC documents, follow every decision and can ask the in-app assistant about products and their own requests. Agents review applications with an AI assessment of the risks, and answer tickets with a summary, a sentiment score, a suggested reply and next actions.

**Author:** Harshil Mittal

**Live app:** <https://www.bankassist.tech> (until the assessment ends)

![Home page](docs/screenshots/home.png)

## Demo videos

| Customer (5:13) | Agent (2:11) | Administrator (2:06) |
|---|---|---|
| [![Customer demo](docs/videos/customer.jpg)](docs/videos/customer.mp4) | [![Agent demo](docs/videos/agent.jpg)](docs/videos/agent.mp4) | [![Administrator demo](docs/videos/admin.jpg)](docs/videos/admin.mp4) |
| Opens an account, checks the EMI calculator, applies for a personal loan with KYC documents, asks the Ask BankAssist chat about it and asks support a question. Then sees the approval and the agent's reply, rates the answer, applies for a fixed deposit and withdraws it, and signs in with an emailed code. | Starts the review, verifies each document, confirms KYC, gets an AI assessment and approves. Then opens the ticket, runs the AI assistant, uses the suggested reply, resolves the ticket and looks at the analytics. | Adds a product and changes its rate, adds a staff member, deactivates and reactivates the account, tests the AI provider in Settings, then filters the audit log and exports it as CSV. |

The AI answers in the videos come from `openai/gpt-oss-120b` on Groq.

## Features

| Customer | Agent | Admin |
|---|---|---|
| Register, sign in, manage a profile | Application queue with search, filters and paging | Everything an agent can do |
| Reset a forgotten password by email, or change it | View, verify or reject each KYC document | Add, edit, hide and delete products |
| Two-step sign-in with a 6-digit code sent by email | Move an application forward or reject it with remarks | Create agents and admins |
| Apply for a savings account, credit card, personal loan or fixed deposit | Ticket inbox and replies, with the customer's rating once resolved | Deactivate users |
| Work out the monthly payment of a loan or the maturity value of a deposit before applying | **Analyse with AI**: summary, sentiment, editable reply, next best actions | Audit log of sign-ins, decisions and changes, with filters |
| Upload PAN, Aadhaar and address proof (PDF, JPG, PNG, up to 5 MB) | Analytics: volumes per day, approval rate, time to decision, outcomes by product, customer satisfaction, ticket priorities and sentiment over 7, 30 or 90 days | Export applications, tickets and the audit log as CSV |
| Follow the status timeline, and withdraw an application that is not decided yet | | **Settings**: switch the AI provider between Groq, Amazon Bedrock and the sample engine, and test each one, with no redeploy. Turn quick demo sign-in on or off |
| Raise support tickets and rate the help once a ticket is resolved | | |
| Get notifications in the app and by email, and choose which ones are emailed | **Assess with AI**: risk signals, a risk level and a suggested decision with reasons for each application | |
| **Ask BankAssist**: a chat assistant that answers from the products and the customer's own applications and tickets, and hands over to a support request when a person is needed | | |
| Use it on a phone, in a light or dark theme | | |

The AI only advises. An agent always reviews, edits and sends a reply, and makes every decision; the audit log records whether a decision matched the AI's suggestion. The customer assistant cannot change anything, and its conversations are not stored.

## Architecture

```mermaid
flowchart LR
    user([Browser]) -->|HTTPS| cf[CloudFront]
    cf -->|pages| web[(S3: Angular app)]
    cf -->|/api| api[.NET 10 API<br/>Elastic Beanstalk]
    api --> db[(RDS PostgreSQL)]
    api -->|KYC files| kyc[(S3: private, SSE-KMS)]
    user -.->|5-minute signed link| kyc
    api -->|emails| ses[SES]
    api -->|masked ticket text| ai[Bedrock: Claude]
    api --> sm[Secrets Manager]
    api --> cw[CloudWatch Logs]
```

| Part | Technology |
|---|---|
| Web app | Angular 22 (standalone components, signals), Angular Material, TypeScript |
| API | .NET 10, Clean Architecture, EF Core 10, ASP.NET Core Identity, JWT, FluentValidation, Serilog, Swagger |
| Database | PostgreSQL |
| AI | Groq (OpenAI-compatible API) or Claude on Amazon Bedrock (Converse API), switched by an admin at runtime; a built-in rule engine answers if either fails |
| Hosting | CloudFront, S3, Elastic Beanstalk, RDS, SES, Secrets Manager, CloudWatch, described in one CloudFormation template |

More: [architecture and design decisions](docs/architecture.md), [deployment](docs/deployment.md), [demo script](docs/demo-script.md), [presentation outline](docs/presentation-outline.md).

## Run it locally

You need the .NET 10 SDK, Node.js 26 and PostgreSQL ([Postgres.app](https://postgresapp.com) on a Mac), with `psql` on your path. No AWS account is needed: files and emails go to `backend/BankAssist.Api/App_Data`, and a stand-in plays the AI.

```bash
./scripts/setup-local.sh                        # once: creates the database and secrets, prints the demo password
dotnet run --project backend/BankAssist.Api     # API on http://localhost:5080
```

In a second terminal:

```bash
cd frontend
npm ci
npm start                                       # app on http://localhost:4200
```

The API creates the tables and the demo data when it starts. The first time, Postgres.app asks whether the app may connect: click **Allow**.

Swagger is at <http://localhost:5080/swagger>. To try the API in Postman, import [docs/BankAssist.postman_collection.json](docs/BankAssist.postman_collection.json).

### Demo accounts

| Role | Email |
|---|---|
| Customer | `customer@bankassist.example` |
| Agent | `agent@bankassist.example` |
| Admin | `admin@bankassist.example` |

All three use the password that `setup-local.sh` prints. It is random for each installation, so it is not in this repository. The live app has its own password, kept in Secrets Manager ([how to read it](docs/deployment.md)). [docs/samples](docs/samples) has sample KYC files to upload.

An admin can also turn on **Quick demo sign-in** in Settings. The sign-in page then shows Customer, Agent and Admin buttons that open these accounts without a password, which is handy for a reviewer. The normal sign-in keeps working, and the same switch turns the buttons off again. It is off until an admin turns it on.

## Tests

```bash
dotnet test backend/BankAssist.slnx     # 168 tests
cd frontend && npx ng test --watch=false # 25 tests
```

The API tests start the real application in memory and call it over HTTP, so they cover routing, sign-in, policies and validation together. They use EF InMemory by default. To run the same tests on PostgreSQL:

```bash
BANKASSIST_TEST_DB="Host=localhost;Username=$(whoami)" dotnet test backend/BankAssist.slnx
```

## Settings

Set these as environment variables (`Section__Key`) or .NET user secrets (`Section:Key`).

| Setting | Meaning | Default |
|---|---|---|
| `ConnectionStrings__Default` | PostgreSQL connection | set by `setup-local.sh` |
| `Jwt__Key` | Signing key, at least 32 characters. **Secret** | set by `setup-local.sh` |
| `Seed__DemoPassword` | Password of the demo accounts. Without it they are not created. **Secret** | set by `setup-local.sh` |
| `DbPassword` | Database password, if it is not in the connection string. **Secret** | none |
| `OriginVerify` | If set, only requests with this `X-Origin-Verify` header are accepted. **Secret** | none |
| `Aws__SecretId` | Secrets Manager secret that holds the four secrets above | none |
| `Database__MigrateOnStartup` | Update the tables and add demo data at startup | `true` in development only |
| `Storage__Provider`, `Storage__BucketName` | `Local` or `S3`, and the bucket | `Local` |
| `Email__Provider`, `Email__FromAddress` | `Local` or `Ses`, and the verified sender | `Local` |
| `Ai__Provider` | AI provider until an admin picks one in **Settings**: `Sample`, `Groq` or `Bedrock`. The admin's choice is stored in the database and wins | `Sample` |
| `Ai__ModelId`, `Ai__Region` | Bedrock inference profile and its region | `global.anthropic.claude-opus-5-5` |
| `Ai__Groq__ApiKey`, `Ai__Groq__Model` | Groq API key (**Secret**, or `Ai:Groq:ApiKey` in the app secret) and model | none, `openai/gpt-oss-120b` |
| `App__PublicUrl` | Address of the web app, used in password reset links | `http://localhost:4200` |
| `Cors__AllowedOrigins__0` | Address of the web app | `http://localhost:4200` in development |
| `Swagger__Enabled` | Show Swagger | `true` in development only |

## Deploy to AWS

```bash
SENDER_EMAIL=you@example.com ./deploy/deploy.sh    # creates everything, about 25 minutes
./deploy/teardown.sh                               # deletes everything
```

This costs about 1.20 USD a day while it exists. Read [docs/deployment.md](docs/deployment.md) first: it covers the AWS account, SES, Bedrock access and costs.

## Project structure

```
backend/
  BankAssist.Domain/          entities and business rules, no dependencies
  BankAssist.Application/     use cases, validation, interfaces for outside services
  BankAssist.Infrastructure/  EF Core, Identity, S3, SES, Bedrock, Secrets Manager
  BankAssist.Api/             controllers, security, startup
  BankAssist.Tests/
frontend/src/app/
  core/                       API client, sign-in, guards, interceptor
  pages/                      public, customer, staff and admin pages
  shared/                     reusable components
deploy/                       CloudFormation template and scripts
docs/                         architecture, deployment, demo, samples, screenshots, videos
```

## Screenshots

### AI assistant for tickets

![AI panel](docs/screenshots/ai-panel.png)

### Application review with an AI assessment

![Review](docs/screenshots/review.png)

### Ask BankAssist chat

![Ask BankAssist](docs/screenshots/help-chat.png)

### AI provider settings

![Settings](docs/screenshots/settings.png)

### Application status

![Application](docs/screenshots/application.png)

### Apply wizard with the EMI estimate

![Apply](docs/screenshots/apply-wizard.png)

### EMI and maturity calculator

![Calculator](docs/screenshots/calculator.png)

### Rating a resolved request

![Rating](docs/screenshots/rating.png)

### Analytics

![Analytics](docs/screenshots/analytics.png)

### Audit log with CSV export

![Audit log](docs/screenshots/audit.png)

### Notifications

![Notifications](docs/screenshots/notifications.png)

### Product management

![Products](docs/screenshots/admin-products.png)

