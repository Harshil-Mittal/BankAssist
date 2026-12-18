#!/usr/bin/env bash
# Deletes everything deploy.sh created, including the database and the uploaded files. This cannot be undone.
set -euo pipefail
AWS_REGION="${AWS_REGION:-ap-southeast-2}"
export AWS_REGION AWS_DEFAULT_REGION="$AWS_REGION" AWS_PAGER=""
STACK=bankassist
SECRET=bankassist/app

ACCOUNT="$(aws sts get-caller-identity --query Account --output text)"
echo "This deletes the stack '$STACK' with its database and files, and the secret '$SECRET',"
echo "in account $ACCOUNT, region $AWS_REGION. There is no backup."
read -r -p "Type delete to continue: " answer
[[ "$answer" == delete ]] || { echo "Cancelled."; exit 1; }

# CloudFormation cannot delete buckets that contain files.
for resource in KycBucket ArtifactBucket WebBucket; do
  bucket="$(aws cloudformation describe-stack-resources --stack-name "$STACK" --output text \
    --query "StackResources[?LogicalResourceId=='$resource' && ResourceStatus!='DELETE_COMPLETE'].PhysicalResourceId" 2>/dev/null || true)"
  if [[ -n "$bucket" ]]; then aws s3 rm "s3://$bucket" --recursive --only-show-errors; fi
done

aws cloudformation delete-stack --stack-name "$STACK"
echo "Deleting. This takes about 15 minutes..."
aws cloudformation wait stack-delete-complete --stack-name "$STACK"
if aws secretsmanager describe-secret --secret-id "$SECRET" >/dev/null 2>&1; then
  aws secretsmanager delete-secret --secret-id "$SECRET" --force-delete-without-recovery >/dev/null
fi
echo "Deleted. docs/deployment.md lists the last few things to check by hand."
