# Deployment

Author: Harshil Mittal

`deploy/deploy.sh` builds the app and creates everything from one CloudFormation template, [deploy/bankassist.yaml](../deploy/bankassist.yaml). The steps below are in order. Only steps 1 and 3 need the AWS console.

## What it costs

The app runs in Sydney (`ap-southeast-2`), because the AWS account allows only that region. Set `AWS_REGION` to use another one. These are the Sydney prices in December 2026. Check them in the [AWS calculator](https://calculator.aws).

| Resource | USD a day |
|---|---|
| RDS `db.t4g.micro` with 20 GB | 0.70 |
| EC2 `t3.micro` with its disk | 0.35 |
| Public IPv4 address | 0.12 |
| Secrets Manager secret | 0.01 |
| S3, CloudFront, SES, CloudWatch | close to 0 at demo traffic |
| **Total** | **about 1.20** |

Each AI analysis with Claude Opus 5.5 costs about 2 US cents. On the AWS Free plan this is paid from the sign-up credits: 100 USD lasts about 80 days. A budget emails you at 5 USD and when the month is heading past 10 USD. It warns you, but it does not stop anything.

## 1. Prepare the AWS account (console)

1. Sign in as the root user, turn on MFA, and then stop using that user.
2. Open **IAM > Users > Create user**. Name it `bankassist-deploy`, allow console access, and attach `AdministratorAccess`. Turn on MFA for it. The template creates IAM roles, so a narrower policy would give little real protection. Delete this user after the assessment.
3. Sign in to the console as `bankassist-deploy`.

## 2. Install and sign in to the AWS CLI

```bash
brew install awscli
aws configure set region ap-southeast-2 --profile bankassist
aws login --profile bankassist          # opens the browser, so no long-term keys are stored
export AWS_PROFILE=bankassist
aws sts get-caller-identity             # must show bankassist-deploy
```

## 3. Get access to Claude on Bedrock

1. In the console, choose the Sydney region. Open **Amazon Bedrock > Model catalog**, choose **Claude Opus 5.5**, and open it in the playground. If AWS asks for use-case details, fill in the form. If the console shows no form, send it from the terminal. `companyWebsite` must not be empty, so use the address of the deployed app:

   ```bash
   cat > usecase.json <<'JSON'
   {"companyName":"...","companyWebsite":"https://...","intendedUsers":"0","industryOption":"Financial services","otherIndustryOption":"","useCases":"..."}
   JSON
   aws bedrock put-use-case-for-model-access --region ap-southeast-2 --form-data fileb://usecase.json
   ```

   Access follows within about 15 minutes.
2. Send one message. The first use enables the model for the account, and it needs the permissions of this admin user.
3. Check that the API can use the same model:

```bash
aws bedrock list-inference-profiles --region ap-southeast-2 --output text \
  --query "inferenceProfileSummaries[?contains(inferenceProfileId, 'anthropic')].inferenceProfileId" | tr '\t' '\n'

aws bedrock-runtime converse --region ap-southeast-2 --model-id global.anthropic.claude-opus-5-5 \
  --messages '[{"role":"user","content":[{"text":"Say hello"}]}]' --query 'output.message.content'
```

If the profile is not listed in Sydney, choose another profile in the next step, for example `AI_MODEL_ID=au.anthropic.claude-sonnet-4-6`. If access takes time, use `AI_PROVIDER=Fake` for now and run the script again later with `AI_PROVIDER=Bedrock`.

## 4. Deploy

```bash
SENDER_EMAIL=you@example.com ./deploy/deploy.sh
```

The script shows the account and asks before it creates anything. It then:

1. builds the API and the web app, so a build error costs nothing
2. creates the secret `bankassist/app` with random values
3. creates the database, buckets, roles, email identity and budget
4. uploads the API and creates the Elastic Beanstalk environment and CloudFront (the API creates its tables and demo data when it starts)
5. publishes the web app and checks that the pages, API and database answer.

Run `./deploy/deploy.sh` again to publish changes. It remembers the earlier settings.

### Own domain (optional)

The app works at its `cloudfront.net` address. To use your own domain:

1. Request a certificate in **us-east-1** (CloudFront only uses certificates from there):

   ```bash
   aws acm request-certificate --region us-east-1 --domain-name example.com \
     --subject-alternative-names www.example.com --validation-method DNS
   ```

2. At your DNS provider, add the two validation CNAME records that `aws acm describe-certificate` shows, and a CNAME from `www` to the `cloudfront.net` address. Most providers cannot point the bare domain at CloudFront; forward it to `https://www.example.com`, or use a provider with CNAME flattening or ALIAS records.
3. When the certificate is `ISSUED`, deploy with the domain:

   ```bash
   DOMAIN_NAME=example.com CERTIFICATE_ARN=arn:aws:acm:us-east-1:... ./deploy/deploy.sh
   ```

## 5. Turn on email

1. AWS sends a verification email to the sender address. Open its link.
2. New accounts are in the SES *sandbox*: they can send only to verified addresses. For the demo, register a customer **with the sender address itself**. To use another address, verify it too:

```bash
aws sesv2 create-email-identity --email-identity someone@example.com
```

The demo accounts end in `@bankassist.example`, which cannot receive email. Their notifications still appear in the app.

## 6. Check it

Get the demo password:

```bash
aws secretsmanager get-secret-value --secret-id bankassist/app --query SecretString --output text
```

Then follow the [demo script](demo-script.md), and confirm these security points:

```bash
OUT() { aws cloudformation describe-stacks --stack-name bankassist --query "Stacks[0].Outputs[?OutputKey=='$1'].OutputValue" --output text; }
curl -sI "$(OUT Url)" | grep -iE "strict-transport|content-security"     # security headers
curl -s -o /dev/null -w '%{http_code}\n' "$(OUT Url)/api/v1/applications" # 401: sign-in needed
curl -s -m 10 "$(OUT ApiOrigin)/api/v1/products" || echo blocked          # blocked: only CloudFront gets in
curl -s -o /dev/null -w '%{http_code}\n' "https://$(OUT KycBucket).s3.ap-southeast-2.amazonaws.com/"  # 403: private
```

## Choose the AI provider

Sign in as the admin and open **Settings**. The choice applies to everyone at once, with no redeploy.

- **Groq** needs an API key from console.groq.com. Add it to the app secret: in **Secrets Manager > bankassist/app > Retrieve secret value > Edit**, add the key `Ai:Groq:ApiKey`. The API reads the secret when it starts, so restart it afterwards with `aws elasticbeanstalk restart-app-server --environment-name <environment>`.
- **Amazon Bedrock** uses the server's AWS role. Press **Test** to see whether the account's quota allows calls yet; the result shows AWS's own message.
- If the chosen provider fails, the built-in sample engine answers instead, and the answer is marked as a sample result.

## If something fails

| Problem | What to do |
|---|---|
| The stack fails | The script prints a command that shows the reason. If the first deployment was rolled back, run `teardown.sh` and start again |
| "Your account must be verified before you can add new CloudFront resources" | Happens on some new accounts. Open a support case (Account and billing, free). Meanwhile, demo the app locally |
| Email identity "already exists" | The sender was verified by hand. Delete it in **SES > Identities**, then deploy again |
| The API does not start | `aws logs tail --since 30m "$(aws logs describe-log-groups --log-group-name-prefix /aws/elasticbeanstalk --query "logGroups[?contains(logGroupName,'web.stdout')].logGroupName \| [0]" --output text)"` |
| AI answers say "Sample result" | The chosen provider failed. Press **Test** in **Settings** to see why, or look for `Bedrock call failed` or `Groq returned` in the same log. `AccessDeniedException` means step 3 is not complete |
| Bedrock says "Too many tokens per day" on the first call | New accounts can start with a quota of 0. Request an increase in **Service Quotas > Amazon Bedrock**, or open a support case |
| Bedrock says the model "is not available for this account" | Choose an older Claude model with `AI_MODEL_ID` |
| An email does not arrive | Check the spam folder and that both addresses are verified. The API retries 5 times over about 30 minutes |

## 7. Delete everything after the assessment

```bash
./deploy/teardown.sh
```

This deletes the stack, its data and the secret. Then check by hand:

- **S3**: the bucket `elasticbeanstalk-ap-southeast-2-<account>` belongs to Elastic Beanstalk and stays. It costs almost nothing. To delete it, remove its bucket policy first.
- **SES**: delete any extra addresses you verified.
- **IAM**: delete the user `bankassist-deploy`.
- **Billing > Bills**: look again after two days and confirm that there are no new charges.
