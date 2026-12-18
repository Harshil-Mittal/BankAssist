# 5-minute demo script

Author: Harshil Mittal

## Before you start

- Open two browser windows: a normal one for the **customer** and a private one for the **agent**.
- Have the demo password and the files in [docs/samples](samples) ready.
- For the email part, register the customer with an address that is verified in SES, and open that inbox in a tab.
- Run through it once on the deployed app, so that the first AI call is not live.
- Complete the customer's profile before the demo. This saves about 30 seconds.

| Time | Who | Do | Say |
|---|---|---|---|
| 0:00 | – | Show the home page | "BankAssist has two sides. Customers apply for products and follow every step. Support agents get an AI assistant. It runs on AWS, and the assistant is Claude on Amazon Bedrock." |
| 0:30 | Customer | Sign in. **Products > Apply** for the personal loan. Open the **EMI calculator** on the card, then apply. Enter 5,00,000, 24 months, and an income of 9,00,000 | "The customer sees the monthly payment before applying. The form checks the product's limits, and the API checks them again." |
| 1:00 | Customer | Upload the three sample files, review, submit | "The API decides the file type from its contents, not its name. The files go to a private, encrypted S3 bucket." |
| 1:30 | Agent | Sign in. Open the application and choose **Start review**. View a document, verify all three, then **Confirm KYC** | "This link works for five minutes. KYC cannot be confirmed until all three documents are verified. That rule is in the domain layer, so no screen can skip it." |
| 2:00 | Agent | On the review page, choose **Assess with AI** after confirming KYC | "The AI lists what speaks for and against the application and suggests a decision. The agent decides, and the audit log notes whether they followed it." |
| 2:10 | Agent | **Approve** with remarks | "One transaction saves the status, the audit record, the notification and the email. If the mail service is down, the email is sent later, not lost." |
| 2:30 | Customer | Show the bell, the timeline and the email | "The customer sees who decided, when and why." |
| 2:50 | Customer | **Support > New request**: *"My loan is approved but I have no money yet. This is very frustrating. Call me on 9812345678."* | |
| 3:10 | Agent | Open the ticket. Choose **Analyse with AI** | "The phone number is masked before the text leaves our server. One call returns a summary, the sentiment with a score, a reply and next actions." |
| 3:40 | Agent | Edit the suggested reply, choose **Use reply**, then **Send reply** | "The AI only drafts. A person always decides. The model cannot change anything, so a malicious ticket cannot make it approve a loan." |
| 4:10 | Admin | Sign in. Show products, users, **Analytics** and the **Audit log** | "Admins manage products and staff, and every sign-in and decision is in the audit log, which exports to CSV. Each role is enforced by the API, not only by hidden menus." |
| 4:30 | – | Show the architecture diagram | "CloudFront is the only public door. The database accepts only the API. The server's role can use one bucket, one secret and one model. One template creates all of it, and one command deletes it." |
| 5:00 | – | Stop | "I'm happy to show the code or the tests." |

## If something breaks

- **AI is slow or unavailable:** show the saved result of an earlier ticket. "An AI failure never blocks the agent, who can still reply."
- **The email is late:** show the notification in the app. The worker sends email every 10 seconds, but the inbox may be slow.
- **The site is down:** run the same demo locally. The app works without AWS.

## Questions to expect

| Question | Short answer |
|---|---|
| How do you stop a customer from seeing another's data? | Every query is limited to the signed-in customer, and tests check it. The answer is 404, so it reveals nothing. |
| Why keep the token in memory? | Scripts can read `localStorage`. The refresh token is in an HttpOnly cookie, works once, and reuse ends the session. |
| What if the model returns bad JSON? | Every field is checked. The API asks once more with the reason, then shows a clear error. |
| Why not a low temperature? | Current Claude models reject the setting. I use low effort and a JSON schema for consistency. |
| What about prompt injection? | The ticket is marked as data, the output is checked, and the model has no tools. An agent reads every draft. |
| How would it scale? | Add a load balancer and more servers. The API keeps no session, so only migrations and the email worker need a change. |
| What would you improve first? | Virus scanning of uploads, SMS codes as a second sign-in option, and a Bedrock model that stays in India. |
