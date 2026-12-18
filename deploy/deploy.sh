#!/usr/bin/env bash
# Deploys BankAssist to AWS. The first run creates everything (about 25 minutes). Later runs publish the current code.
#   SENDER_EMAIL=you@example.com ./deploy/deploy.sh      first run
#   ./deploy/deploy.sh                                   later runs
# Optional: AWS_PROFILE, AWS_REGION, and AI_PROVIDER, AI_REGION, AI_MODEL_ID to change the assistant.
# Own domain: DOMAIN_NAME=example.com CERTIFICATE_ARN=<ACM certificate in us-east-1>.
set -euo pipefail
cd "$(dirname "$0")/.."

AWS_REGION="${AWS_REGION:-ap-southeast-2}"
export AWS_REGION AWS_DEFAULT_REGION="$AWS_REGION" AWS_PAGER=""
export AWS_RETRY_MODE=standard AWS_MAX_ATTEMPTS=10 # uploads survive a short network drop
STACK=bankassist
SECRET=bankassist/app
BUILD="$(mktemp -d)"
trap 'rm -rf "$BUILD"' EXIT

step() { printf '\n==> %s\n' "$*"; }
fail() { echo "Error: $*" >&2; exit 1; }
output() { aws cloudformation describe-stacks --stack-name "$STACK" --query "Stacks[0].Outputs[?OutputKey=='$1'].OutputValue" --output text; }

for tool in aws dotnet npm zip curl openssl; do command -v "$tool" >/dev/null || fail "$tool is not installed."; done
ACCOUNT="$(aws sts get-caller-identity --query Account --output text)" || fail "Not signed in to AWS. See docs/deployment.md."
STATUS="$(aws cloudformation describe-stacks --stack-name "$STACK" --query 'Stacks[0].StackStatus' --output text 2>/dev/null || echo NONE)"
[[ "$STATUS" != ROLLBACK_COMPLETE ]] || fail "The first deployment failed and was rolled back. Run ./deploy/teardown.sh, then try again."

PARAMS=()
[[ -z "${SENDER_EMAIL:-}" ]] || PARAMS+=("SenderEmail=$SENDER_EMAIL")
[[ -z "${AI_PROVIDER:-}" ]] || PARAMS+=("AiProvider=$AI_PROVIDER")
[[ -z "${AI_REGION:-}" ]] || PARAMS+=("AiRegion=$AI_REGION")
[[ -z "${AI_MODEL_ID:-}" ]] || PARAMS+=("AiModelId=$AI_MODEL_ID")
[[ -z "${DOMAIN_NAME:-}" ]] || PARAMS+=("DomainName=$DOMAIN_NAME" "CertificateArn=${CERTIFICATE_ARN:?Set CERTIFICATE_ARN with DOMAIN_NAME}")

echo "Account $ACCOUNT, region $AWS_REGION, stack '$STACK' ($STATUS)."
if [[ "$STATUS" == NONE ]]; then
  [[ -n "${SENDER_EMAIL:-}" ]] || fail "Set SENDER_EMAIL to the address that sends the notifications."
  echo "This creates resources that cost about 1.20 USD a day until ./deploy/teardown.sh deletes them."
fi
read -r -p "Continue? Type yes: " answer
[[ "$answer" == yes ]] || fail "Cancelled. Nothing was changed."

step "Building the API"
dotnet publish backend/BankAssist.Api -c Release -o "$BUILD/api" -p:UseAppHost=false --nologo -v quiet
cp -R deploy/bundle/. "$BUILD/api/"
# Lets the API check the certificate of the RDS server.
curl -fsS -o "$BUILD/api/rds-ca.pem" https://truststore.pki.rds.amazonaws.com/global/global-bundle.pem
(cd "$BUILD/api" && zip -qrX ../api.zip .)

step "Building the web app"
(cd frontend && npm ci --no-fund --no-audit && npx ng build)
WEB=frontend/dist/frontend/browser
[[ -f "$WEB/index.html" ]] || fail "The web build has no index.html."

step "Looking up AWS details"
PLATFORM="$(aws elasticbeanstalk list-available-solution-stacks --output text \
  --query "SolutionStacks[?contains(@, 'Amazon Linux 2023') && contains(@, 'running .NET 10')] | [0]")"
