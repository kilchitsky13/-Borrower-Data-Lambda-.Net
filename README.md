# Borrower Data Lambda .Net

# 📌 Scenario: Background Borrower Rating Job with Lambda

### 1. **Triggering**

* **Primary trigger:**
  Use **Amazon EventBridge scheduled rule** to run the job at fixed intervals (e.g., nightly at 1 AM).

  * Example: `cron(0 1 * * ? *)` → triggers once daily at 1 AM UTC.
* **Optional manual trigger:**
  Expose the Lambda via **API Gateway** (`/run-risk-job`) for admins to trigger on demand.

---

### 2. **Lambda Function**

* **Purpose:** Connects to RDS for Oracle, pulls borrower data, computes borrower ratings, and logs results.

Attach these **managed policies** to the Lambda execution role:

* `AWSLambdaBasicExecutionRole` (write logs to CloudWatch).
* `AWSLambdaVPCAccessExecutionRole` (manage ENIs in your VPC).

Add a **least-privilege inline policy** for the specific secret and KMS key:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Sid": "ReadDbSecret",
      "Effect": "Allow",
      "Action": ["secretsmanager:GetSecretValue", "secretsmanager:DescribeSecret"],
      "Resource": "arn:aws:secretsmanager:REGION:ACCOUNT_ID:secret:rds/oracle/borrowerapp-*" 
    },
    {
      "Sid": "DecryptSecret",
      "Effect": "Allow",
      "Action": ["kms:Decrypt"],
      "Resource": "arn:aws:kms:REGION:ACCOUNT_ID:key/YOUR-KMS-KEY-ID",
      "Condition": { "StringEquals": { "kms:ViaService": "secretsmanager.REGION.amazonaws.com" } }
    }
  ]
}
```

---

### 3. **VPC & Security**

* Lambda runs **inside a VPC** → subnets & SG allow outbound to Oracle RDS on port `1521`.
* **Security groups:**

  * Lambda SG → outbound only.
  * RDS SG → inbound 1521 from Lambda SG only.
* **Secrets:** DB credentials stored in **Secrets Manager**.
* **IAM Role for Lambda:**

  * `AWSLambdaVPCAccessExecutionRole`
  * `secretsmanager:GetSecretValue` (scoped to DB secret)
  * `kms:Decrypt` (for secret’s KMS key)
  * `cloudwatch:PutMetricData` (if emitting custom metrics)

---

### 4. **Job Flow**

1. **Trigger** (EventBridge schedule or API call).
2. **Lambda executes**:

   * Fetch DB credentials from Secrets Manager.
   * Connect to Oracle RDS (TLS enforced).
   * Query borrower data.
   * Compute borrower rating (e.g., based on credit score).
   * Store updated ratings back into RDS or push results to S3/Kinesis for downstream processing.
3. **Logging & Monitoring**:

   * Write logs to CloudWatch Logs.
   * Emit custom metric `BorrowersRatedCount`.
   * Publish status (`Success/Failure`) to CloudWatch Metrics.

---

### 5. **Monitoring & Alerts**

* **CloudWatch Metrics:** Errors, Duration, Invocations, Throttles.
* **Alarms:**

  * Error ≥ 1 (alert immediately).
  * Duration > threshold (job is slow).
  * Invocations < 1 per day (missed run).
* **Dashboard:** Show job status & borrower counts.
* **X-Ray:** Enable tracing to identify DB bottlenecks.

---

### 6. **Scaling & Reliability**

* **Reserved concurrency**: Protect DB by limiting max parallel Lambda executions.
* **Retries:** EventBridge automatically retries twice on failure; configure DLQ (SQS) for failed jobs.
* **Idempotency:** Ensure borrower rating logic can safely re-run without duplicating work.

---

✅ **Recommendation:**

* Use **EventBridge scheduled trigger** for the *background job*.
* Optionally add **API Gateway** for manual runs.
* Secure with **VPC + SG + Secrets Manager + IAM least privilege**.
* Monitor with **CloudWatch metrics & alarms**.
