# PayFollow AI

PayFollow AI is an ASP.NET Core application for invoice follow-ups, AI-assisted reminders, dashboard insights, and payment tracking.

## Problem

Many small and mid sized B2B and small retail businesses sell on credit, yet following up on unpaid invoices remains a manual, error prone process. Owners and accounts teams spend hours scanning spreadsheets or ledgers to decide whom to chase, drafting individual reminder messages, and trying to remember past customer replies. Without automated prioritization or centralized tracking, high risk and high value balances easily slip past due dates, follow-ups become inconsistent in both timing and tone, and critical context such as promised payment dates or disputes gets buried in scattered email threads and chat histories. The result is delayed cash flow, unnecessary manual effort, and strained customer relationships.

## Solution

Many companies/businesses can register. Users log in, and access is controlled by user roles.

1. Import invoices from a CSV file.
2. Rank overdue invoices by a priority score.
3. AI insights on top high priority score.
4. A user reviews, email approves and sends it.
5. AI drafts a reminder.
6. AI sends the draft email by user.
7. Reduce manual follow ups.
8. Mark as Paid if settlement is done.
9. Track invoice history.

## Demo

### Video

[![Watch the PayFollow AI demo](PayFollowAI/wwwroot/images/dashboard.png)](PayFollowAI/wwwroot/video/demo.mp4)

_GitHub does not embed MP4 files from repository README files. Select the preview to open/download the video._

### UI

1. ![Login](PayFollowAI/wwwroot/images/login.png)
2. ![Dashboard](PayFollowAI/wwwroot/images/dashboard.png)
3. ![Follow-ups](PayFollowAI/wwwroot/images/followUps.png)
4. ![Invoices](PayFollowAI/wwwroot/images/invoices.png)
5. ![Invoice detail 1](PayFollowAI/wwwroot/images/invoiceDetail1.png)
6. ![Invoice detail 2](PayFollowAI/wwwroot/images/invoiceDetail2.png)

### n8n Workflow

1. ![AI insight flow](PayFollowAI/wwwroot/images/ai-insight-flow.png)
2. ![AI create reminder draft](PayFollowAI/wwwroot/images/ai-create-reminder-draft.png)
3. ![AI send email](PayFollowAI/wwwroot/images/ai-send-email.png)

### Database tables

1. ![Customers table](PayFollowAI/wwwroot/images/tbl_Customers.png)
2. ![Invoices table](PayFollowAI/wwwroot/images/tbl_Invoices.png)
3. ![Follow-ups table](PayFollowAI/wwwroot/images/tbl_FollowUps.png)
4. ![Logins table](PayFollowAI/wwwroot/images/tbl_Logins.png)

## Tech stack

| Layer      | Technology                                                         |
| ---------- | ------------------------------------------------------------------ |
| Web UI     | ASP.NET Core MVC (.NET 10)                                         |
| Database   | Microsoft Entity Framework Core with MS SQL Server                 |
| Automation | n8n                                                                |
| AI         | n8n AI Agent with Google Gemini Chat Model (Gemini 3.5 Flash Lite) |

## Architecture

```text
┌─────────────────────────┐
│        Web User         │
└────────────┬────────────┘
             │ HTTPS
┌────────────▼────────────┐
│  ASP.NET Core MVC UI    │
│  Authentication, Views  │
│  Controllers, Services  │
└────────────┬────────────┘
             │ EF Core
┌────────────▼────────────┐       ┌─────────────────────────┐
│      MS SQL Server      │       │           n8n           │
│ Customers, Invoices,    │       │ AI insight and reminder │
│ FollowUps, Logins       │       │ workflows / webhooks    │
└─────────────────────────┘       └────────────┬────────────┘
                                               │
                                  ┌────────────▼────────────┐
                                  │ Google Gemini Chat Model│
                                  │ Gemini 3.5 Flash Lite   │
                                  └─────────────────────────┘
```

