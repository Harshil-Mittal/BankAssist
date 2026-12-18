# Presentation outline

Author: Harshil Mittal. Ten slides, about 10 minutes, plus the [5-minute demo](demo-script.md).

1. **BankAssist: banking applications with an AI-assisted support team**
   - Harshil Mittal, pre-joining assessment for Incedo
   - Visual: home page screenshot

2. **Customers wait without answers, and agents read too much**
   - Customers do not know where an application stands or what is missing
   - Agents read long threads and write similar replies by hand
   - Goal: a clear status for customers, and a faster first draft for agents

3. **One app serves customers, agents and admins**
   - Customer: apply, upload KYC, track, get notified, raise tickets
   - Agent: review, decide, reply with AI help. Admin: products and users
   - Visual: the five statuses, from Submitted to Approved or Rejected

4. **Live demo**
   - Follow the demo script
   - Backup: screenshots of the review page and the AI panel

5. **CloudFront is the only public door**
   - Angular on S3, .NET 10 API on Elastic Beanstalk, PostgreSQL on RDS
   - S3 for KYC files, SES for email, Bedrock for AI, Secrets Manager for secrets
   - Visual: architecture diagram

6. **Business rules live in one place**
   - Clean Architecture: the domain depends on nothing
   - A decision, its audit record, notification and email are saved together
   - Every AWS service has a local stand-in, so the app runs and is tested without AWS

7. **The AI advises, and people decide**
   - Tickets: one Claude call gives a summary, sentiment, reply and next actions
   - Applications: risk signals and a suggested decision; the audit log shows whether the agent followed it
   - Customers: Ask BankAssist answers from products and their own requests, and hands over to a ticket
   - PAN, Aadhaar, phone and email are masked first
   - Output is checked field by field, with one retry. The model cannot change data
   - Visual: the sequence diagram

8. **Security is built in at each layer**
   - 15-minute tokens, single-use refresh tokens, lockout and rate limits
   - Private encrypted files with 5-minute links, checked by content
   - A server role limited to one bucket, one secret, one model and one sender

9. **169 automated tests, and one command to deploy**
   - 144 API tests, on both an in-memory database and PostgreSQL, and 25 web tests
   - Covered: status rules, access between customers, KYC checks, AI answers, sign-in
   - One CloudFormation template creates everything for about 1 USD a day

10. **What I learned, and what comes next**
    - What I learned: *add two or three points in your own words*
    - Next: virus scanning of uploads, SMS codes for sign-in, an AI model that stays in India
    - Questions