PREFIX_LIST="$(aws ec2 describe-managed-prefix-lists --output text --query 'PrefixLists[0].PrefixListId' \
  --filters Name=prefix-list-name,Values=com.amazonaws.global.cloudfront.origin-facing)"
VPC="$(aws ec2 describe-vpcs --filters Name=is-default,Values=true --query 'Vpcs[0].VpcId' --output text)"
[[ "$PLATFORM" != None ]] || fail "No .NET 10 platform in $AWS_REGION."
[[ "$PREFIX_LIST" != None ]] || fail "The CloudFront prefix list was not found in $AWS_REGION."
[[ "$VPC" != None ]] || fail "This region has no default VPC. Create one with: aws ec2 create-default-vpc"
SUBNETS="$(aws ec2 describe-subnets --filters "Name=vpc-id,Values=$VPC" Name=default-for-az,Values=true --query "join(',', Subnets[].SubnetId)" --output text)"
[[ -n "$SUBNETS" && "$SUBNETS" != None ]] || fail "The default VPC has no default subnets."
echo "$PLATFORM"
PARAMS+=("SolutionStack=$PLATFORM" "CloudFrontPrefixList=$PREFIX_LIST" "VpcId=$VPC" "Subnets=$SUBNETS")

if ! aws secretsmanager describe-secret --secret-id "$SECRET" >/dev/null 2>&1; then
  step "Creating the secret $SECRET"
  # Passed as a file, because other programs on this computer can see command-line arguments.
  (umask 077; printf '{"DbPassword":"%s","OriginVerify":"%s","Jwt:Key":"%s","Seed:DemoPassword":"Demo-%s-Aa1"}' \
    "$(openssl rand -hex 24)" "$(openssl rand -hex 24)" "$(openssl rand -base64 48)" "$(openssl rand -hex 6)" >"$BUILD/secret.json")
  aws secretsmanager create-secret --name "$SECRET" --description "BankAssist API" --secret-string "file://$BUILD/secret.json" >/dev/null
fi

deploy_stack() { # extra parameters
  aws cloudformation deploy --stack-name "$STACK" --template-file deploy/bankassist.yaml --capabilities CAPABILITY_IAM \
    --no-fail-on-empty-changeset --parameter-overrides "${PARAMS[@]}" "$@" ||
    fail "Find the first failure with: aws cloudformation describe-stack-events --stack-name $STACK --query \"StackEvents[?contains(ResourceStatus,'FAILED')].[LogicalResourceId,ResourceStatusReason]\" --output table"
}

if [[ "$STATUS" == NONE ]]; then
  step "Creating the database, buckets and roles (about 10 minutes)"
  deploy_stack
fi

step "Uploading and starting the API (about 10 minutes the first time)"
VERSION="api-$(date -u +%Y%m%d-%H%M%S).zip"
aws s3 cp "$BUILD/api.zip" "s3://$(output ArtifactBucket)/$VERSION" --only-show-errors
deploy_stack "ApiVersion=$VERSION"

step "Publishing the web app"
BUCKET="$(output WebBucket)"
# These names contain a hash of the content, so browsers may keep them. index.html names the current ones, so it must be fresh.
FIXED_NAMES=(index.html favicon.svg)
aws s3 sync "$WEB" "s3://$BUCKET" "${FIXED_NAMES[@]/#/--exclude=}" --cache-control "public,max-age=31536000,immutable" --only-show-errors
for file in "${FIXED_NAMES[@]}"; do aws s3 cp "$WEB/$file" "s3://$BUCKET/$file" --cache-control no-cache --only-show-errors; done
aws cloudfront create-invalidation --distribution-id "$(output DistributionId)" --paths '/*' >/dev/null

URL="$(output Url)"
step "Checking $URL"
for path in / /applications/any-page /health/ready /api/v1/products; do
  curl -fsS -o /dev/null --retry 10 --retry-delay 15 --retry-all-errors --max-time 30 "$URL$path" || fail "$path did not answer."
  echo "ok  $path"
done

cat <<DONE

Deployed: $URL
Demo password: aws secretsmanager get-secret-value --secret-id $SECRET --region $AWS_REGION --query SecretString --output text
First time: open the verification email from AWS that was sent to the sender address.
DONE