The MVC application handles authentication, CSV import, dashboard calculations, invoice detail workflows, and persistence. n8n receives HTTP webhook requests for AI insights and reminder actions, uses the Gemini chat model to draft AI output and send email, and returns the results to the application. Entity Framework Core persists application data in MS SQL Server.

## Key technical decisions

| Decision                       | Reason                                                                                                                     |
| ------------------------------ | -------------------------------------------------------------------------------------------------------------------------- |
| ASP.NET Core MVC (.NET 10)     | Provides a maintainable web application with server-rendered views, controllers, authentication, and dependency injection. |
| Entity Framework Core          | Provides a strongly typed data-access layer and migration-based schema management for MS SQL Server.                       |
| MS SQL Server                  | Provides reliable relational storage for customers, invoices, follow-ups, promises, and login accounts.                    |
| Cookie-based authentication    | Keeps authenticated sessions browser-friendly while supporting protected controllers and role-based authorization.         |
| n8n webhooks                   | Decouples AI insight, reminder draft, and email workflows from the ASP.NET application.                                    |
| Google Gemini via n8n AI Agent | Generates invoice insights and reminder email content without embedding AI-provider logic directly in controllers.         |
| Priority score calculation     | Ranks invoices consistently using overdue age, outstanding value, response history, and payment pattern factors.           |
| Follow-up history per invoice  | Keeps a persistent audit trail of reminders, replies, promises, payments, and other invoice events.                        |
| CSV invoice import             | Supports fast bulk onboarding of invoice records using a familiar, portable file format.                                   |

## Business rules

**Priority score (0 to 100)**

| Factor                                                       | Points |
| ------------------------------------------------------------ | ------ |
| Days overdue (capped at 60)                                  | 40     |
| Outstanding amount, relative to the largest overdue balance  | 30     |
| Broken promises (10 each, up to 2)                           | 20     |
| Days since last contact (capped at 14; never contacted = 10) | 10     |

**Reminder tone:** Friendly (1-15 days), Firm (16-45), Final notice (46+). A broken promise raises it one level.

## Getting started

### Prerequisites

- .NET 10 SDK
- n8n (local or Docker)

### Setup

Clone the repository and restore the application:

```bash
git clone https://github.com/yash-nagi/pay-follow-ai.git
cd pay-follow-ai
dotnet restore ./PayFollowAI/PayFollowAI.csproj
dotnet ef database update --project ./PayFollowAI/PayFollowAI.csproj
dotnet run --project ./PayFollowAI/PayFollowAI.csproj
```

Configure the SQL Server connection string in `PayFollowAI/appsettings.json` before running the database update.

View the repository on GitHub:

```bash
open https://github.com/yash-nagi/pay-follow-ai
```

Start n8n with Docker Compose:

```bash
cd n8n-payfollow-service
docker compose up -d
```

n8n is available at `http://localhost:5678`. Create `n8n-payfollow-service/.env` with `WEBHOOK_URL`, `N8N_ENCRYPTION_KEY`, and `PAYFOLLOWUP_SECRET`, using your own secure values. Then start the compose service. Configure the AI insight, reminder, and sent-email webhooks used by `PayFollowAI/appsettings.json`, then activate the workflows.

## Import CSV file

Use one of the sample CSV files from `PayFollowAI/wwwroot/files` to import invoices:

- [invoices.csv](PayFollowAI/wwwroot/files/invoices.csv)
- [invoices_new.csv](PayFollowAI/wwwroot/files/invoices_new.csv)

Open the Invoices page in PayFollow AI, select **Import CSV**, and upload a sample file or a CSV with the required invoice columns.

## AI tools used in development

| Tool           | How I used it                                 |
| -------------- | --------------------------------------------- |
| GitHub Copilot | Coding                                        |
| Claude Desktop | Research, requirements analysis, UI/UX design |
| Gemini         | Fixing build bugs                             |
